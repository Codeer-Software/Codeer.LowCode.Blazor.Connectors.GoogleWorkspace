using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest.Harness
{
    /// <summary>
    /// テスト 1 つ分の一時フォルダ: 空のデザインプロジェクト (Google スプレッドシートのデータソースだけ)。
    /// 実物の Google は使わない (スプレッドシートの ID・サービス アカウントは作り物。鍵はここで作る)。接続先はモック (<see cref="MockServer"/>) の URL。
    /// メタ情報「あり」は ServerFiles にメタ情報のファイルを置いて作る。
    /// </summary>
    public sealed class DesignProject : IDisposable
    {
        public const string DataSourceName = "GoogleSheets";
        public const string TableName = "Projects";
        public const string ServiceAccountEmail = "clb-designer-test@mock-project.iam.gserviceaccount.com";

        readonly RSA _key = RSA.Create(2048);

        public string Root { get; }
        public string Directory { get; }
        public string ProjectFile => Path.Combine(Directory, "app.clprj");

        /// <summary>Source フォルダ (Source/&lt;テスト&gt;/bin/&lt;構成&gt;/&lt;TFM&gt;/ から 4 つ上)。</summary>
        public static string SourceDirectory => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        //メタ情報のファイルはプロジェクトのサーバー専用ファイル
        public string MetadataFile => Path.Combine(Directory, "ServerFiles", $"googlesheets.{DataSourceName}.metadata.json");

        /// <summary>モックが JWT の署名を確かめる公開鍵。</summary>
        public RSA PublicKey
        {
            get
            {
                var rsa = RSA.Create();
                rsa.ImportParameters(_key.ExportParameters(false));
                return rsa;
            }
        }

        /// <param name="mockUrl">接続先のモックの URL (http://127.0.0.1:port)。</param>
        public DesignProject(string mockUrl)
        {
            Root = Path.Combine(Path.GetTempPath(), "GoogleWorkspaceDesignerTest", Guid.NewGuid().ToString("N"));
            //フォルダ名はデザイナのタイトル (": App") で開けたことを確かめるのに使う
            Directory = Path.Combine(Root, "App");
            System.IO.Directory.CreateDirectory(Directory);
            foreach (var folder in new[] { "Modules", "PageFrames", "Enums", "Resources" })
                System.IO.Directory.CreateDirectory(Path.Combine(Directory, folder));

            //Versions は Example/Design と同じにする (無いと、開くときにデザインの移行のモーダルが出る)
            var example = JsonNode.Parse(File.ReadAllText(Path.Combine(SourceDirectory, "Example", "Design", "app.clprj")))!;
            WriteJson("app.clprj", new JsonObject
            {
                ["OmitDefaultValues"] = true,
                ["Versions"] = example["Versions"]!.DeepClone(),
            });
            WriteJson("designer.settings.json", new JsonObject
            {
                ["DataSources"] = new JsonArray(new JsonObject
                {
                    ["Name"] = DataSourceName,
                    ["DataSourceType"] = "Connector",
                }),
                ["FileStorageNames"] = new JsonArray(),
            });
            var builder = new DbConnectionStringBuilder
            {
                ["Provider"] = "GoogleSheets",
                ["SpreadsheetId"] = "mock-spreadsheet-0001",
                ["Sheets"] = "Projects:101:ProjectId",
                ["ServiceAccountEmail"] = ServiceAccountEmail,
                ["PrivateKey"] = _key.ExportPkcs8PrivateKeyPem().Replace("\r", "").Replace("\n", "\\n"),
                ["ApiUrl"] = mockUrl + "/",
                ["TokenUrl"] = mockUrl + "/token",
            };
            ConnectionString = builder.ConnectionString;
            WriteConnectionString(ConnectionString);
            WriteModule("Project");
        }

        /// <summary>正しい接続文字列 (表は Projects の 1 つ)。</summary>
        public string ConnectionString { get; }

        /// <summary>designer.settings.Development.json の Google スプレッドシートの接続文字列を書く。</summary>
        public void WriteConnectionString(string connectionString)
            => WriteJson("designer.settings.Development.json", new JsonObject
            {
                ["ConnectionStrings"] = new JsonObject
                {
                    [DataSourceName] = connectionString,
                },
            });

        /// <summary>
        /// Google スプレッドシートのデータソースをもう 1 つ、先頭に足す (接続文字列は connectionString。元のデータソースは、正しい接続文字列のまま、後ろに残る)。
        /// </summary>
        public void AddDataSourceFirst(string name, string connectionString)
        {
            WriteJson("designer.settings.json", new JsonObject
            {
                ["DataSources"] = new JsonArray(
                    new JsonObject { ["Name"] = name, ["DataSourceType"] = "Connector" },
                    new JsonObject { ["Name"] = DataSourceName, ["DataSourceType"] = "Connector" }),
                ["FileStorageNames"] = new JsonArray(),
            });
            WriteJson("designer.settings.Development.json", new JsonObject
            {
                ["ConnectionStrings"] = new JsonObject
                {
                    [name] = connectionString,
                    [DataSourceName] = ConnectionString,
                },
            });
        }

        /// <summary>Projects を使うモジュール (Id のフィールドと案件名だけ)。</summary>
        void WriteModule(string moduleName)
            => WriteJson(Path.Combine("Modules", moduleName + ".mod.json"), new JsonObject
            {
                ["Name"] = moduleName,
                ["DataSourceName"] = DataSourceName,
                ["DbTable"] = TableName,
                ["Fields"] = new JsonArray(
                    new JsonObject
                    {
                        ["DbColumn"] = "ProjectId",
                        ["IsManualInput"] = true,
                        ["Name"] = "Id",
                        ["TypeFullName"] = "Codeer.LowCode.Blazor.Repository.Design.IdFieldDesign",
                    },
                    new JsonObject
                    {
                        ["DbColumn"] = "Name",
                        ["Name"] = "Name",
                        ["TypeFullName"] = "Codeer.LowCode.Blazor.Repository.Design.TextFieldDesign",
                    }),
            });

        /// <summary>
        /// 列の定義とフィールドの食い違いのあるデザインにする (デザイナを開く前に呼ぶ):
        /// メタ情報のファイルに、文字の列 Owner と、読み取り専用の数値の列 Total を足し、モジュールに、Owner に結んだ NumberField と、
        /// Total に結んで詳細のレイアウトに入力できる形で置いた NumberField を足す。
        /// </summary>
        /// <param name="suppressedOnTotal">Total のフィールドに書く、抑止する指摘のコード (SuppressedDesignChecks)。</param>
        public void WriteFieldProblems(params string[] suppressedOnTotal)
        {
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(MetadataFile)!);
            File.WriteAllText(MetadataFile, $$"""
                {
                  "Tables": [
                    {
                      "Name": "{{TableName}}",
                      "SheetId": 101,
                      "Title": "Projects",
                      "Key": "ProjectId",
                      "Columns": [
                        { "Name": "ProjectId", "Type": "String" },
                        { "Name": "Name", "Type": "String" },
                        { "Name": "Owner", "Type": "String" },
                        { "Name": "Total", "Type": "Number", "ReadOnly": true }
                      ]
                    }
                  ]
                }
                """);
            const string Namespace = "Codeer.LowCode.Blazor.Repository.Design.";
            JsonObject Field(string type, string name, string column) => new() { ["DbColumn"] = column, ["Name"] = name, ["TypeFullName"] = Namespace + type };
            JsonObject Placed(string field) => new() { ["Layout"] = new JsonObject { ["FieldName"] = field, ["Name"] = "", ["TypeFullName"] = Namespace + "FieldLayoutDesign" } };
            var id = Field("IdFieldDesign", "Id", "ProjectId");
            id["IsManualInput"] = true;
            var total = Field("NumberFieldDesign", "Total", "Total");
            if (suppressedOnTotal.Length != 0) total["SuppressedDesignChecks"] = new JsonArray(suppressedOnTotal.Select(e => (JsonNode)e).ToArray());
            WriteJson(Path.Combine("Modules", "Project.mod.json"), new JsonObject
            {
                ["Name"] = "Project",
                ["DataSourceName"] = DataSourceName,
                ["DbTable"] = TableName,
                ["Fields"] = new JsonArray(id, Field("TextFieldDesign", "Name", "Name"), Field("NumberFieldDesign", "Owner", "Owner"), total),
                ["DetailLayouts"] = new JsonObject
                {
                    [""] = new JsonObject
                    {
                        ["Layout"] = new JsonObject
                        {
                            ["Name"] = "",
                            ["Rows"] = new JsonArray(new JsonObject { ["Columns"] = new JsonArray(Placed("Id"), Placed("Name"), Placed("Owner"), Placed("Total")) }),
                            ["TypeFullName"] = Namespace + "GridLayoutDesign",
                        },
                    },
                },
            });
        }

        /// <summary>メタ情報のファイル (GoogleSheetsMetadataFile の形式。Projects の表 1 つ) を ServerFiles に置く (デザイナを開く前に呼ぶ)。</summary>
        public void WriteMetadataFile()
        {
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(MetadataFile)!);
            File.WriteAllText(MetadataFile, $$"""
                {
                  "Tables": [
                    {
                      "Name": "{{TableName}}",
                      "SheetId": 101,
                      "Title": "Projects",
                      "Key": "ProjectId",
                      "Columns": [
                        { "Name": "ProjectId", "Type": "String" },
                        { "Name": "Name", "Type": "String" }
                      ]
                    }
                  ]
                }
                """);
        }

        void WriteJson(string name, JsonNode node)
            => File.WriteAllText(Path.Combine(Directory, name), node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        /// <summary>前回開いていたタブの復元を止める。</summary>
        public void CleanIdeState()
        {
            var ide = Path.Combine(Directory, ".ide");
            if (System.IO.Directory.Exists(ide)) System.IO.Directory.Delete(ide, true);
        }

        public void Dispose()
        {
            _key.Dispose();
            try
            {
                if (System.IO.Directory.Exists(Root)) System.IO.Directory.Delete(Root, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
