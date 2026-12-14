using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Harness;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest;

/// <summary>
/// Example/Design に置いたメタ情報 (ServerFiles/googlesheets.GoogleSheets.metadata.json) が、モックのタブから取り直したものと同じであること
/// (モックのデータを変えたらメタ情報も取り直す: Example/Tools/UpdateMetadata)。
/// </summary>
public class ExampleMetadataTest
{
    [Test]
    public async Task メタ情報はモックから取り直したものと同じ()
    {
        await using var mock = await MockServer.StartAsync();
        var design = FindDesignDirectory();
        var copy = Path.Combine(Path.GetTempPath(), "GoogleWorkspaceMetadataTest", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(copy);
        try
        {
            var dataSource = new SystemSettings.DataSource { Name = "GoogleSheets", DataSourceType = SystemSettings.DataSourceType.Connector, ConnectionString = mock.ConnectionString(allowWrite: false) };
            var connection = Server.GoogleSheetsConnection.FromDataSources([dataSource]).Single();
            await Server.GoogleSheetsMetadataFile.UpdateAsync(connection, copy);

            const string name = "googlesheets.GoogleSheets.metadata.json";
            var expected = JsonNode.Parse(File.ReadAllText(Path.Combine(copy, "ServerFiles", name)));
            var actual = JsonNode.Parse(File.ReadAllText(Path.Combine(design, "ServerFiles", name)));
            JsonNode.DeepEquals(actual, expected).IsTrue();
        }
        finally
        {
            Directory.Delete(copy, true);
        }
    }

    static string FindDesignDirectory()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "Example", "Design");
            if (Directory.Exists(path)) return path;
        }
        throw new DirectoryNotFoundException("Source/Example/Design was not found above the test output folder.");
    }
}
