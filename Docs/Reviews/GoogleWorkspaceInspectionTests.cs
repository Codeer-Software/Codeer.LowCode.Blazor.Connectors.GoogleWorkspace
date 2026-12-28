using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.Repository.Data;
using GoogleWorkspace.Mock;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.MockHarness;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test;

// 総点検 (Docs/Reviews/GoogleWorkspace-Inspection-Result.md) で使ったテスト。対象は 17ef73c (ソースは 430623b と同じ)。
// .Test のプロジェクトに置けば、そのまま流せる (Google には接続しない。モックと、本物のコネクターと、本体の ModuleDataIO)。
// - GoogleWorkspaceInspectionViolationTests: 基準を破る形のうち、直せるもの。守られてほしい結果を確かめるので、今のコードでは失敗する (6 件)
// - GoogleWorkspaceInspectionBehaviorTests: 表の根拠にした、今の動き。今のコードで通る (防げない残りと、約束の範囲の動きの記録も、ここに入れた。コメントに「防げない残り」「依頼の疑問」と書いてあるもの)
// モックで通ることは、実物の Google で確かめたことにはならない。
// その後 (2026-12-28): A (トークンの取り直しの待ち) と B (数式の見出しの列) を直したので、直した後のコードでは、32 件とも通る。同じ形のテストは、WriteTest・ConnectionTest に移してある。
// さらにその後 (2026-12-28): 7 章の 1 を実物で確かめて、モックの values:append を合わせた。「モックでは足す前に見出しの上へ行が挿し込まれても表の続きに入る」は、今のモックでは通らない
// (実物は、空になった 1 行目に行を挿し込む。コネクターは、応答で気づいて結果不明のエラーにする。今のテストは、WriteTest の「足す要求の直前に見出しの上へ空の行が挿し込まれて見出しの行の位置に入ったら結果不明で伝える」)。

/// <summary>
/// 基準を破る形の再現。今のコードでは 6 件とも失敗する。
/// 1〜5 件目は、位置で書く要求 (追加・更新・削除) の前に、トークンの口で待つ形。6 件目は、更新の確かめが、数式の見出しの列の挿し込みを通す形。
/// </summary>
[TestFixture]
public class GoogleWorkspaceInspectionViolationTests
{
    MockHarness _h = null!;

    [SetUp]
    public async Task SetUp() => _h = await MockHarness.StartAsync();

    [TearDown]
    public async Task TearDown() => await _h.DisposeAsync();

    // 取り直しのトークンの要求を 1 回 503 で断り、コネクターが待っている間に、ほかの人がタブを変える (待つ時間は進めない)
    void EditDuringTokenWait(Action edit)
    {
        // 1 回目のトークンの要求 (最初の読み出しの前) は通す
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/token", Status = 503, Skip = 1 });
        var done = false;
        _h.Connection.Delay = (delay, _) =>
        {
            lock (_h.Delays) _h.Delays.Add(delay);
            if (!done)
            {
                done = true;
                edit();
            }
            return Task.CompletedTask;
        };
    }

    // at の要求を受けた時に、コネクターの時計を 2 時間進める (持っているトークンの期限が切れ、次の要求の前にトークンを取り直す)
    void ExpireTokenAt(Func<MockRequest, bool> at)
    {
        var now = DateTimeOffset.UtcNow;
        _h.Connection.Now = () => now;
        var expired = false;
        _h.Mock.BeforeHandle = (request, _) =>
        {
            if (expired || !at(request)) return;
            expired = true;
            now += TimeSpan.FromHours(2);
        };
    }

    // at の要求が 401 で断られる (その要求を受けた時に、モックが出したトークンを全部取り消す)
    void RevokeTokenAt(Func<MockRequest, bool> at)
    {
        var revoked = false;
        _h.Mock.BeforeHandle = (request, mock) =>
        {
            if (revoked || !at(request)) return;
            revoked = true;
            mock.RevokeTokens();
        };
    }

    static bool IsCheck(MockRequest request) => request.Path.EndsWith(":batchGetByDataFilter", StringComparison.Ordinal);
    static bool IsUpdate(MockRequest request) => request.Path.EndsWith(":batchUpdateByDataFilter", StringComparison.Ordinal);
    static bool IsDeleteRow(MockRequest request) => request.Body.Contains("deleteDimension", StringComparison.Ordinal);
    static bool IsAppend(MockRequest request) => request.Path.EndsWith(":append", StringComparison.Ordinal);

