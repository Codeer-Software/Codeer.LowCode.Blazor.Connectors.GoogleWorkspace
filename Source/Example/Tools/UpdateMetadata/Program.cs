using System.Text.Json;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.SystemSettings;

// デザインのプロジェクトのメタ情報 (ServerFiles の googlesheets.<データソース名>.metadata.json) を、Google スプレッドシートから取り直して書く。
// デザイナのメニューのメタ情報の更新と同じことを、画面なしで行う。前のファイルから型か読み取り専用が変わった列と、型を決められずに文字にした列があれば、一覧にする。
// 使い方: UpdateMetadata <デザインのフォルダ>
// 接続文字列は、そのフォルダの designer.settings.Development.json の ConnectionStrings:GoogleSheets を使う。無ければ環境変数 ConnectionStrings__GoogleSheets。
const string DataSourceName = "GoogleSheets";
if (args.Length != 1)
{
    Console.Error.WriteLine("使い方: UpdateMetadata <デザインのフォルダ>");
    return 2;
}

var designDirectory = Path.GetFullPath(args[0]);
//打ち間違えたフォルダーに、メタ情報のファイルを作らない
if (!File.Exists(Path.Combine(designDirectory, "app.clprj")))
{
    Console.Error.WriteLine($"デザインのフォルダではありません (app.clprj がありません): {designDirectory}");
    return 1;
}
var settingsPath = Path.Combine(designDirectory, "designer.settings.Development.json");
string? connectionString = null;
if (File.Exists(settingsPath))
{
    try
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(settingsPath));
        if (settings.RootElement.ValueKind == JsonValueKind.Object && settings.RootElement.TryGetProperty("ConnectionStrings", out var connectionStrings) &&
            connectionStrings.ValueKind == JsonValueKind.Object && connectionStrings.TryGetProperty(DataSourceName, out var value) && value.ValueKind == JsonValueKind.String)
            connectionString = value.GetString();
    }
    catch (JsonException)
    {
        Console.Error.WriteLine($"設定のファイルを JSON として読めません: {settingsPath}");
        return 1;
    }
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
GoogleSheetsMetadataUpdateResult result;
try
{
    //Provider が GoogleSheets でない接続文字列は、FromDataSources が飛ばす
    var connection = GoogleSheetsConnection.FromDataSources([dataSource]).FirstOrDefault();
    if (connection == null)
    {
        Console.Error.WriteLine("接続文字列が Google スプレッドシートのものではありません (Provider=GoogleSheets;... の形で書きます)。");
        return 1;
    }
    result = await GoogleSheetsMetadataFile.UpdateAsync(connection, designDirectory);
}
catch (GoogleWorkspaceException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
Console.WriteLine("メタ情報を更新しました。");
if (result.ChangedColumns.Count != 0)
{
    // 型の違う値が混ざった列・値の無くなった列は String に、数式の入った列は読み取り専用になる。その列に結んだフィールドを確かめる
    Console.WriteLine("前のメタ情報から、型か読み取り専用が変わった列があります。スプレッドシートを直して更新し直すか、その列に結んだフィールドを確かめてください。");
    foreach (var change in result.ChangedColumns)
    {
        var parts = new List<string>();
        if (change.IsTypeChanged) parts.Add($"型 {change.PreviousType} → {change.Type}");
        if (change.IsReadOnlyChanged) parts.Add(change.IsReadOnly ? "読み取り専用になった" : "読み取り専用でなくなった");
        Console.WriteLine($"  {change.Table} / {change.Column}: {string.Join("・", parts)}");
    }
}
if (result.TypeNotes.Count != 0)
{
    // 文字の列として使う列は、メタ情報のファイルのその列に "KeepType": true を書くと、次から出ない
    Console.WriteLine("型を決められずに、文字 (String) の列にした列があります。日付・数・真偽として使う列は、スプレッドシートを直して更新し直してください。");
    foreach (var note in result.TypeNotes)
    {
        var reason = note.Kind == GoogleSheetsTypeNoteKind.NoValues ? "値が無い" : $"{note.MajorType} の値の列の {note.OddRow} 行目に、{note.OddType} の値がある";
        Console.WriteLine($"  {note.Table} / {note.Column}: {reason}");
    }
}
return 0;
