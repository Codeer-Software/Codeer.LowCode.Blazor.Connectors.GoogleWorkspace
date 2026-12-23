using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DataIO.Db;
using Codeer.LowCode.Blazor.DbAccess;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Design;
using Codeer.LowCode.Blazor.Repository.Match;
using Codeer.LowCode.Blazor.SystemSettings;
using GoogleWorkspace.Mock;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using System.Reflection;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness
{
    /// <summary>
    /// モック (GoogleWorkspace.Mock) をプロセスの中で立て (実ポートは開かない)、本物のコネクターと本体の ModuleDataIO をつなぐ。
    /// データは mock-data.json (架空のサンプル台帳。テストごとに作り直すので互いに影響しない)。データソースは "GS"。
    /// 表: Projects (タブ 101・キー ProjectId) / Requests (タブ 102・キー OperationId)。
    /// モジュール: Project (Id = ProjectId を手入力・一覧 Requests) / Request (Id = OperationId・案件へのリンク Project = ProjectId・リンク越しの Project.Name)。
    /// </summary>
    public sealed class MockHarness : IAsyncDisposable
    {
        public const string DataSourceName = "GS";
        public const string SpreadsheetId = "mock-spreadsheet-0001";
        public const int ProjectsSheet = 101;
        public const int RequestsSheet = 102;
        public const string DefaultSheets = "Projects:101:ProjectId,Requests:102:OperationId";

        WebApplication _app = null!;
        public MockGoogleWorkspace Mock { get; private set; } = null!;
        /// <summary>モックへの HTTP。</summary>
        public HttpMessageHandler Handler { get; private set; } = null!;
        /// <summary>コネクターが送った要求の URL。</summary>
        public List<Uri> SentUris { get; } = new();
        /// <summary>やり直しで待とうとした時間 (実際には待たない)。</summary>
        public List<TimeSpan> Delays { get; } = new();
        internal GoogleSheetsConnection Connection { get; private set; } = null!;
        public GoogleSheetsConnector Connector { get; private set; } = null!;
        public DesignData Design { get; private set; } = null!;
        public ModuleDataIO IO { get; private set; } = null!;

        MockHarness() { }

        internal sealed class Auth : IAuthenticationContext
        {
            public Task<string> GetCurrentUserIdAsync() => Task.FromResult("U1");
        }

        public static string DataPath => Path.Combine(AppContext.BaseDirectory, "mock-data.json");

        /// <param name="sheets">接続文字列の Sheets。</param>
        /// <param name="allowWrite">接続文字列の AllowWrite。</param>
        /// <param name="extra">接続文字列に足す項目 (MaxRows など)。</param>
        /// <param name="editMock">モックのデータを変える (コネクターを作る前)。</param>
        /// <param name="editDesign">モジュールを足す・変える。</param>
        /// <param name="metadataFile">表の定義の出所 (null ならスプレッドシートから作る)。</param>
        public static async Task<MockHarness> StartAsync(string sheets = DefaultSheets, bool allowWrite = true, (string Key, string? Value)[]? extra = null,
            Action<MockGoogleWorkspace>? editMock = null, Action<DesignData>? editDesign = null, GoogleSheetsMetadataFile? metadataFile = null)
        {
            var h = new MockHarness { Mock = MockGoogleWorkspace.FromFile(DataPath) };
            h.Mock.ServiceAccountKeys[TestKeys.Email] = TestKeys.PublicKey;
            editMock?.Invoke(h.Mock);

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
            builder.WebHost.UseTestServer();
            builder.Logging.ClearProviders();
            h._app = builder.Build();
            h._app.MapMockGoogleWorkspace(h.Mock);
            await h._app.StartAsync();
            h.Handler = new RecordingUriHandler(h.SentUris, new AbortAsHttpRequestExceptionHandler(h._app.GetTestServer().CreateHandler()));

            h.Connection = h.CreateConnection(ConnectionString(sheets, allowWrite, extra));
            h.Connector = new GoogleSheetsConnector(h.Connection, metadataFile);
            h.Design = CreateDesign();
            editDesign?.Invoke(h.Design);
            AdjustDesign(h.Design);
            h.IO = new ModuleDataIO(h.Design, new Auth(), new TestDbAccessor([]) { Connectors = [h.Connector] }, null!);
            return h;
        }

        public static string ConnectionString(string sheets = DefaultSheets, bool allowWrite = true, (string Key, string? Value)[]? extra = null)
        {
            var items = new List<(string, string?)>
            {
                ("Provider", "GoogleSheets"),
                ("SpreadsheetId", SpreadsheetId),
                ("Sheets", sheets),
                ("ServiceAccountEmail", TestKeys.Email),
                ("PrivateKey", TestKeys.PrivateKeyEscaped),
                ("AllowWrite", allowWrite ? "true" : "false"),
                ("ApiUrl", "http://localhost/"),
                ("TokenUrl", "http://localhost/token"),
            };
            items.AddRange(extra ?? []);
            return TestKeys.ConnectionString(items.ToArray());
        }

        internal static GoogleSheetsConnectionSettings CreateSettings(string connectionString)
            => GoogleSheetsConnectionSettings.FromDataSource(new DataSource { Name = DataSourceName, ConnectionString = connectionString })!;

        /// <summary>このモックへの新しい接続 (トークン・定義のキャッシュを持たない)。やり直しは待たずに <see cref="Delays"/> に記録する。</summary>
        internal GoogleSheetsConnection CreateConnection(string connectionString)
            => new(CreateSettings(connectionString), Handler)
            {
                Delay = (e, _) =>
                {
                    lock (Delays) Delays.Add(e);
                    return Task.CompletedTask;
                },
            };

        /// <summary>同じモック・同じデザインで、別の接続文字列の ModuleDataIO。</summary>
        internal (GoogleSheetsConnector Connector, ModuleDataIO IO) CreateIO(string connectionString, GoogleSheetsMetadataFile? metadataFile = null)
        {
            var connector = new GoogleSheetsConnector(CreateConnection(connectionString), metadataFile);
            return (connector, new ModuleDataIO(Design, new Auth(), new TestDbAccessor([]) { Connectors = [connector] }, null!));
        }

        /// <summary>このモックの Chat のメンバーの一覧 (やり直しは待たない)。</summary>
        internal GoogleChatMembers CreateMembers(Action<GoogleChatSettings>? edit = null)
        {
            var settings = new GoogleChatSettings { ServiceAccountEmail = TestKeys.Email, PrivateKey = TestKeys.PrivateKeyPem, ApiUrl = "http://localhost/", TokenUrl = "http://localhost/token" };
            edit?.Invoke(settings);
            return new GoogleChatMembers(settings, Handler)
            {
                Delay = (e, _) =>
                {
                    lock (Delays) Delays.Add(e);
                    return Task.CompletedTask;
                },
            };
        }

        /// <summary>このモックの Chat への通知 (やり直しは待たない)。</summary>
        internal GoogleChatNotifier CreateNotifier(Action<GoogleChatSettings>? edit = null)
        {
            var settings = new GoogleChatSettings
            {
                ServiceAccountEmail = TestKeys.Email,
                PrivateKey = TestKeys.PrivateKeyPem,
                AllowedSpaces = ["spaces/mock-team-0001"],
                AllowedLinkOrigins = ["https://app.example.com"],
                ApiUrl = "http://localhost/",
                TokenUrl = "http://localhost/token",
            };
            edit?.Invoke(settings);
            return new GoogleChatNotifier(settings, Handler)
            {
                Delay = (e, _) =>
                {
                    lock (Delays) Delays.Add(e);
                    return Task.CompletedTask;
                },
            };
        }

        public async ValueTask DisposeAsync()
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        static ModuleDesign Module(string name, string table)
            => new() { Name = name, DataSourceName = DataSourceName, DbTable = table, CanCreate = true, CanUpdate = true, CanDelete = true };

        internal static DesignData CreateDesign()
        {
            var d = new DesignData();
            var modules = (IEditableModuleDesign)d.Modules;

            var project = Module("Project", "Projects");
            project.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "ProjectId", IsManualInput = true });
            project.Fields.Add(new TextFieldDesign { Name = "Name", DbColumn = "Name" });
            project.Fields.Add(new TextFieldDesign { Name = "Owner", DbColumn = "Owner" });
            project.Fields.Add(new TextFieldDesign { Name = "Status", DbColumn = "Status" });
            project.Fields.Add(new NumberFieldDesign { Name = "Amount", DbColumn = "Amount" });
            project.Fields.Add(new DateFieldDesign { Name = "DueDate", DbColumn = "DueDate" });
            project.Fields.Add(new ListFieldDesign
            {
                Name = "Requests",
                SearchCondition = new SearchCondition("Request")
                {
                    Condition = MultiMatchCondition.And(new FieldVariableMatchCondition { SearchTargetVariable = "Project.Value", Comparison = MatchComparison.Equal, Variable = "Id.Value" }),
                },
            });
            modules.Add(project);

            var request = Module("Request", "Requests");
            request.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "OperationId" });
            request.Fields.Add(new LinkFieldDesign { Name = "Project", DbColumn = "ProjectId", SearchCondition = new SearchCondition("Project"), ValueVariable = "Id.Value", DisplayTextVariable = "Name.Value" });
            request.Fields.Add(new TextFieldDesign { Name = "Title", DbColumn = "Title" });
            request.Fields.Add(new TextFieldDesign { Name = "Status", DbColumn = "Status" });
            request.Fields.Add(new NumberFieldDesign { Name = "Amount", DbColumn = "Amount" });
            request.Fields.Add(new DateFieldDesign { Name = "RequestDate", DbColumn = "RequestDate" });
            //リンク越しの項目 (結合先の列)
            request.Fields.Add(new TextFieldDesign { Name = "Project.Name", DbColumn = "Name" });
            modules.Add(request);
            return d;
        }

        //実行時のデザインの読み込みと同じ正規化 (本体の internal なので、テストだけリフレクションで呼ぶ。ほかのコネクターのハーネスと同じ)
        internal static void AdjustDesign(DesignData d)
        {
            var adjust = typeof(DesignData).Assembly.GetType("Codeer.LowCode.Blazor.DesignLogic.ModuleDesignConsistencyLogic")!
                .GetMethod("Adjust", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, new[] { typeof(DesignData) })!;
            adjust.Invoke(null, new object[] { d });
        }

        // ---------------------------------------------------------------- 本体の ModuleDataIO を通す操作

        public Task<List<ModuleData>> ListAsync(string module, MatchConditionBase? condition, params SortCondition[] sorts)
            => ListAsync(IO, module, condition, sorts);

        public static async Task<List<ModuleData>> ListAsync(ModuleDataIO io, string module, MatchConditionBase? condition, params SortCondition[] sorts)
        {
            var search = new SearchCondition(module) { Condition = condition };
            search.SortConditions.AddRange(sorts);
            return (await io.GetListAsync(search, 0)).Items;
        }

        public Task<List<ModuleSubmitResult>> SubmitAsync(ModuleSubmitData data) => IO.SubmitWithTransactionAsync(new() { data });

        public async Task<ModuleSubmitResult> AddAsync(string module, string? id, Action<ModuleData> fill, ModuleDataIO? io = null)
        {
            var data = new ModuleData { Name = module };
            var idData = id == null ? IdFieldData.NewId() : new IdFieldData { Value = id };
            data.Fields["Id"] = idData;
            fill(data);
            return (await (io ?? IO).SubmitWithTransactionAsync(new() { new ModuleSubmitData { ModuleName = module, Id = idData.Value!, Add = new() { data } } })).Single();
        }

        public async Task<ModuleSubmitResult> UpdateAsync(string module, string id, Action<ModuleData> fill, ModuleDataIO? io = null)
        {
            var data = new ModuleData { Name = module };
            data.Fields["Id"] = new IdFieldData { Value = id };
            fill(data);
            return (await (io ?? IO).SubmitWithTransactionAsync(new() { new ModuleSubmitData { ModuleName = module, Id = id, Update = new() { data } } })).Single();
        }

        public async Task<ModuleSubmitResult> DeleteAsync(string module, string id, ModuleDataIO? io = null)
            => (await (io ?? IO).SubmitWithTransactionAsync(new() { new ModuleSubmitData { ModuleName = module, Id = id, Delete = new() { new ModuleDeleteInfo { ModuleName = module, Id = id } } } })).Single();

        // ---------------------------------------------------------------- 確かめる道具

        /// <summary>モックのタブの行 (1 行目 = 見出し) のセルの値 (空は null)。</summary>
        public List<List<object?>> Rows(int sheetId)
            => Mock.GetSheet(SpreadsheetId, sheetId).Rows.Select(r => r.Select(c => c?.Error ?? c?.Value).ToList()).ToList();

        /// <summary>
        /// モックが受けた要求のうち、セルや行を変える書き込み (GET 以外。トークン・行の目印 (Developer Metadata) を付ける / 消す要求・データフィルタでの読み出しを除く)。
        /// </summary>
        public List<MockRequest> WriteRequests => Mock.Requests.Where(e => e.Method != "GET" && e.Path != "/token" && !IsMarkerRequest(e)).ToList();

        /// <summary>行の目印を付ける / 消す要求と、目印の行の読み出し。</summary>
        public List<MockRequest> MarkerRequests => Mock.Requests.Where(IsMarkerRequest).ToList();

        static bool IsMarkerRequest(MockRequest request)
        {
            if (request.Path.EndsWith("/values:batchGetByDataFilter", StringComparison.Ordinal)) return true;
            if (!request.Path.EndsWith(":batchUpdate", StringComparison.Ordinal) || request.Path.EndsWith("/values:batchUpdate", StringComparison.Ordinal)) return false;
            var requests = JsonNode.Parse(request.Body)?["requests"] as JsonArray;
            return requests != null && requests.Count != 0 &&
                requests.All(e => e is JsonObject o && (o.ContainsKey("createDeveloperMetadata") || o.ContainsKey("deleteDeveloperMetadata")));
        }

        /// <summary>モックのブックに残っている行の目印の数 (書き込みの後は 0 のはず)。</summary>
        public int MarkerCount => Mock.DeveloperMetadataCount(SpreadsheetId);

        /// <summary>モックのタブを変える。</summary>
        public void EditSheet(int sheetId, Action<MockSheet> edit) => Mock.EditSheet(SpreadsheetId, sheetId, edit);

        /// <summary>セルの値 (null・文字・数値・真偽・{"value":..,"format":..} など。mock-data.json と同じ書き方)。</summary>
        public static MockCell? Cell(JsonNode? node) => MockCell.FromJson(node);
    }

    /// <summary>
    /// テストで使う DbAccessor (コネクターは Connectors で渡す)。表の定義のキャッシュを持たない
    /// (既定のキャッシュはプロセスで 1 つなので、同じデータソース名で表の中身が違うハーネスの間で定義が混ざらないようにする)。
    /// </summary>
    public sealed class TestDbAccessor(DataSource[] dataSources) : DbAccessor(dataSources)
    {
        public override DbTableDefinitionCache? DbTableDefinitionCache => null;
    }

    /// <summary>
    /// TestServer はサーバーが接続を切ると (モックの DropBefore / DropAfter) HttpRequestException 以外の例外を投げる。
    /// 実際の通信 (SocketsHttpHandler) で接続が切れたときと同じ HttpRequestException にする (呼び出し側の取り消しはそのまま)。
    /// </summary>
    sealed class AbortAsHttpRequestExceptionHandler : DelegatingHandler
    {
        public AbortAsHttpRequestExceptionHandler(HttpMessageHandler inner) : base(inner) { }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                return await base.SendAsync(request, cancellationToken);
            }
            catch (Exception e) when (e is not HttpRequestException && !cancellationToken.IsCancellationRequested)
            {
                throw new HttpRequestException("The connection was closed by the server: " + e.Message, e);
            }
        }
    }

    /// <summary>送った要求の URL を記録する。</summary>
    sealed class RecordingUriHandler(List<Uri> uris, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (uris) uris.Add(request.RequestUri!);
            return base.SendAsync(request, cancellationToken);
        }
    }

    /// <summary>テストの共通の道具。</summary>
    public static class TestUtil
    {
        public static FieldValueMatchCondition Value(string variable, MatchComparison comparison, object? value)
            => new() { SearchTargetVariable = variable, Comparison = comparison, Value = value == null ? new NullValue() : MultiTypeValue.Create(value) };

        public static MatchConditionBase Not(MatchConditionBase condition)
        {
            var not = MultiMatchCondition.And(condition);
            ((MultiMatchCondition)not).IsNot = true;
            return not;
        }

        public static string Id(ModuleData data) => ((IdFieldData)data.Fields["Id"]).Value!;

        public static T? Field<T>(ModuleData data, string name) where T : FieldDataBase
            => data.Fields.TryGetValue(name, out var value) ? (T)value : null;

        public static string? Text(ModuleData data, string name) => Field<TextFieldData>(data, name)?.Value;

        public static GoogleWorkspaceException? FindException(Exception? e)
        {
            for (; e != null; e = e.InnerException) if (e is GoogleWorkspaceException g) return g;
            return null;
        }
    }
}