    void InsertColumnBeforeName() => _h.EditSheet(ProjectsSheet, s =>
    {
        foreach (var row in s.Rows) row.Insert(1, null);
        s.SetCell(1, 1, Cell("NewColumn"));
    });

    static void FillProject(ModuleData data)
    {
        data.Fields["Name"] = new TextFieldData { Value = "研修室改修" };
        data.Fields["Owner"] = new TextFieldData { Value = "U02" };
        data.Fields["Status"] = new TextFieldData { Value = "新規" };
    }

    object? CellOf(string id, string header)
    {
        var rows = _h.Rows(ProjectsSheet);
        return rows.Single(r => Equals(r.ElementAtOrDefault(0), id))[rows[0].IndexOf(header)];
    }

    [Test]
    public async Task 更新の確かめの前に最後の列の前へ数式の見出しの列が挿し込まれても別の列に書かない()
    {
        // タブを読んだ後・確かめの前に、定義の最後の列 (DueDate) の前へ、見出しが数式の列 (見出しに配列数式を書く形) が入る。
        // 確かめは、数式のまま読んだ見出しが「=」で始まる列を、見比べずに通す。最後の列の位置にその列が来ると、右へずれた DueDate に気づかずに、DueDate の値を新しい列に書く
        var done = false;
        _h.Mock.BeforeHandle = (request, _) =>
        {
            if (done || !IsCheck(request)) return;
            done = true;
            _h.EditSheet(ProjectsSheet, s =>
            {
                foreach (var row in s.Rows) row.Insert(5, null);
                s.SetCell(1, 5, Cell(new JsonObject { ["formula"] = "={\"Total\";ARRAYFORMULA(E2:E*2)}", ["value"] = "Total" }));
            });
        };

        var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["DueDate"] = new DateFieldData { Value = new DateOnly(2027, 3, 1) });

        TestContext.WriteLine($"result: {result.ExceptionMessage}");
        // 挿し込まれた列 (F 列) の 3 行目には、何も書かれていないこと
        Assert.That(_h.Mock.GetSheet(SpreadsheetId, ProjectsSheet).Cell(3, 5), Is.Null);
    }

    [Test]
    public async Task 更新の確かめの後にトークンの期限が切れて取り直しを待つ間に列が挿し込まれても別の列に書かない()
    {
        // 確かめ (目印の行と見出しを読む) は通った。書く要求の前に、トークンの期限が切れていて、取り直しで待つ。
        // 待った後に、確かめ直さずに書く要求を送ると、Status の値が、1 つ左の Owner の列に入る
        ExpireTokenAt(IsCheck);
        EditDuringTokenWait(InsertColumnBeforeName);

        var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

        TestContext.WriteLine($"result: {result.ExceptionMessage}");
        Assert.That(CellOf("000032", "Owner"), Is.EqualTo("U01"));
    }

    [Test]
    public async Task 更新の書く要求が401で断られて取り直しを待つ間に列が挿し込まれても別の列に書かない()
    {
        RevokeTokenAt(IsUpdate);
        EditDuringTokenWait(InsertColumnBeforeName);

        var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

        TestContext.WriteLine($"result: {result.ExceptionMessage}");
        Assert.That(CellOf("000032", "Owner"), Is.EqualTo("U01"));
    }

    [Test]
    public async Task 削除の確かめの後にトークンの期限が切れて取り直しを待つ間に同じ行が消されても別の行を消さない()
    {
        // 待った後に、同じ要求 (行番号で消す) を送ると、詰まってその番号に来た 000033 を消す (今のコードは、消した後に気づいて、結果不明で伝える)
        ExpireTokenAt(IsCheck);
        EditDuringTokenWait(() => _h.EditSheet(ProjectsSheet, s => s.Rows.RemoveAt(2)));

        var result = await _h.DeleteAsync("Project", "000032");

        TestContext.WriteLine($"result: {result.ExceptionMessage}");
        Assert.That(_h.Rows(ProjectsSheet).Skip(1).Select(r => r[0]), Has.Member("000033"));
    }

    [Test]
    public async Task 削除の消す要求が401で断られて取り直しを待つ間に同じ行が消されても別の行を消さない()
    {
        RevokeTokenAt(IsDeleteRow);
        EditDuringTokenWait(() => _h.EditSheet(ProjectsSheet, s => s.Rows.RemoveAt(2)));

        var result = await _h.DeleteAsync("Project", "000032");

        TestContext.WriteLine($"result: {result.ExceptionMessage}");
        Assert.That(_h.Rows(ProjectsSheet).Skip(1).Select(r => r[0]), Has.Member("000033"));
    }

    [Test]
    public async Task 追加の足す要求が401で断られて取り直しを待つ間にタブの名前が入れ替わっても別のタブに足さない()
    {
        // 足す要求は、タブを名前で指す。待った後に同じ要求を送ると、元の名前を付けられた別のタブ (102) に行が入る
        RevokeTokenAt(IsAppend);
        EditDuringTokenWait(() =>
        {
            _h.EditSheet(ProjectsSheet, s => s.Title = "Projects_Old");
            _h.EditSheet(RequestsSheet, s => s.Title = "Projects");
        });
        var requests = _h.Rows(RequestsSheet).Count;

        var result = await _h.AddAsync("Project", "000034", FillProject);

        TestContext.WriteLine($"result: {result.ExceptionMessage}");
        Assert.That(_h.Rows(RequestsSheet), Has.Count.EqualTo(requests));
    }
}

