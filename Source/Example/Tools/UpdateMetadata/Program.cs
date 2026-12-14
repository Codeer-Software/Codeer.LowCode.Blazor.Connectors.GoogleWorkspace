using System.Text.Json;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.SystemSettings;

// デザインのプロジェクトのメタ情報 (ServerFiles の googlesheets.<データソース名>.metadata.json) を、Google スプレッドシートから取り直して書く。
// デザイナのメニューのメタ情報の更新と同じことを、画面なしで行う。
// 使い方: UpdateMetadata <デザインのフォルダ>
// 接続文字列は、そのフォルダの designer.settings.Development.json の ConnectionStrings:GoogleSheets を使う。無ければ環境変数 ConnectionStrings__GoogleSheets。
const string DataSourceName = "GoogleSheets";
if (args.Length != 1)
{
    Console.Error.WriteLine("使い方: UpdateMetadata <デザインのフォルダ>");
    return 2;
}

var designDirectory = Path.GetFullPath(args[0]);
var settingsPath = Path.Combine(designDirectory, "designer.settings.Development.json");
string? connectionString = null;
if (File.Exists(settingsPath))
{
    using var settings = JsonDocument.Parse(File.ReadAllText(settingsPath));
    if (settings.RootElement.TryGetProperty("ConnectionStrings", out var connectionStrings) && connectionStrings.TryGetProperty(DataSourceName, out var value))
        connectionString = value.GetString();
}
if (string.IsNullOrWhiteSpace(connectionString)) connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__" + DataSourceName);
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine($"接続文字列がありません ({settingsPath} の ConnectionStrings:{DataSourceName} か、環境変数 ConnectionStrings__{DataSourceName})。");
    return 1;
}

var dataSource = new DataSource
{
    Name = DataSourceName,
    DataSourceType = DataSourceType.Connector,
    ConnectionString = connectionString,
};
try
{
    var connection = GoogleSheetsConnection.FromDataSources([dataSource]).Single();
    await GoogleSheetsMetadataFile.UpdateAsync(connection, designDirectory);
}
catch (GoogleWorkspaceException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
Console.WriteLine("メタ情報を更新しました。");
return 0;
