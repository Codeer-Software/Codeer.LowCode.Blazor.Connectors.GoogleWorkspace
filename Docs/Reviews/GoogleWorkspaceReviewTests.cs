using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.Repository.Data;
using GoogleWorkspace.Mock;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.MockHarness;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test;

// レビュー対象 ff45850。既存の .Test プロジェクトに置く。Google には接続しない。
// 各テストは期待する安全な結果を検証する。現行版では指摘箇所で失敗する。
[TestFixture]
public class GoogleWorkspaceReviewTests
{
    // 待機中に共同編集者がシートを変更する。実際の時間待ちは行わない。
    static void DuringBackoff(MockHarness h, string path, Action change, int skip = 0)
    {
        h.Mock.AddFault(new MockFault { Method = "POST", PathContains = path, Status = 429,
            RetryAfterSeconds = 8, Skip = skip });
        h.Connection.Delay = (delay, _) =>
        {
            TestContext.WriteLine($"429, retry after {delay.TotalSeconds} seconds");
            change();
            return Task.CompletedTask;
        };
    }

    [Test]
    public async Task 削除の再送待ちに対象が消えても直下の案件を消さない()
    {
        await using var h = await MockHarness.StartAsync();
        // 最初の batchUpdate は目印の作成。次の物理削除にだけ 429 を返す。
        DuringBackoff(h, ":batchUpdate", () => h.EditSheet(ProjectsSheet, s => s.Rows.RemoveAt(2)), skip: 1);
        var result = await h.DeleteAsync("Project", "000032");
        TestContext.WriteLine(result.ExceptionMessage);
        Assert.That(h.Rows(ProjectsSheet).Skip(1).Select(r => r[0]), Does.Contain("000033"));
    }

    [Test]
    public async Task 更新の再送待ちに列を挿入しても担当者を上書きしない()
    {
        await using var h = await MockHarness.StartAsync();
        DuringBackoff(h, ":batchUpdateByDataFilter", () => h.EditSheet(ProjectsSheet, s =>
        {
            foreach (var row in s.Rows) row.Insert(1, null);
            s.SetCell(1, 1, Cell("NewColumn"));
        }));
        var result = await h.UpdateAsync("Project", "000032",
            data => data.Fields["Status"] = new TextFieldData { Value = "完了" });
        TestContext.WriteLine($"error={result.ExceptionMessage}");
        var rows = h.Rows(ProjectsSheet);
        var row = rows.Single(r => Equals(r[0], "000032"));
        Assert.That(row[rows[0].IndexOf("Owner")], Is.EqualTo("U01"));
    }

    [Test]
    public async Task 追加の再送待ちにタブ名が入れ替わっても別のタブに書かない()
    {
        await using var h = await MockHarness.StartAsync();
        DuringBackoff(h, ":append", () =>
        {
            h.EditSheet(ProjectsSheet, s => s.Title = "Projects_Old");
            h.EditSheet(RequestsSheet, s => s.Title = "Projects");
        });
        var result = await h.AddAsync("Project", "000034",
            data => data.Fields["Name"] = new TextFieldData { Value = "新規案件" });
        TestContext.WriteLine($"error={result.ExceptionMessage}");
        Assert.That(h.Rows(RequestsSheet).Skip(1).Select(r => r[0]), Does.Not.Contain("000034"));
    }

    [Test]
    public async Task 上限到達済みなら追記を送信せず表の読み書きを維持する()
    {
        await using var h = await MockHarness.StartAsync(extra: [("MaxRows", "3")]);
        var definition = await h.Connection.GetTableDefinitionAsync("Projects");
        Assert.That((await h.Connection.ReadTableAsync(definition)).Rows, Has.Count.EqualTo(3));
        var result = await h.AddAsync("Project", "000034",
            data => data.Fields["Name"] = new TextFieldData { Value = "新規案件" });
        TestContext.WriteLine($"error={result.ExceptionMessage}, count={h.Rows(ProjectsSheet).Count - 1}");
        try { await h.Connection.ReadTableAsync(definition); }
        catch (GoogleWorkspaceException e) { Assert.Fail("追加後に読取不能 " + e.Message); }
        Assert.That(h.WriteRequests, Is.Empty);
        Assert.That(result.ExceptionMessage, Does.Contain("MaxRows"));
    }

    [Test]
    public async Task 数式を含む列でも手入力した行のキー漏れを検出する()
    {
        await using var h = await MockHarness.StartAsync();
        h.EditSheet(ProjectsSheet, s =>
        {
            s.SetCell(2, 4, new MockCell { Formula = "=15000", Value = 15000m });
            s.SetCell(5, 4, new MockCell { Value = 50000m }); // A5 は空、E5 は手入力
        });
        var definition = await h.Connection.GetTableDefinitionAsync("Projects");
        var error = Assert.CatchAsync<GoogleWorkspaceException>(async () =>
        {
            var table = await h.Connection.ReadTableAsync(definition);
            TestContext.WriteLine("Returned rows: " + string.Join(", ", table.RowNumbers));
        });
        Assert.That(error!.Message, Does.Contain("row 5").And.Contain("is empty"));
    }

    [Test]
    public async Task 読取中に上へ空行が入っても最終行を黙って落とさない()
    {
        await using var h = await MockHarness.StartAsync();
        h.EditSheet(ProjectsSheet, s => s.RowCount = s.Rows.Count);
        var definition = await h.Connection.GetTableDefinitionAsync("Projects");
        h.Mock.BeforeHandle = (req, mock) =>
        {
            if (req.Method != "GET" || !req.Query.ContainsKey("ranges")) return;
            mock.BeforeHandle = null;
            TestContext.WriteLine("Read range: " + req.Query["ranges"]);
            mock.EditSheet(SpreadsheetId, ProjectsSheet, s => { s.Rows.Insert(1, new()); s.RowCount++; });
        };
        try
        {
            var table = await h.Connection.ReadTableAsync(definition);
            Assert.That(table.Rows.Select(r => r["ProjectId"]), Is.EquivalentTo(new[] { "000031", "000032", "000033" }));
        }
        catch (GoogleWorkspaceException e) when (e.Kind == GoogleWorkspaceErrorKind.Conflict) { }
    }

    [Test]
    public async Task 対象タブの設定が空なら既存のメタ情報を消さない()
    {
        await using var h = await MockHarness.StartAsync();
        var dir = Directory.CreateTempSubdirectory("gs-review-").FullName;
        try
        {
            await GoogleSheetsMetadataFile.UpdateAsync(h.Connection, dir);
            var path = Path.Combine(dir, "ServerFiles", "googlesheets.GS.metadata.json");
            var original = File.ReadAllText(path);
            Assert.That(JsonNode.Parse(original)!["Tables"]!.AsArray(), Has.Count.EqualTo(2));
            try
            {
                var invalid = h.CreateConnection(MockHarness.ConnectionString(sheets: ",,"));
                await GoogleSheetsMetadataFile.UpdateAsync(invalid, dir);
            }
            catch (GoogleWorkspaceException e) { TestContext.WriteLine(e.Message); }
            Assert.That(File.ReadAllText(path), Is.EqualTo(original));
        }
        finally { Directory.Delete(dir, true); }
    }
}