/// <summary>表の根拠にした、今の動き。今のコードで通る。</summary>
[TestFixture]
public class GoogleWorkspaceInspectionBehaviorTests
{
    MockHarness _h = null!;

    [SetUp]
    public async Task SetUp() => _h = await MockHarness.StartAsync();

    [TearDown]
    public async Task TearDown() => await _h.DisposeAsync();

    // at の要求をモックが処理する直前に、1 回だけ、ほかの人がタブを変える
    void Before(Func<MockRequest, bool> at, Action edit)
    {
        var done = false;
        _h.Mock.BeforeHandle = (request, _) =>
        {
            if (done || !at(request)) return;
            done = true;
            edit();
        };
    }

    // 429 で断られて、コネクターが待っている間に、1 回だけ、ほかの人がタブを変える
    void DuringWait(Action edit)
    {
        var done = false;
        _h.Connection.Delay = (delay, _) =>
        {
            lock (_h.Delays) _h.Delays.Add(delay);
            if (!done)
            {
                done = true;
                edit();
            }
            return Task.CompletedTask;
        };
    }

    static bool IsGrid(MockRequest request) => request.Method == "GET" && request.Query.ContainsKey("ranges");
    static bool IsMark(MockRequest request) => request.Body.Contains("createDeveloperMetadata", StringComparison.Ordinal) && !request.Body.Contains("deleteDimension", StringComparison.Ordinal);
    static bool IsCheck(MockRequest request) => request.Path.EndsWith(":batchGetByDataFilter", StringComparison.Ordinal);
    static bool IsUpdate(MockRequest request) => request.Path.EndsWith(":batchUpdateByDataFilter", StringComparison.Ordinal);
    static bool IsDeleteRow(MockRequest request) => request.Body.Contains("deleteDimension", StringComparison.Ordinal);
    static bool IsAppend(MockRequest request) => request.Path.EndsWith(":append", StringComparison.Ordinal);

    static void FillProject(ModuleData data)
    {
        data.Fields["Name"] = new TextFieldData { Value = "研修室改修" };
        data.Fields["Owner"] = new TextFieldData { Value = "U02" };
        data.Fields["Status"] = new TextFieldData { Value = "新規" };
    }

    static void Complete(ModuleData data) => data.Fields["Status"] = new TextFieldData { Value = "完了" };

    List<object?> Keys => _h.Rows(ProjectsSheet).Skip(1).Select(r => r.ElementAtOrDefault(0)).ToList();

    List<object?> Statuses => _h.Rows(ProjectsSheet).Skip(1).Select(r => r.ElementAtOrDefault(3)).ToList();

    static void AssertConflict(ModuleSubmitResult result, string text)
    {
        var e = FindException(result.Exception)!;
        Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
        Assert.That(e.Message, Does.Contain(text).And.Contain("Nothing was written"));
    }

    void InsertRowAboveHeader() => _h.EditSheet(ProjectsSheet, s =>
    {
        s.Rows.Insert(0, new());
        s.RowCount++;
    });

