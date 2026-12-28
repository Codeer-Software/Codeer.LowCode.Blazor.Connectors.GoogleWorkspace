using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.Repository.Data;
using GoogleWorkspace.Mock;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.MockHarness;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test;

// 総点検の結果のチェック (Docs/Reviews/GoogleWorkspace-Inspection-Check.md) で使ったテスト。対象は 7b31819。
// .Test のプロジェクトに置けば、そのまま流せる (Google には接続しない)。
// 今のコードでは、1 件目だけが失敗する。モックで通ることは、実物の Google で確かめたことにはならない。
// その後 (2026-12-28): A と B を直したので、直した後のコードでは、4 件とも通る。1・3・4 件目と同じ形のテストは、WriteTest に移してある。
[TestFixture]
public class GoogleWorkspaceInspectionCheckTests
{
    MockHarness _h = null!;

    [SetUp]
    public async Task SetUp() => _h = await MockHarness.StartAsync();

    [TearDown]
    public async Task TearDown() => await _h.DisposeAsync();

    [Test]
    public async Task 更新の確かめの前に最後の列が消されて数式の見出しの列が詰まっても別の列に書かない()
    {
        // 総点検の B の、別の起こし方。表の右 (定義の外) に、見出しが数式の列がある。
        // タブを読んだ後・確かめの前に、定義の最後の列 (DueDate) が消されると、数式の見出しの列が、その位置に来る
        _h.EditSheet(ProjectsSheet, s => s.SetCell(1, 5, Cell("DueDate")));
        var columns = (await _h.Connection.GetTableDefinitionAsync("Projects")).SheetColumns.Count();
        _h.EditSheet(ProjectsSheet, s => s.SetCell(1, columns, Cell(new JsonObject { ["formula"] = "={\"Total\";ARRAYFORMULA(E2:E*2)}", ["value"] = "Total" })));
        var done = false;
        _h.Mock.BeforeHandle = (request, _) =>
        {
            if (done || !request.Path.EndsWith(":batchGetByDataFilter", StringComparison.Ordinal)) return;
            done = true;
            _h.EditSheet(ProjectsSheet, s =>
            {
                foreach (var row in s.Rows)
                    if (columns - 1 < row.Count) row.RemoveAt(columns - 1);
            });
        };

        var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["DueDate"] = new DateFieldData { Value = new DateOnly(2027, 3, 1) });

        TestContext.WriteLine($"result: {result.ExceptionMessage}");
        Assert.That(done, Is.True);
        Assert.That(_h.Mock.GetSheet(SpreadsheetId, ProjectsSheet).Cell(3, columns - 1)?.Value, Is.Null);
    }

    [Test]
    public async Task キーを変える更新の目印の要求が429で待っている間に同じキーの行が足されるとキーが重なる()
    {
        // 今の動きの記録 (守られてほしい結果ではない)。新しいキーの重なりは、タブを読んだときの値で 1 回だけ確かめる。
        // 目印を付ける要求が 429 で待った後は、タブを読み直さないので、待っている間に足された行に気づかない
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429 });
        var done = false;
        _h.Connection.Delay = (_, _) =>
        {
            if (!done)
            {
                done = true;
                _h.EditSheet(ProjectsSheet, s => s.SetCell(5, 0, Cell("000040")));
            }
            return Task.CompletedTask;
        };

        var result = await _h.Connector.UpdateAsync(new ConnectorUpdateCommand
        {
            TableName = "Projects",
            Key = new() { new ConnectorColumnValue { ColumnName = "ProjectId", Value = "000032" } },
            Values = new() { new ConnectorColumnValue { ColumnName = "ProjectId", Value = "000040" } },
        });

        Assert.That(done, Is.True);
        Assert.That(result.IsUpdated, Is.True);
        Assert.That(_h.Rows(ProjectsSheet).Count(r => Equals(r.ElementAtOrDefault(0), "000040")), Is.EqualTo(2));
    }

    [Test]
    public async Task トークンの寿命が5分より短くても更新が終わる()
    {
        // A の直しの見張り。「持ち回りの期限 (本当の期限の 5 分前) を過ぎていたら、送らずに戻る」だけの直しだと、
        // 取ったばかりのトークンも、いつも期限切れと見なすので、書き込みの錠を持ったまま、終わらない繰り返しになる
        _h.Mock.TokenLifetimeSeconds = 200;

        var update = Task.Run(() => _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));
        var isFinished = await Task.WhenAny(update, Task.Delay(5000)) == update;
        TestContext.WriteLine($"finished: {isFinished}, requests: {_h.Mock.Requests.Count}");
        // 終わらないときは、読み出しを断って、繰り返しを止める
        if (!isFinished) _h.Mock.AddFault(new MockFault { Method = "GET", Status = 403, Count = int.MaxValue });

        Assert.That(isFinished, Is.True);
        Assert.That((await update).ExceptionMessage, Is.Empty);
        Assert.That(_h.Rows(ProjectsSheet)[2][3], Is.EqualTo("完了"));
    }

    [Test]
    public async Task 足す要求が何度も401で断られたら打ち切ってエラー()
    {
        // A の直しの見張り。401 で確かめ直す形にしても、回数に上限があること (今は 2 回。直した案では 4 回)
        _h.Mock.BeforeHandle = (request, mock) =>
        {
            if (request.Path.EndsWith(":append", StringComparison.Ordinal)) mock.RevokeTokens();
        };

        var add = Task.Run(() => _h.AddAsync("Project", "000034", d => d.Fields["Name"] = new TextFieldData { Value = "研修室改修" }));
        var isFinished = await Task.WhenAny(add, Task.Delay(5000)) == add;
        TestContext.WriteLine($"finished: {isFinished}, appends: {_h.Mock.Requests.Count(e => e.Path.EndsWith(":append", StringComparison.Ordinal))}");
        if (!isFinished) _h.Mock.BeforeHandle = null;

        Assert.That(isFinished, Is.True);
        Assert.That((await add).ExceptionMessage, Does.Contain("401"));
        Assert.That(_h.Rows(ProjectsSheet), Has.Count.EqualTo(4));
    }
}
