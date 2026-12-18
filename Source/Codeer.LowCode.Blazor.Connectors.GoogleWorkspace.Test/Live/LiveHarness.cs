using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using Codeer.LowCode.Blazor.SystemSettings;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Live
{
    /// <summary>
    /// 実物の Google (Sheets API・Chat API) を相手にするテストの道具。Sheets の 3 件は、2026-12-17 に実物 (会社の組織の検証用のブック) で流して成功した。
    /// Chat の 2 件は、2026-12-18 に実物 (テスト用のスペース) で流して成功した。環境の作り方は Docs/TestEnvironment.md。
    /// 接続先は環境変数 ConnectionStrings__GoogleSheetsLive (コネクターの接続文字列の全体)。無ければテストは Ignore。
    /// スプレッドシートには、モック (GoogleWorkspace.Mock/mock-data.json) と同じ見出しのタブを 2 つ用意し、接続文字列の Sheets を
    /// Projects:&lt;タブの ID&gt;:ProjectId,Requests:&lt;タブの ID&gt;:OperationId にする (デザインはモックのテストと同じ <see cref="MockHarness.CreateDesign"/>)。
    /// 書き込み (行の追加・更新・削除) は、さらに環境変数 GoogleWorkspaceTest__AllowWrite=1 のときだけ (接続文字列も AllowWrite=true)。
    /// テストで足す行のキーは clb-live- で始まり、テストの最後に消す。接続文字列・鍵・トークンはどこにも書き出さない。
    /// </summary>
    public sealed class LiveHarness
    {
        public const string ConnectionStringVariable = "ConnectionStrings__GoogleSheetsLive";
        public const string AllowWriteVariable = "GoogleWorkspaceTest__AllowWrite";
        public const string KeyPrefix = "clb-live-";

        public GoogleSheetsConnection Connection { get; }
        public GoogleSheetsConnector Connector { get; }
        public ModuleDataIO IO { get; }

        LiveHarness(GoogleSheetsConnection connection)
        {
            Connection = connection;
            //メタ情報のファイルを使わず、タブの見出しとセルから表の定義を作る
            Connector = new GoogleSheetsConnector(connection);
            var design = MockHarness.CreateDesign();
            MockHarness.AdjustDesign(design);
            IO = new ModuleDataIO(design, new MockHarness.Auth(), new TestDbAccessor([]) { Connectors = [Connector] }, null!);
        }

        /// <summary>接続文字列の環境変数が無ければ Ignore。</summary>
        public static LiveHarness Create()
        {
            var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable);
            if (string.IsNullOrWhiteSpace(connectionString)) Assert.Ignore($"{ConnectionStringVariable} is not set. The test with the real Google Sheets is skipped.");
            var dataSource = new DataSource { Name = MockHarness.DataSourceName, DataSourceType = DataSourceType.Connector, ConnectionString = connectionString };
            return new LiveHarness(new GoogleSheetsConnection(GoogleSheetsConnectionSettings.FromDataSource(dataSource)!));
        }

        /// <summary>書き込みを許す環境変数が無ければ Ignore。</summary>
        public static LiveHarness CreateWritable()
        {
            var h = Create();
            if (Environment.GetEnvironmentVariable(AllowWriteVariable) != "1") Assert.Ignore($"{AllowWriteVariable} is not 1. The test that writes to the real Google Sheets is skipped.");
            if (!h.Connection.Settings.AllowWrite) Assert.Ignore("AllowWrite of the connection string is not true.");
            return h;
        }

        public Task<List<ModuleData>> ListAsync(string module, MatchConditionBase? condition, params SortCondition[] sorts)
            => MockHarness.ListAsync(IO, module, condition, sorts);

        /// <summary>テストで足した行 (キーが clb-live- で始まる案件) を消す。</summary>
        public async Task CleanUpAsync()
        {
            foreach (var item in await ListAsync("Project", null))
            {
                var id = (item.Fields["Id"] as IdFieldData)?.Value;
                if (id == null || !id.StartsWith(KeyPrefix, StringComparison.Ordinal)) continue;
                var data = new ModuleSubmitData { ModuleName = "Project", Id = id, Delete = new() { new ModuleDeleteInfo { ModuleName = "Project", Id = id } } };
                await IO.SubmitWithTransactionAsync(new() { data });
            }
        }
    }
}
