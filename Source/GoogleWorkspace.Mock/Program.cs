using GoogleWorkspace.Mock;
using System.Text.Json;

//Google Workspace (トークン・Sheets API v4・Chat API v1) のモック。
//  dotnet run --project Source/GoogleWorkspace.Mock [-- --urls http://localhost:5091] [--data <mock-data.json>]
var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
if (string.IsNullOrEmpty(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://localhost:5091");

var dataPath = builder.Configuration["data"];
dataPath = string.IsNullOrEmpty(dataPath) ? Path.Combine(AppContext.BaseDirectory, "mock-data.json") : Path.GetFullPath(dataPath);
MockGoogleWorkspace mock;
try
{
    mock = MockGoogleWorkspace.FromFile(dataPath);
}
catch (Exception e) when (e is InvalidDataException || e is JsonException || e is IOException || e is InvalidOperationException)
{
    Console.Error.WriteLine($"データのファイルを読めません ({dataPath}): {e.Message}");
    return 1;
}

var app = builder.Build();
app.MapMockGoogleWorkspace(mock);

app.Lifetime.ApplicationStarted.Register(() =>
{
    var url = app.Urls.FirstOrDefault(e => e.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) ?? app.Urls.FirstOrDefault() ?? "http://localhost:5091";
    var uri = new UriBuilder(url);
    if (uri.Host is "0.0.0.0" or "[::]" or "::" or "+" or "*") uri.Host = "localhost";
    var host = uri.Uri.GetLeftPart(UriPartial.Authority);

    Console.WriteLine();
    Console.WriteLine("Google Workspace (Sheets・Chat) のモックを起動しました");
    Console.WriteLine($"  接続文字列に足す項目: ApiUrl={host}/;TokenUrl={host}/token");
    Console.WriteLine("  サービス アカウントの鍵は、形の正しい RSA の鍵なら何でも通ります (署名は確かめません)");
    Console.WriteLine($"  状態の確認・リセット: {host}{MockGoogleWorkspaceEndpoints.ControlPath}/requests・/messages・/reset (POST)・/faults (POST / DELETE)・/revoke-tokens (POST)");
    Console.WriteLine("データ: " + dataPath);
    Console.WriteLine();
    Console.WriteLine("データはこのプロセスの中だけにあります。止めると初期データに戻ります。終了は Ctrl+C。");
    Console.WriteLine();
});

app.Run();
return 0;

/// <summary>テストから WebApplicationFactory などで立てるための宣言。</summary>
public partial class Program { }