    // ---------------------------------------------------------------- 読み出し

    [Test]
    public async Task 行数を引いた後に行が1つ増えて1つ減っても全部の行を読む()
    {
        // 「もう分かっている残り」の 5 つ目。行数が同じなら、求めた範囲がタブの全体なので、欠ける行は無い (行を読む応答が、1 つの時点の写しである限り)
        _h.EditSheet(ProjectsSheet, s => s.RowCount = s.Rows.Count);
        Before(IsGrid, () => _h.EditSheet(ProjectsSheet, s =>
        {
            // 000031 の前に 1 行足し、000032 を消す (行数は 4 のまま。000033 は 4 行目のまま)
            s.Rows.Insert(1, new() { Cell("000030"), Cell("割り込み") });
            s.Rows.RemoveAt(3);
        }));

        var sheet = await _h.Connection.ReadTableAsync(await _h.Connection.GetTableDefinitionAsync("Projects"));

        Assert.That(sheet.Rows.Select(e => e["ProjectId"]), Is.EqualTo(new object?[] { "000030", "000031", "000033" }));
    }

    [Test]
    public async Task 行を読む前にタブの名前が変わったらエラー()
    {
        var definition = await _h.Connection.GetTableDefinitionAsync("Projects");
        Before(IsGrid, () => _h.EditSheet(ProjectsSheet, s => s.Title = "Renamed"));

        var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => _h.Connection.ReadTableAsync(definition))!;

