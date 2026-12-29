using GoogleWorkspace.Mock;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using System.Data.Common;
using System.Security.Cryptography;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Harness
{
    /// <summary>
    /// Google Workspace のモックを Kestrel で 127.0.0.1 の空きポートに立てる (Web アプリは別プロセスなので実ポートで待ち受ける)。
    /// データはテストのプロセスの中 (Mock) にあり、テストは画面の操作の結果をここで確かめる。
    /// サービス アカウントの鍵はここで作り (リポジトリに鍵を置かない)、モックに公開鍵を登録して JWT の署名を確かめさせる。
    /// </summary>
    public sealed class MockServer : IAsyncDisposable
    {
        //作り物のサービス アカウント
        public const string ServiceAccountEmail = "clb-selenium@mock-project.iam.gserviceaccount.com";
        public const string SpreadsheetId = "mock-spreadsheet-0001";
        public const int ProjectsSheet = 101;
        public const int RequestsSheet = 102;
        public const int NotesSheet = 103;
        /// <summary>Example/Design のモジュールの表名に合わせたタブの指定。</summary>
        public const string Sheets = "Projects:101:ProjectId,Requests:102:OperationId,Notes:103:NoteId";
        /// <summary>モックの初期データで、Chat アプリとの DM がある利用者 (DM は <see cref="DirectMessageSpace"/>)。</summary>
        public const string ChatUserWithDirectMessage = "users/100000000000000000001";
        public const string DirectMessageSpace = "spaces/mock-dm-0001";
        /// <summary>Chat アプリとの DM が無い利用者。</summary>
        public const string ChatUserWithoutDirectMessage = "users/100000000000000000009";

        readonly WebApplication _app;
        readonly string _privateKey;

        public MockGoogleWorkspace Mock { get; }
        public string ServiceUrl { get; }

        MockServer(WebApplication app, MockGoogleWorkspace mock, string serviceUrl, string privateKey)
        {
            _app = app;
            Mock = mock;
            ServiceUrl = serviceUrl;
            _privateKey = privateKey;
        }

        /// <summary>付いている mock-data.json の初期データで起動する。</summary>
        public static async Task<MockServer> StartAsync()
        {
            var mock = MockGoogleWorkspace.FromFile(Path.Combine(AppContext.BaseDirectory, "mock-data.json"));
            using var key = RSA.Create(2048);
            var publicKey = RSA.Create();
            publicKey.ImportParameters(key.ExportParameters(false));
            mock.ServiceAccountKeys[ServiceAccountEmail] = publicKey;

            var serviceUrl = $"http://127.0.0.1:{FreePort.Get()}";
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
            builder.WebHost.UseUrls(serviceUrl);
            builder.Logging.ClearProviders();
            var app = builder.Build();
            app.MapMockGoogleWorkspace(mock);
            await app.StartAsync();
            return new MockServer(app, mock, serviceUrl, key.ExportPkcs8PrivateKeyPem());
        }

        /// <summary>Web アプリの Google スプレッドシートのデータソースの接続文字列。</summary>
        /// <param name="sheets">タブの指定。既定は Example のモジュールの表の全部 (<see cref="Sheets"/>)。</param>
        public string ConnectionString(bool allowWrite = true, string sheets = Sheets)
        {
            var builder = new DbConnectionStringBuilder
            {
                ["Provider"] = "GoogleSheets",
                ["SpreadsheetId"] = SpreadsheetId,
                ["Sheets"] = sheets,
                ["ServiceAccountEmail"] = ServiceAccountEmail,
                ["PrivateKey"] = _privateKey.Replace("\r", "").Replace("\n", "\\n"),
                ["AllowWrite"] = allowWrite ? "true" : "false",
                ["ApiUrl"] = ServiceUrl + "/",
                ["TokenUrl"] = ServiceUrl + "/token",
            };
            return builder.ConnectionString;
        }

        /// <summary>
        /// Web アプリの Google Chat の通知の設定 (環境変数の名前 → 値。appsettings の GoogleChat を上書きする)。
        /// 鍵は接続文字列と同じサービス アカウントのもの。リンクのオリジンと通知の作り方は、Example の appsettings.json のまま。
        /// </summary>
        public IReadOnlyDictionary<string, string> ChatSettings() => new Dictionary<string, string>
        {
            ["GoogleChat__ServiceAccountEmail"] = ServiceAccountEmail,
            ["GoogleChat__PrivateKey"] = _privateKey.Replace("\r", "").Replace("\n", "\\n"),
            ["GoogleChat__ApiUrl"] = ServiceUrl + "/",
            ["GoogleChat__TokenUrl"] = ServiceUrl + "/token",
        };

        /// <summary>タブの行 (1 行目 = 見出し) のセルの値 (空は null)。</summary>
        public List<List<object?>> Rows(int sheetId)
            => Mock.GetSheet(SpreadsheetId, sheetId).Rows.Select(r => r.Select(c => c?.Error ?? c?.Value).ToList()).ToList();

        /// <summary>キーの列 (A 列) の文字が合う行を消す (見出しの行は見ない)。テストが足した行の後始末。</summary>
        public void RemoveRows(int sheetId, Func<string, bool> isTarget)
            => Mock.EditSheet(SpreadsheetId, sheetId, s =>
            {
                for (var i = s.Rows.Count - 1; 1 <= i; i--)
                {
                    if (s.Rows[i].ElementAtOrDefault(0)?.Value is string key && isTarget(key)) s.Rows.RemoveAt(i);
                }
            });

        /// <summary>タブの、1 列目 (キー) が key の行 (無ければ null)。</summary>
        public List<object?>? FindRow(int sheetId, string key)
            => Rows(sheetId).Skip(1).FirstOrDefault(e => e.Count != 0 && Equals(e[0], key));

        public async ValueTask DisposeAsync()
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