        // Google の文言のまま (タブの名前が変わったことは、文言からは分かりにくい。やり直せば読める)
        Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
        Assert.That(e.Message, Does.Contain("Unable to parse range"));
        Assert.That((await _h.Connection.ReadTableAsync(definition)).Rows, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task 行を読む前にタブの名前が入れ替わったら別のタブを読まずにエラー()
    {
        var definition = await _h.Connection.GetTableDefinitionAsync("Projects");
        Before(IsGrid, () =>
        {
            _h.EditSheet(ProjectsSheet, s => s.Title = "Projects_Old");
            _h.EditSheet(RequestsSheet, s => s.Title = "Projects");
        });

        var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => _h.Connection.ReadTableAsync(definition))!;

        Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Unknown));
        Assert.That(e.Message, Does.Contain("not in the expected form"));
    }

    [Test]
    public async Task 読み出しは最後の列の前へ挿し込まれた数式の見出しの列に気づく()
    {
        // 読み出しの見出しの照合は、計算した後の値で見比べるので、数式の見出しの列も見分ける (気づかないのは、更新の確かめだけ)
        var definition = await _h.Connection.GetTableDefinitionAsync("Projects");
        _h.EditSheet(ProjectsSheet, s =>
        {
            foreach (var row in s.Rows) row.Insert(5, null);
            s.SetCell(1, 5, Cell(new JsonObject { ["formula"] = "={\"Total\";ARRAYFORMULA(E2:E*2)}", ["value"] = "Total" }));
        });

        var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => _h.Connection.ReadTableAsync(definition))!;

        Assert.That(e.Message, Does.Contain("header row"));
    }

    // ---------------------------------------------------------------- 追加

    [Test]
    public async Task 足す前にタブの名前が変わったら足さずにエラー()
    {
        Before(IsAppend, () => _h.EditSheet(ProjectsSheet, s => s.Title = "Renamed"));

        var result = await _h.AddAsync("Project", "000034", FillProject);

        Assert.That(FindException(result.Exception)!.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
        Assert.That(result.ExceptionMessage, Does.Contain("Unable to parse range"));
        Assert.That(Keys, Is.EqualTo(new object?[] { "000031", "000032", "000033" }));
    }

    [Test]
    public async Task モックでは足す前に見出しの上へ行が挿し込まれても表の続きに入る()
    {
        // 実測が要る: 実物の values:append が、範囲の行 (空になった 1 行目) から表をどう探すかは、見ていない。モックは、範囲の行から下の、最初の値のあるかたまりを表にする
        Before(IsAppend, InsertRowAboveHeader);

        var result = await _h.AddAsync("Project", "000034", FillProject);

        Assert.That(result.ExceptionMessage, Is.Empty);
        Assert.That(_h.Rows(ProjectsSheet).Select(r => r.ElementAtOrDefault(0)), Is.EqualTo(new object?[] { null, "ProjectId", "000031", "000032", "000033", "000034" }));
        // 見出しが 2 行目に下がったので、この後の読み出しは、見出しが違うというエラーになる (黙って読まない)
        var e = Assert.ThrowsAsync<GoogleWorkspaceException>(async () => await _h.Connection.ReadTableAsync(await _h.Connection.GetTableDefinitionAsync("Projects")))!;
        Assert.That(e.Message, Does.Contain("header row"));
    }

    [Test]
    public async Task 別のプロセスが同じキーを同時に足すと表の全体が読めなくなる()
    {
        // 書き込みの錠は、プロセスの中だけ。重なりを確かめた後・足す前に、別のプロセスの追加が入った形 (文書に足す方がよい所)
        Before(IsAppend, () => _h.EditSheet(ProjectsSheet, s => s.SetCell(5, 0, Cell("000034"))));

        var added = await _h.AddAsync("Project", "000034", FillProject);

        Assert.That(added.ExceptionMessage, Is.Empty);
        // どの行の読み出しも、ほかの行の更新も、キーの重なりのエラーになる (片方の行のキーを、スプレッドシートの画面で直すまで)
        var e = Assert.ThrowsAsync<GoogleWorkspaceException>(async () => await _h.Connection.ReadTableAsync(await _h.Connection.GetTableDefinitionAsync("Projects")))!;
        Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
        Assert.That(e.Message, Does.Contain("rows 5 and 6").And.Contain("have the same key"));
        Assert.That((await _h.UpdateAsync("Project", "000031", Complete)).ExceptionMessage, Does.Contain("have the same key"));
    }

    [Test]
    public async Task 追加が429で待っている間に行が上限まで足されたら断る()
    {
        // 依頼の「重点的に見る所」で、一時のテストで見ただけ、とあった形
        await using var h = await MockHarness.StartAsync(extra: new[] { ("MaxRows", (string?)"4") });
        h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":append", Status = 429 });
        var done = false;
        h.Connection.Delay = (_, _) =>
        {
            if (!done)
            {
                done = true;
                h.EditSheet(ProjectsSheet, s => s.SetCell(5, 0, Cell("000040")));
            }
            return Task.CompletedTask;
        };

        var result = await h.AddAsync("Project", "000034", FillProject);

        Assert.That(result.ExceptionMessage, Does.Contain("already has 4 rows").And.Contain("Nothing was written"));
        Assert.That(h.Rows(ProjectsSheet).Skip(1).Select(r => r[0]), Is.EqualTo(new object?[] { "000031", "000032", "000033", "000040" }));
        Assert.That(h.WriteRequests.Count(IsAppend), Is.EqualTo(1));
    }

    // ---------------------------------------------------------------- 更新

    [Test]
    public async Task 目印を付ける前に見出しの上へ行が挿し込まれたら書かない()
    {
        Before(IsMark, InsertRowAboveHeader);

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        AssertConflict(result, "columns of the tab");
        Assert.That(_h.WriteRequests, Is.Empty);
        Assert.That(_h.MarkerCount, Is.EqualTo(0));
    }

    [Test]
    public async Task 確かめた後に見出しの上へ行が挿し込まれても目印の行に書く()
    {
        Before(IsUpdate, InsertRowAboveHeader);

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        Assert.That(result.ExceptionMessage, Is.Empty);
        Assert.That(_h.Rows(ProjectsSheet).Single(r => Equals(r.ElementAtOrDefault(0), "000032"))[3], Is.EqualTo("完了"));
        Assert.That(_h.Rows(ProjectsSheet).Count(r => Equals(r.ElementAtOrDefault(3), "完了")), Is.EqualTo(2));
    }

    [Test]
    public async Task 目印を付ける前にキーが書き換えられたら書かない()
    {
        Before(IsMark, () => _h.EditSheet(ProjectsSheet, s => s.SetCell(3, 0, Cell("000099"))));

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        AssertConflict(result, "were moved while writing");
        Assert.That(_h.WriteRequests, Is.Empty);
        Assert.That(Statuses, Is.EqualTo(new object?[] { "進行中", "進行中", "完了" }));
    }

    [Test]
    public async Task 更新が429で待っている間にキーが別の行へ移ったら書かない()
    {
        // 目印は元の行に付いたまま。読み直しで見つかるのは別の行。目印の行のキーが違うので、どちらにも書かない
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdateByDataFilter", Status = 429 });
        DuringWait(() => _h.EditSheet(ProjectsSheet, s =>
        {
            s.SetCell(3, 0, Cell("000033"));
            s.SetCell(4, 0, Cell("000032"));
        }));

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        AssertConflict(result, "were moved while writing");
        Assert.That(Statuses, Is.EqualTo(new object?[] { "進行中", "進行中", "完了" }));
        Assert.That(_h.MarkerCount, Is.EqualTo(0));
    }

    [Test]
    public async Task 目印を付ける要求が401で断られて取り直しを待つ間に行が消されても別の行に書かない()
    {
        // 目印を付ける要求は、401 の後も、同じ要求 (行番号) を送り直す。目印は別の行に付くが、次の確かめ (キーの見比べ) で止まる
        var revoked = false;
        _h.Mock.BeforeHandle = (request, mock) =>
        {
            if (revoked || !IsMark(request)) return;
            revoked = true;
            mock.RevokeTokens();
        };
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/token", Status = 503, Skip = 1 });
        DuringWait(() => _h.EditSheet(ProjectsSheet, s => s.Rows.RemoveAt(2)));

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        AssertConflict(result, "were moved while writing");
        Assert.That(_h.WriteRequests, Is.Empty);
        Assert.That(Statuses, Is.EqualTo(new object?[] { "進行中", "完了" }));
        Assert.That(_h.MarkerCount, Is.EqualTo(0));
    }

    [Test]
    public async Task 確かめた後に書くセルへ入った数式は上書きする()
    {
        // 依頼の疑問 4。数式の確かめは、書く直前の 1 回だけ。その後 (続けて送る 2 つの要求の間) に入った数式は、見分けられずに上書きする (文書に足す方がよい所)
        Before(IsUpdate, () => _h.EditSheet(ProjectsSheet, s => s.SetCell(3, 3, Cell(new JsonObject { ["formula"] = "=\"x\"", ["value"] = "x" }))));

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        Assert.That(result.ExceptionMessage, Is.Empty);
        var cell = _h.Mock.GetSheet(SpreadsheetId, ProjectsSheet).Cell(3, 3)!;
        Assert.That(cell.Formula, Is.Null);
        Assert.That(cell.Value, Is.EqualTo("完了"));
    }

    [Test]
    public async Task 版を確かめた後に目印の要求が429で待っている間にほかの人が版を進めても書く()
    {
        // 依頼の疑問 3。版 (ExpectedVersion) は、タブを読んだときの値で確かめる。目印を付ける要求・確かめの要求が 429 で待った後は、読み直さない。
        // 本体の約束 (ConnectorUpdateCommand) は「確かめてから書くまでの間に入る別の更新は防げなくてよい」。文書は、楽観ロックの項目を置かない、としている。
        // Amount を版の列に見立てて、本体の楽観ロックと同じ形の命令を、コネクターに直に渡す
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429 });
        DuringWait(() => _h.EditSheet(ProjectsSheet, s =>
        {
            s.SetCell(3, 4, Cell(1m));
            s.SetCell(3, 3, Cell("ほかの人の値"));
        }));

        var result = await _h.Connector.UpdateAsync(new ConnectorUpdateCommand
        {
            TableName = "Projects",
            Key = new() { new ConnectorColumnValue { ColumnName = "ProjectId", Value = "000032" } },
            ExpectedVersion = new ConnectorColumnValue { ColumnName = "Amount", Value = 0m },
            Values = new() { new ConnectorColumnValue { ColumnName = "Status", Value = "完了" }, new ConnectorColumnValue { ColumnName = "Amount", Value = 2m } },
        });

        Assert.That(result.IsUpdated, Is.True);
        var row = _h.Rows(ProjectsSheet)[2];
        Assert.That(row[3], Is.EqualTo("完了"));
        Assert.That(row[4], Is.EqualTo(2m));
    }

    [Test]
    public async Task 版が合わない更新は書かない()
    {
        // ExpectedVersion の分岐は、.Test にテストが無い
        var result = await _h.Connector.UpdateAsync(new ConnectorUpdateCommand
        {
            TableName = "Projects",
            Key = new() { new ConnectorColumnValue { ColumnName = "ProjectId", Value = "000032" } },
            ExpectedVersion = new ConnectorColumnValue { ColumnName = "Amount", Value = 5m },
            Values = new() { new ConnectorColumnValue { ColumnName = "Status", Value = "完了" } },
        });

        Assert.That(result.IsUpdated, Is.False);
        Assert.That(_h.Mock.Requests.Where(e => e.Method != "GET" && e.Path != "/token"), Is.Empty);
    }

    // ---------------------------------------------------------------- 削除

    [Test]
    public async Task 削除の目印を付ける前に見出しの上へ行が挿し込まれたら消さない()
    {
        Before(IsMark, InsertRowAboveHeader);

        var result = await _h.DeleteAsync("Project", "000031");

        AssertConflict(result, "were moved while writing");
        Assert.That(_h.Mock.Requests.Any(IsDeleteRow), Is.False);
        Assert.That(_h.MarkerCount, Is.EqualTo(0));
    }

    [Test]
    public async Task 削除の目印を付ける前に2つの行のキーが入れ替わったら消さない()
    {
        Before(IsMark, () => _h.EditSheet(ProjectsSheet, s =>
        {
            s.SetCell(3, 0, Cell("000033"));
            s.SetCell(4, 0, Cell("000032"));
        }));

        var result = await _h.DeleteAsync("Project", "000032");

        AssertConflict(result, "were moved while writing");
        Assert.That(_h.Mock.Requests.Any(IsDeleteRow), Is.False);
        Assert.That(Keys, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task 削除の確かめの前にキーの左へ列が挿し込まれたら消さない()
    {
        // 削除の確かめは、見出しを読まない。キーの列の位置がずれると、別の列をキーとして見比べるので、「行が動いた」で止まる (消さない)
        Before(IsCheck, () => _h.EditSheet(ProjectsSheet, s =>
        {
            foreach (var row in s.Rows) row.Insert(0, null);
        }));

        var result = await _h.DeleteAsync("Project", "000032");

        AssertConflict(result, "were moved while writing");
        Assert.That(_h.Mock.Requests.Any(IsDeleteRow), Is.False);
        Assert.That(_h.Rows(ProjectsSheet), Has.Count.EqualTo(4));
    }

    [Test]
    public async Task 削除が429で待っている間に行が消されて同じキーの行が足し直されたら何も消さずに成功で返る()
    {
        // 頼んだ行 (目印の行) は、ほかの人が消した。足し直された同じキーの行は、別の行なので消さない。結果は「消えた」(成功) で返る
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429, Skip = 1 });
        DuringWait(() => _h.EditSheet(ProjectsSheet, s =>
        {
            s.Rows.RemoveAt(2);
            s.Rows.Add(new() { Cell("000032"), Cell("足し直し") });
        }));

        var result = await _h.DeleteAsync("Project", "000032");

        Assert.That(result.ExceptionMessage, Is.Empty);
        Assert.That(Keys, Is.EqualTo(new object?[] { "000031", "000033", "000032" }));
        Assert.That(_h.Mock.Requests.Count(IsDeleteRow), Is.EqualTo(1));
    }

    // ---------------------------------------------------------------- 行の番号を変えない編集 (目印が動かない編集)

    // 行はそのままで、セルだけを上へ詰める (セルを選んで「セルを削除 > 上方向にシフト」)。目印は行に付いているので、動かない、とした形。
    // 実測が要る: 実物で、この編集のときに目印が動かないことは、見ていない (別の行を上書きで貼り付けたときに動かないことは、実測してある。VerifiedBehavior.md)
    void ShiftCellsUp(int rowNumber) => _h.EditSheet(ProjectsSheet, s =>
    {
        for (var i = rowNumber - 1; i < s.Rows.Count; i++)
        {
            var next = i + 1 < s.Rows.Count ? s.Rows[i + 1].ToList() : new List<MockCell?>();
            s.Rows[i].Clear();
            s.Rows[i].AddRange(next);
        }
    });

    [Test]
    public async Task 確かめの前に行のセルが上へ詰められたら書かない()
    {
        Before(IsCheck, () => ShiftCellsUp(2));

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        AssertConflict(result, "were moved while writing");
        Assert.That(_h.WriteRequests, Is.Empty);
    }

    [Test]
    public async Task 確かめた後に行のセルが上へ詰められると更新は別のレコードに書く()
    {
        // 防げない残り (文書に無い)。確かめの後・書く要求の前に、上の行 (000031) のセルが消されて詰められ、目印の行 (3 行目) には 000033 のセルが来る
        Before(IsUpdate, () => ShiftCellsUp(2));

        var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Name"] = new TextFieldData { Value = "書き換えた名前" });

        // エラーにならず、000033 の名前が書き換わる
        Assert.That(result.ExceptionMessage, Is.Empty);
        var rows = _h.Rows(ProjectsSheet);
        Assert.That(rows[1].Take(2), Is.EqualTo(new object?[] { "000032", "倉庫照明交換" }));
        Assert.That(rows[2].Take(2), Is.EqualTo(new object?[] { "000033", "書き換えた名前" }));
    }

    [Test]
    public async Task 確かめた後に行のセルが上へ詰められると削除は別のレコードをエラーなしで消す()
    {
        // 防げない残り (文書に無い)。目印は 3 行目に付いたままなので、消す要求は通り、応答からも気づけない (「同じ行を消された」形と違い、結果不明にもならない)
        Before(IsDeleteRow, () => ShiftCellsUp(2));

        var result = await _h.DeleteAsync("Project", "000032");

        Assert.That(result.ExceptionMessage, Is.Empty);
        // 頼んだ 000032 が残り、000033 が消えている (000031 は、ほかの人が消した)
        Assert.That(Keys.Where(e => e != null), Is.EqualTo(new object?[] { "000032" }));
    }

    [Test]
    public async Task 確かめた後に別のレコードを上書きで貼り付けられると更新はそのレコードに書く()
    {
        // 防げない残り (文書に無い)。上書きの貼り付けで目印が動かないことは、実測してある (確かめの前なら、キーの見比べで止まる)
        Before(IsUpdate, () => _h.EditSheet(ProjectsSheet, s =>
        {
            s.SetCell(3, 0, Cell("000050"));
            s.SetCell(3, 1, Cell("貼り付けた行"));
            s.SetCell(3, 3, Cell("新規"));
        }));

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        Assert.That(result.ExceptionMessage, Is.Empty);
        Assert.That(_h.Rows(ProjectsSheet)[2].Take(4), Is.EqualTo(new object?[] { "000050", "貼り付けた行", "U01", "完了" }));
    }

    // ---------------------------------------------------------------- 待つ時間 (書き込みの錠を持ったまま)

    [Test]
    public async Task 読み出しと書き込みの割り当ての両方に当たると1回の更新が56秒待つ()
    {
        // 依頼の疑問 6。読み出しの割り当てと、書き込みの割り当ては別なので、1 回の保存の中で、両方を待つことがある。待つのは、書き込みの錠を持ったまま
        _h.Mock.AddFault(new MockFault { Method = "GET", Status = 429, Count = 3 });
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429, Count = 3 });

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        Assert.That(result.ExceptionMessage, Is.Empty);
        // ゆらぎ (1 回に 1 秒まで) を除いて、4 + 8 + 16 が 2 回
        Assert.That(_h.Delays.Select(e => (int)e.TotalSeconds), Is.EqualTo(new[] { 4, 8, 16, 4, 8, 16 }));
    }

    [Test]
    public async Task どの要求も3回ずつ断られると1回の更新が2分を超えて待つ()
    {
        // 上限の形 (起きにくい)。要求ごとに 4 回まで・位置で書く要求のやり直しごとに読み直し、の掛け算になる。全体の時間の上限は無い
        _h.Mock.AddFault(new MockFault { Method = "GET", Status = 429, Count = 3 });
        _h.Mock.AddFault(new MockFault { Method = "GET", Status = 429, Skip = 4, Count = 3 });
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429, Count = 3 });
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchGetByDataFilter", Status = 429, Count = 3 });
        _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdateByDataFilter", Status = 429, Count = 3 });

        var result = await _h.UpdateAsync("Project", "000032", Complete);

        Assert.That(result.ExceptionMessage, Is.Empty);
        Assert.That(_h.Delays.Sum(e => Math.Floor(e.TotalSeconds)), Is.GreaterThan(120));
        TestContext.WriteLine($"waits: {string.Join(", ", _h.Delays.Select(e => (int)e.TotalSeconds))} (total {_h.Delays.Sum(e => Math.Floor(e.TotalSeconds))} s, {_h.Mock.Requests.Count} requests)");
    }
}
