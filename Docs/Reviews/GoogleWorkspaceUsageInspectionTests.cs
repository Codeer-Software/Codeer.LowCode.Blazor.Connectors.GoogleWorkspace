using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Design;
using Codeer.LowCode.Blazor.Repository.Match;
using GoogleWorkspace.Mock;
using System.Globalization;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.MockHarness;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test;

// 表の自由な使われ方の点検 (Docs/Reviews/GoogleWorkspace-Usage-Inspection-Result.md) で使ったテスト。対象は 5ed836e (8bf5b15 でも同じ結果)。
// .Test のプロジェクトに置けば、そのまま流せる (Google には接続しない。モックと、本物のコネクターと、本体の ModuleDataIO)。
// - GoogleWorkspaceUsageInspectionViolationTests: 基準を破る形のうち、コードで直せるもの。守られてほしい結果を確かめるので、今のコードでは失敗する (4 件)
// - GoogleWorkspaceUsageInspectionBehaviorTests: 表の根拠にした、今の動き。今のコードで通る (基準を破る形の今の結果も、ここに記録してある。コメントに「基準を破る」と書いてあるもの)
// モックで通ることは、実物の Google で確かめたことにはならない (モックは、数式を計算しない・結合・書式の引き継ぎ・入力規則が無い)。

/// <summary>作り物の台帳 (タブの ID 201・表名 Ledger・キーは No) と、それを見るモジュール Item。</summary>
static class UsageLedger
{
    internal const int Sheet = 201;
    internal const string Sheets = "Ledger:201:No";

    //案件の台帳。期日は日付の書式・済はチェックボックス
    internal const string BaseRows = """
        [
          [ "No", "件名", "金額", "期日", "済" ],
          [ "A001", "空調点検", 15000, { "value": 46376, "format": "DATE" }, false ],
          [ "A002", "照明交換", 8000, { "value": 46397, "format": "DATE" }, true ],
          [ "A003", "防火点検", 3000, { "value": 46356, "format": "DATE" }, false ]
        ]
        """;

    //セルは JSON で書く (MockHarness.Cell に int を渡すと空のセルになるので、使わない)
    internal static MockCell? C(string json) => MockCell.FromJson(JsonNode.Parse(json));

    internal static List<MockCell?> Row(string json) => JsonNode.Parse(json)!.AsArray().Select(MockCell.FromJson).ToList();

    static MockSheet Tab(string rowsJson)
    {
        var sheet = new MockSheet { SheetId = Sheet, Title = "台帳" };
        foreach (var row in JsonNode.Parse(rowsJson)!.AsArray()) sheet.Rows.Add(row!.AsArray().Select(MockCell.FromJson).ToList());
        return sheet;
    }

    static void AddItemModule(DesignData d)
    {
        var item = new ModuleDesign { Name = "Item", DataSourceName = DataSourceName, DbTable = "Ledger", CanCreate = true, CanUpdate = true, CanDelete = true };
        item.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "No", IsManualInput = true });
        item.Fields.Add(new TextFieldDesign { Name = "Title", DbColumn = "件名" });
        item.Fields.Add(new NumberFieldDesign { Name = "Amount", DbColumn = "金額" });
        item.Fields.Add(new DateFieldDesign { Name = "Due", DbColumn = "期日" });
        item.Fields.Add(new BooleanFieldDesign { Name = "Done", DbColumn = "済" });
        ((IEditableModuleDesign)d.Modules).Add(item);
    }

    internal static Task<MockHarness> StartAsync(string rowsJson = BaseRows, Action<MockSheet>? edit = null, (string, string?)[]? extra = null, string sheets = Sheets)
        => MockHarness.StartAsync(sheets: sheets, extra: extra, editMock: m =>
        {
            var tab = Tab(rowsJson);
            edit?.Invoke(tab);
            m.AddSheet(SpreadsheetId, tab);
        }, editDesign: AddItemModule);

    internal static string Show(object? value) => value switch
    {
        null => "null",
        string s => "\"" + s + "\"",
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime d => d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };

    /// <summary>列の名前と型 (読み取り専用は RO)。メタ情報を更新したときの定義。</summary>
    internal static async Task<string> Types(GoogleSheetsConnection connection)
        => string.Join(", ", (await connection.GetTableDefinitionAsync("Ledger")).SheetColumns.Select(e => $"{e.Name}:{e.Type}{(e.IsReadOnly ? "(RO)" : "")}"));

    /// <summary>コネクターが読んだ行 (行番号:値…)。</summary>
    internal static async Task<string> Raw(GoogleSheetsConnection connection)
    {
        var data = await connection.ReadTableAsync(await connection.GetTableDefinitionAsync("Ledger"));
        return string.Join(" | ", data.Rows.Select((row, i) => data.RowNumbers[i] + ":" + string.Join(",", row.Select(e => Show(e.Value)))));
    }

    /// <summary>モジュールの項目の値 (本体が、列の値を項目の型に直した後)。値の無い項目は null。</summary>
    internal static object? Value(ModuleData data, string field)
        => data.Fields.TryGetValue(field, out var f) ? f.GetType().GetProperty("Value")?.GetValue(f) : null;

    internal static async Task<string> Ids(MockHarness h, MatchConditionBase? condition = null, SortCondition? sort = null)
        => string.Join(",", (await h.ListAsync("Item", condition, sort ?? new SortCondition { Variable = "Id.Value" })).Select(Id));

    internal static MockCell? CellAt(MockHarness h, int row, int column)
    {
        var rows = h.Mock.GetSheet(SpreadsheetId, Sheet).Rows;
        return row - 1 < rows.Count && column < rows[row - 1].Count ? rows[row - 1][column] : null;
    }

    /// <summary>定義を持っていない新しい接続 (メタ情報を取り直したのと同じ)。</summary>
    internal static GoogleSheetsConnection Fresh(MockHarness h, string sheets = Sheets, (string, string?)[]? extra = null) => h.CreateConnection(ConnectionString(sheets, extra: extra));

    internal static async Task<decimal?> SumAmount(MockHarness h)
    {
        var result = await h.Connector.AggregateAsync(new ConnectorAggregateQuery
        {
            Source = new ConnectorRowSource { TableName = "Ledger" },
            Measures = { new ConnectorAggregateMeasure { Function = AggregateFunction.Sum, Column = new ConnectorColumnRef { Name = "金額" } } },
        });
        return (decimal?)result.Rows[0].MeasureValues[0];
    }

    internal static bool Succeeded(ModuleSubmitResult result) => result.ExceptionMessage.Length == 0;
}

/// <summary>
/// 基準を破る形のうち、コードで直せるもの。守られてほしい結果を確かめるので、今のコードでは 4 件とも失敗する。
/// 直し方は決めていないので、どの直し方でも通る形で書いてある (エラーで伝えるか、正しく動くか)。
/// </summary>
[TestFixture]
public class GoogleWorkspaceUsageInspectionViolationTests
{
    //結果の 3 章の V1。実物でも、書式の無いセルに RAW で書いた日付の数には、書式が付かない (実測)
    [Test]
    public async Task 日付を打ったことの無いセルにアプリから日付を入れてもメタ情報の更新で列が文字に落ちない()
    {
        //期日は任意の項目で、A002 にはまだ入れていない (日付を打ったセルだけに書式が付く台帳なので、そのセルには書式が無い)
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(3, 3, null));
        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("期日:Date"));

        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A002", d => d.Fields["Due"] = new DateFieldData { Value = new DateOnly(2027, 2, 1) })), Is.True);

        //書いた後にメタ情報を取り直しても、列は日付のまま (今は String になり、全部の行の日付が 5 桁の文字で返る)
        Assert.That(await UsageLedger.Types(UsageLedger.Fresh(h)), Does.Contain("期日:Date"));
    }

    //結果の 3 章の V2 (依頼の 1)
    [Test]
    public async Task 日付の列に文字が1つ混ざっても日付をシリアル値の文字で返さない()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(4, 3, UsageLedger.C("\"未定\"")));

        string rows;
        try
        {
            rows = await UsageLedger.Raw(h.Connection);
        }
        catch (GoogleWorkspaceException)
        {
            //エラーで伝えるなら、それでよい
            return;
        }
        Assert.That(rows, Does.Not.Contain("\"46376\""));
    }

    //結果の 3 章の V3 (依頼の 4)
    [Test]
    public async Task 列に数式が1つあるときに追加で入れた値を黙って捨てない()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(2, 2, UsageLedger.C("{\"formula\":\"=8000+500\",\"value\":8500}")));

        var result = await h.AddAsync("Item", "A004", d => d.Fields["Amount"] = new NumberFieldData { Value = 777m });

        //エラーで伝えるか、値が入るか
        if (!UsageLedger.Succeeded(result)) return;
        Assert.That(UsageLedger.CellAt(h, 5, 2)?.Value, Is.EqualTo(777m));
    }

    //結果の 3 章の V3 (依頼の 5 の 3 つ目の形)
    [Test]
    public async Task 数式だけの合計行があっても追加で入れた金額を黙って捨てない()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.Rows.Add(UsageLedger.Row("""[ null, null, { "formula": "=SUM(C2:C4)", "value": 26000 } ]""")));

        var result = await h.AddAsync("Item", "A004", d => d.Fields["Amount"] = new NumberFieldData { Value = 777m });

        if (!UsageLedger.Succeeded(result)) return;
        var added = h.Mock.GetSheet(SpreadsheetId, UsageLedger.Sheet).Rows.Single(r => r.Count != 0 && Equals(r[0]?.Value, "A004"));
        Assert.That(added[2]?.Value, Is.EqualTo(777m));
    }
}

/// <summary>表の根拠にした、今の動き。今のコードで通る。</summary>
[TestFixture]
public class GoogleWorkspaceUsageInspectionBehaviorTests
{
    // ---------------------------------------------------------------- 値と型

    //依頼の 1。基準を破る (黙って違う値)
    [Test]
    public async Task 依頼1_日付の列に文字が1つ混ざると列は文字になり日付はシリアル値の文字で返り日付の項目は値なしになる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(4, 3, UsageLedger.C("\"未定\"")));

        Assert.That(await UsageLedger.Types(h.Connection), Is.EqualTo("No:String, 件名:String, 金額:Number, 期日:String, 済:Bool"));
        Assert.That(await UsageLedger.Raw(h.Connection), Is.EqualTo("2:\"A001\",\"空調点検\",15000,\"46376\",false | 3:\"A002\",\"照明交換\",8000,\"46397\",true | 4:\"A003\",\"防火点検\",3000,\"未定\",false"));
        //本体は、文字の列の値を日付の項目に直せないと、値なしにする (エラーにならない)
        var list = await h.ListAsync("Item", null, new SortCondition { Variable = "Id.Value" });
        Assert.That(list.Select(e => UsageLedger.Value(e, "Due")), Is.All.Null);
    }

    //依頼の 1 の 1 つ目の箇条。基準を破る
    [Test]
    public async Task 依頼1_書式の無い日付の値が1つ混ざっても列は文字になる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(4, 3, UsageLedger.C("46356")));

        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("期日:String"));
        Assert.That(await UsageLedger.Raw(h.Connection), Does.Contain("\"46376\"").And.Contain("\"46356\""));
    }

    //メタ情報を更新した後で混ざったときは、エラーで伝わる (行と列と値)
    [TestCase(3, "\"未定\"", "column '期日'", "not a date", "'未定'")]
    [TestCase(3, "46356.5", "column '期日'", "not a date", "'46356.5'")]
    [TestCase(2, "\"1,000円\"", "column '金額'", "not a number", "'1,000円'")]
    [TestCase(2, "\"１０００\"", "column '金額'", "not a number", "'１０００'")]
    [TestCase(2, "\" \"", "column '金額'", "not a number", "' '")]
    [TestCase(4, "\"済\"", "column '済'", "not TRUE or FALSE", "'済'")]
    public async Task 定義の後で型に合わない値が入ったセルは行と列と値を示すエラーになる(int column, string cell, string columnText, string reason, string valueText)
    {
        await using var h = await UsageLedger.StartAsync();
        await h.Connection.GetTableDefinitionAsync("Ledger");
        h.EditSheet(UsageLedger.Sheet, s => s.SetCell(4, column, UsageLedger.C(cell)));

        var e = FindException(Assert.CatchAsync(() => h.ListAsync("Item", null))!)!;

        Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
        Assert.That(e.Message, Does.Contain("row 4").And.Contain(columnText).And.Contain(reason).And.Contain(valueText));
    }

    //依頼の 2。基準を破る
    [Test]
    public async Task 依頼2_空だった列に後から日付を入れると文字で返り日付の項目は値なしになる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => { for (var r = 2; r <= 4; r++) s.SetCell(r, 3, null); });
        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("期日:String"));

        h.EditSheet(UsageLedger.Sheet, s => s.SetCell(2, 3, UsageLedger.C("{\"value\":46376,\"format\":\"DATE\"}")));

        Assert.That(await UsageLedger.Raw(h.Connection), Does.StartWith("2:\"A001\",\"空調点検\",15000,\"46376\",false"));
        var first = (await h.ListAsync("Item", Value("Id.Value", MatchComparison.Equal, "A001"))).Single();
        Assert.That(UsageLedger.Value(first, "Due"), Is.Null);
        //メタ情報を取り直せば、日付になる
        Assert.That(await UsageLedger.Types(UsageLedger.Fresh(h)), Does.Contain("期日:Date"));
    }

    //依頼の 2 の「読んだだけ」
    [Test]
    public async Task 依頼2_日付の書式だけを付けた空の列は文字になる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => { for (var r = 2; r <= 4; r++) s.SetCell(r, 3, UsageLedger.C("{\"format\":\"DATE\"}")); });

        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("期日:String"));
    }

    //依頼の 3。文書どおりの動き (値の無い列は String)
    [Test]
    public async Task 依頼3_見出しだけのタブは全部の列が文字になりアプリから足した数と日付と真偽は文字で入る()
    {
        await using var h = await UsageLedger.StartAsync("""[ [ "No", "件名", "金額", "期日", "済" ] ]""");
        Assert.That(await UsageLedger.Types(h.Connection), Is.EqualTo("No:String, 件名:String, 金額:String, 期日:String, 済:String"));

        var result = await h.AddAsync("Item", "A001", d =>
        {
            d.Fields["Amount"] = new NumberFieldData { Value = 5m };
            d.Fields["Due"] = new DateFieldData { Value = new DateOnly(2026, 12, 20) };
            d.Fields["Done"] = new BooleanFieldData { Value = true };
        });

        Assert.That(UsageLedger.Succeeded(result), Is.True);
        Assert.That(UsageLedger.CellAt(h, 2, 2)?.Value, Is.EqualTo("5"));
        //日付の文字の形は、本体がサーバーのカルチャで作る (日本語のカルチャなら 2026/12/20)
        Assert.That(UsageLedger.CellAt(h, 2, 3)?.Value, Is.InstanceOf<string>());
        Assert.That(UsageLedger.CellAt(h, 2, 4)?.Value, Is.EqualTo("True"));
        //値が文字なので、メタ情報を取り直しても文字のまま
        Assert.That(await UsageLedger.Types(UsageLedger.Fresh(h)), Is.EqualTo("No:String, 件名:String, 金額:String, 期日:String, 済:String"));
    }

    //依頼の 3 の続き。基準を破る (黙って違う行・違う順)
    [Test]
    public async Task 文字の列に結んだ数の項目の並びと条件は文字の比較になる()
    {
        await using var h = await UsageLedger.StartAsync("""[ [ "No", "件名", "金額", "期日", "済" ] ]""");
        foreach (var (id, amount) in new[] { ("A001", 5m), ("A002", 10m), ("A003", 100m), ("A004", 9m) })
            await h.AddAsync("Item", id, d => d.Fields["Amount"] = new NumberFieldData { Value = amount });

        //数の順 (5, 9, 10, 100) でなく、文字の順 (10, 100, 5, 9)
        Assert.That(await UsageLedger.Ids(h, sort: new SortCondition { Variable = "Amount.Value" }), Is.EqualTo("A002,A003,A001,A004"));
        //10 以上は A002 と A003 だけのはずが、5 と 9 も出る
        Assert.That(await UsageLedger.Ids(h, Value("Amount.Value", MatchComparison.GreaterThanOrEqual, 10m)), Is.EqualTo("A001,A002,A003,A004"));
        //合計は、文字を数に直して足す
        Assert.That(await UsageLedger.SumAmount(h), Is.EqualTo(124m));
    }

    //基準を破る (黙って文字で入る・条件に合わない)
    [Test]
    public async Task 真偽と文字の混ざった列は文字になり真の条件に合う行が無くアプリからは文字のTrueが入る()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(4, 4, UsageLedger.C("\"保留\"")));
        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("済:String"));
        //コネクターは、文字の列の真偽を小文字の true / false で返す。本体は、条件の値を True / False の文字で渡す
        Assert.That(await UsageLedger.Raw(h.Connection), Does.Contain("2027-01-10,\"true\"").And.Contain("2026-12-20,\"false\""));
        Assert.That(await UsageLedger.Ids(h, Value("Done.Value", MatchComparison.Equal, true)), Is.Empty);
        Assert.That(await UsageLedger.Ids(h, Value("Done.Value", MatchComparison.Equal, false)), Is.Empty);

        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A001", d => d.Fields["Done"] = new BooleanFieldData { Value = true })), Is.True);

        //チェックボックスのセルに、真偽でなく文字が入る
        Assert.That(UsageLedger.CellAt(h, 2, 4)?.Value, Is.EqualTo("True"));
        Assert.That(await UsageLedger.Ids(h, Value("Done.Value", MatchComparison.Equal, true)), Is.EqualTo("A001"));
    }

    //基準を破る (黙って文字で入る)
    [Test]
    public async Task 数と文字の混ざった列の数のセルを更新すると文字で入る()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(4, 2, UsageLedger.C("\"未定\"")));
        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("金額:String"));

        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A001", d => d.Fields["Amount"] = new NumberFieldData { Value = 20000m })), Is.True);

        Assert.That(UsageLedger.CellAt(h, 2, 2)?.Value, Is.EqualTo("20000"));
        //集計は、数でない文字でエラー (どの行かは言わない)
        var e = Assert.CatchAsync(() => UsageLedger.SumAmount(h))!;
        Assert.That(e.Message, Does.Contain("'未定'").And.Contain("not a number"));
    }

    //メタ情報を更新するまでは正しく読める。更新すると列が文字になる (Violation の 1 件目)
    [Test]
    public async Task 日付を打ったことの無いセルへの更新は書式の無い数を書く()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(3, 3, null));
        await h.Connection.GetTableDefinitionAsync("Ledger");

        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A002", d => d.Fields["Due"] = new DateFieldData { Value = new DateOnly(2027, 2, 1) })), Is.True);

        var cell = UsageLedger.CellAt(h, 3, 3)!;
        Assert.That(cell.Value, Is.EqualTo(46419m));
        Assert.That(cell.Format, Is.Null);
        var updated = (await h.ListAsync("Item", Value("Id.Value", MatchComparison.Equal, "A002"))).Single();
        Assert.That(UsageLedger.Value(updated, "Due"), Is.EqualTo(new DateOnly(2027, 2, 1)));
        Assert.That(await UsageLedger.Types(UsageLedger.Fresh(h)), Does.Contain("期日:String"));
    }

    [Test]
    public async Task 桁をそろえる書式の番号は値の数の文字がIdになり数のキーの行も更新と削除ができる()
    {
        //00031 と見えるセルの値は 31
        await using var h = await UsageLedger.StartAsync(edit: s => { s.SetCell(3, 0, UsageLedger.C("1002")); s.Rows.Add(UsageLedger.Row("""[ { "value": 31, "format": "NUMBER" }, "桁をそろえた番号" ]""")); });

        Assert.That(await UsageLedger.Types(h.Connection), Does.StartWith("No:String"));
        Assert.That(await UsageLedger.Ids(h), Is.EqualTo("1002,31,A001,A003"));
        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "1002", d => d.Fields["Title"] = new TextFieldData { Value = "変更" })), Is.True);
        //キーのセルは書き換えない (数のまま)
        Assert.That(UsageLedger.CellAt(h, 3, 0)?.Value, Is.EqualTo(1002m));
        Assert.That(UsageLedger.Succeeded(await h.DeleteAsync("Item", "31")), Is.True);
        Assert.That((await h.AddAsync("Item", "1002", d => { })).ExceptionMessage, Does.Contain("already has a row with the same key"));
    }

    [Test]
    public async Task 数のキーの表は数の文字がIdで文字のキーと採番は断られる()
    {
        await using var h = await UsageLedger.StartAsync("""[ [ "No", "件名", "金額", "期日", "済" ], [ 1, "空調点検", 15000 ], [ 2, "照明交換", 8000 ] ]""");

        Assert.That(await UsageLedger.Types(h.Connection), Does.StartWith("No:Number"));
        Assert.That(await UsageLedger.Ids(h, Value("Id.Value", MatchComparison.Equal, "2")), Is.EqualTo("2"));
        Assert.That(UsageLedger.Succeeded(await h.AddAsync("Item", "4", d => { })), Is.True);
        Assert.That(UsageLedger.CellAt(h, 4, 0)?.Value, Is.EqualTo(4m));
        //01 は 1 と同じキー
        Assert.That((await h.AddAsync("Item", "01", d => { })).ExceptionMessage, Does.Contain("already has a row with the same key"));
        Assert.That((await h.AddAsync("Item", null, d => { })).ExceptionMessage, Does.Contain("is not text, so the connector cannot make a key"));
        //文字のキーは、本体の変換の例外 (コネクターの文言ではない)
        Assert.That(UsageLedger.Succeeded(await h.AddAsync("Item", "A005", d => { })), Is.False);
    }

    // ---------------------------------------------------------------- 空と FALSE

    //依頼の 7。本体の約束 (列の値が空の行は、比較に合わない) のとおり
    [Test]
    public async Task 依頼7_空の真偽のセルは偽の条件にも真でないの条件にも合わない()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(4, 4, null));

        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("済:Bool"));
        Assert.That(await UsageLedger.Ids(h, Value("Done.Value", MatchComparison.Equal, false)), Is.EqualTo("A001"));
        Assert.That(await UsageLedger.Ids(h, Value("Done.Value", MatchComparison.NotEqual, true)), Is.EqualTo("A001"));
    }

    //依頼の 7 の続き。値を入れずに足した行のセルは、モックでは空 (実物は、上の行のチェックボックスを引き継いで FALSE になる。実測)
    [Test]
    public async Task 依頼7_値を入れずに足した行の真偽のセルには何も書かず値を消す更新は空の文字を書く()
    {
        await using var h = await UsageLedger.StartAsync();

        Assert.That(UsageLedger.Succeeded(await h.AddAsync("Item", "A004", d => { })), Is.True);
        Assert.That(h.WriteRequests.Last().Body, Does.Contain("[\"A004\",null,null,null,null]"));

        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A001", d => d.Fields["Amount"] = new NumberFieldData { Value = null })), Is.True);
        Assert.That(h.WriteRequests.Last().Body, Does.Contain("[null,null,\"\",null,null]"));
    }

    //依頼の 15
    [Test]
    public async Task 依頼15_独自の値のチェックボックスを先に入れてある行はキーが空のエラーになる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s =>
        {
            for (var r = 2; r <= 4; r++) s.SetCell(r, 4, UsageLedger.C(r == 3 ? "\"はい\"" : "\"いいえ\""));
            for (var r = 5; r <= 8; r++) s.SetCell(r, 4, UsageLedger.C("\"いいえ\""));
        });

        var e = FindException(Assert.CatchAsync(() => h.ListAsync("Item", null))!)!;

        Assert.That(e.Message, Does.Contain("the key column 'No' of row 5").And.Contain("is empty"));
    }

    //基準を破る (真偽の項目を結ぶと、黙って値なし・文字の True)
    [Test]
    public async Task 独自の値のチェックボックスの列は文字になり真偽の項目は値なしで更新は文字のTrueを書く()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => { for (var r = 2; r <= 4; r++) s.SetCell(r, 4, UsageLedger.C(r == 3 ? "\"はい\"" : "\"いいえ\"")); });

        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("済:String"));
        Assert.That((await h.ListAsync("Item", null)).Select(e => UsageLedger.Value(e, "Done")), Is.All.Null);
        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A001", d => d.Fields["Done"] = new BooleanFieldData { Value = true })), Is.True);
        Assert.That(UsageLedger.CellAt(h, 2, 4)?.Value, Is.EqualTo("True"));
    }

    // ---------------------------------------------------------------- 数式

    //依頼の 4。基準を破る (Violation の 3 件目)
    [Test]
    public async Task 依頼4_列に数式が1つあると列は読み取り専用になり追加の値は捨てられて成功になり更新はエラーになる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.SetCell(2, 2, UsageLedger.C("{\"formula\":\"=8000+500\",\"value\":8500}")));
        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("金額:Number(RO)"));

        var added = await h.AddAsync("Item", "A004", d => { d.Fields["Title"] = new TextFieldData { Value = "追加" }; d.Fields["Amount"] = new NumberFieldData { Value = 777m }; });

        Assert.That(UsageLedger.Succeeded(added), Is.True);
        Assert.That(UsageLedger.CellAt(h, 5, 1)?.Value, Is.EqualTo("追加"));
        Assert.That(UsageLedger.CellAt(h, 5, 2), Is.Null);
        var updated = await h.UpdateAsync("Item", "A003", d => d.Fields["Amount"] = new NumberFieldData { Value = 1m });
        Assert.That(updated.ExceptionMessage, Does.Contain("Column '金額' of table 'Ledger' has formulas and cannot be written"));
        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A003", d => d.Fields["Title"] = new TextFieldData { Value = "変更" })), Is.True);
    }

    //「メタ情報を更新した後で、その使われ方になった」形
    [Test]
    public async Task 定義の後で数式が入ったセルへの更新はエラーで同じ列のほかのセルの更新と追加は通る()
    {
        await using var h = await UsageLedger.StartAsync();
        await h.Connection.GetTableDefinitionAsync("Ledger");
        h.EditSheet(UsageLedger.Sheet, s => s.SetCell(2, 2, UsageLedger.C("{\"formula\":\"=8000+500\",\"value\":8500}")));

        var formula = await h.UpdateAsync("Item", "A001", d => d.Fields["Amount"] = new NumberFieldData { Value = 1m });
        Assert.That(formula.ExceptionMessage, Does.Contain("row 2").And.Contain("has a formula").And.Contain("Update the Google Sheets metadata"));
        Assert.That(UsageLedger.CellAt(h, 2, 2)?.Formula, Is.EqualTo("=8000+500"));
        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A002", d => d.Fields["Amount"] = new NumberFieldData { Value = 2m })), Is.True);
        Assert.That(UsageLedger.Succeeded(await h.AddAsync("Item", "A004", d => d.Fields["Amount"] = new NumberFieldData { Value = 777m })), Is.True);
        Assert.That(UsageLedger.CellAt(h, 5, 2)?.Value, Is.EqualTo(777m));
    }

    //依頼の 13。基準 3 (直し方が文言から分からない)
    [Test]
    public async Task 依頼13_定義の後でキーのセルが数式になった行の更新と削除は行が動いたのエラーになる()
    {
        await using var h = await UsageLedger.StartAsync();
        await h.Connection.GetTableDefinitionAsync("Ledger");
        h.EditSheet(UsageLedger.Sheet, s => s.SetCell(3, 0, UsageLedger.C("{\"formula\":\"=\\\"A\\\"&\\\"002\\\"\",\"value\":\"A002\"}")));

        Assert.That(await UsageLedger.Ids(h), Is.EqualTo("A001,A002,A003"));
        var updated = await h.UpdateAsync("Item", "A002", d => d.Fields["Title"] = new TextFieldData { Value = "変更" });
        var deleted = await h.DeleteAsync("Item", "A002");

        //何度やり直しても通らない。本当の理由 (キーが数式) は文言に出ない
        Assert.That(updated.ExceptionMessage, Does.Contain("were moved while writing").And.Contain("Try again"));
        Assert.That(deleted.ExceptionMessage, Does.Contain("were moved while writing").And.Contain("Try again"));
        Assert.That(h.Rows(UsageLedger.Sheet), Has.Count.EqualTo(4));
        //メタ情報を取り直すと、理由が出る
        var e = Assert.CatchAsync<GoogleWorkspaceException>(() => UsageLedger.Fresh(h).GetTableDefinitionAsync("Ledger"))!;
        Assert.That(e.Message, Does.Contain("the key column 'No' of table 'Ledger' has formulas"));
    }

    [Test]
    public async Task 数式で振った番号の列はキーにできず全体が流し込みのタブはキーなしなら読める()
    {
        await using var numbered = await UsageLedger.StartAsync("""
            [ [ "No", "件名", "金額" ], [ { "formula": "=ROW()-1", "value": 1 }, "空調点検", 15000 ], [ { "formula": "=ROW()-1", "value": 2 }, "照明交換", 8000 ] ]
            """);
        var e = Assert.CatchAsync<GoogleWorkspaceException>(() => numbered.Connection.GetTableDefinitionAsync("Ledger"))!;
        Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.NotSupported));
        Assert.That(e.Message, Does.Contain("has formulas. A key column must hold plain values"));

        await using var spilled = await UsageLedger.StartAsync("""
            [
              [ { "formula": "=QUERY(元!A:C)", "value": "No" }, { "spill": "件名" }, { "spill": "金額" } ],
              [ { "spill": "A001" }, { "spill": "空調点検" }, { "spill": 15000 } ]
            ]
            """);
        Assert.CatchAsync<GoogleWorkspaceException>(() => spilled.Connection.GetTableDefinitionAsync("Ledger"));
        var noKey = UsageLedger.Fresh(spilled, "Ledger:201");
        Assert.That(await UsageLedger.Types(noKey), Is.EqualTo("No:String(RO), 件名:String(RO), 金額:Number(RO)"));
        Assert.That(await UsageLedger.Raw(noKey), Is.EqualTo("2:\"A001\",\"空調点検\",15000,2"));
    }

    //基準 3 の材料: 1 つのセルで表の全体が止まる (わざと)。文言は行と列を言う
    [Test]
    public async Task 使っている行の計算の列のエラー1つでメタ情報の更新も読み出しも止まる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s =>
        {
            s.SetCell(1, 5, UsageLedger.C("\"単価\""));
            for (var r = 2; r <= 4; r++) s.SetCell(r, 5, r == 3 ? UsageLedger.C("{\"formula\":\"=C3/0\",\"error\":\"#DIV/0!\"}") : UsageLedger.C("{\"formula\":\"=C2/2\",\"value\":100}"));
        });

        var e = Assert.CatchAsync<GoogleWorkspaceException>(() => h.Connection.GetTableDefinitionAsync("Ledger"))!;

        Assert.That(e.Message, Does.Contain("row 3").And.Contain("column '単価'").And.Contain("is an error"));
    }

    // ---------------------------------------------------------------- データでない行

    //依頼の 5 の 1 つ目の形。基準を破る (黙って違う値)
    [Test]
    public async Task 依頼5_キーの列に合計と書いた合計行はレコードになり金額の合計が2倍になる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.Rows.Add(UsageLedger.Row("""[ "合計", null, { "formula": "=SUM(C2:C4)", "value": 26000 } ]""")));

        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("金額:Number(RO)"));
        Assert.That(await UsageLedger.Ids(h), Is.EqualTo("A001,A002,A003,合計"));
        Assert.That(await UsageLedger.SumAmount(h), Is.EqualTo(52000m));
        //追加した行は、合計行の下に入る
        Assert.That(UsageLedger.Succeeded(await h.AddAsync("Item", "A004", d => d.Fields["Title"] = new TextFieldData { Value = "追加" })), Is.True);
        Assert.That(UsageLedger.CellAt(h, 5, 0)?.Value, Is.EqualTo("合計"));
        Assert.That(UsageLedger.CellAt(h, 6, 0)?.Value, Is.EqualTo("A004"));
    }

    //依頼の 5 の 2 つ目の形。エラーで伝わる
    [TestCase("""[ null, "合計", { "formula": "=SUM(C2:C4)", "value": 26000 } ]""")]
    [TestCase("""[ null, null, 26000 ]""")]
    public async Task 依頼5_キーの列のほかに文字や手で打った数のある合計行はキーが空のエラーで読み出しも追加も止まる(string totalRow)
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.Rows.Add(UsageLedger.Row(totalRow)));

        var e = FindException(Assert.CatchAsync(() => h.ListAsync("Item", null))!)!;
        Assert.That(e.Message, Does.Contain("the key column 'No' of row 5 of table 'Ledger' is empty"));
        Assert.That((await h.AddAsync("Item", "A004", d => { })).ExceptionMessage, Does.Contain("is empty"));
        Assert.That(h.Rows(UsageLedger.Sheet), Has.Count.EqualTo(5));
    }

    //依頼の 5 の 3 つ目の形。読み出しは正しい。追加は合計行の下 (Violation の 4 件目)
    [Test]
    public async Task 依頼5_数式だけの合計行は飛ばして読むが金額の列が読み取り専用になり追加は合計行の下に入る()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.Rows.Add(UsageLedger.Row("""[ null, null, { "formula": "=SUM(C2:C4)", "value": 26000 } ]""")));

        Assert.That(await UsageLedger.Types(h.Connection), Does.Contain("金額:Number(RO)"));
        Assert.That(await UsageLedger.Ids(h), Is.EqualTo("A001,A002,A003"));
        Assert.That(await UsageLedger.SumAmount(h), Is.EqualTo(26000m));
        Assert.That(UsageLedger.Succeeded(await h.AddAsync("Item", "A004", d => d.Fields["Amount"] = new NumberFieldData { Value = 777m })), Is.True);
        Assert.That(UsageLedger.CellAt(h, 5, 2)?.Formula, Is.EqualTo("=SUM(C2:C4)"));
        Assert.That(UsageLedger.CellAt(h, 6, 0)?.Value, Is.EqualTo("A004"));
        Assert.That(UsageLedger.CellAt(h, 6, 2), Is.Null);
    }

    //「メタ情報を更新した後で、その使われ方になった」形。基準 3 (文言が、メタ情報の更新を案内しない)
    [Test]
    public async Task 定義の後で足した数式だけの合計行はキーが空のエラーになりメタ情報を取り直すと読める()
    {
        await using var h = await UsageLedger.StartAsync();
        await h.Connection.GetTableDefinitionAsync("Ledger");
        h.EditSheet(UsageLedger.Sheet, s => s.Rows.Add(UsageLedger.Row("""[ null, null, { "formula": "=SUM(C2:C4)", "value": 26000 } ]""")));

        var e = FindException(Assert.CatchAsync(() => h.ListAsync("Item", null))!)!;
        Assert.That(e.Message, Does.Contain("the key column 'No' of row 5 of table 'Ledger' is empty"));
        Assert.That(e.Message, Does.Not.Contain("metadata"));
        Assert.That(await UsageLedger.Raw(UsageLedger.Fresh(h)), Does.Not.Contain("26000"));
    }

    //依頼の 6
    [Test]
    public async Task 依頼6_区切りの見出しの行と先に振った番号の行はレコードになりMaxRowsにも数える()
    {
        await using var h = await UsageLedger.StartAsync(edit: s =>
        {
            s.Rows.Insert(2, UsageLedger.Row("""[ "■ 第2四半期" ]"""));
            s.Rows.Add(UsageLedger.Row("""[ "A004" ]"""));
            s.Rows.Add(UsageLedger.Row("""[ "A005" ]"""));
        }, extra: [("MaxRows", "6")]);

        Assert.That(await UsageLedger.Ids(h), Is.EqualTo("A001,A002,A003,A004,A005,■ 第2四半期"));
        //先に振った番号は、追加でなく更新で埋める
        Assert.That((await h.AddAsync("Item", "A004", d => { })).ExceptionMessage, Does.Contain("already has a row with the same key"));
        Assert.That((await h.AddAsync("Item", "A006", d => { })).ExceptionMessage, Does.Contain("already has 6 rows (MaxRows"));
        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A004", d => d.Fields["Title"] = new TextFieldData { Value = "埋めた" })), Is.True);
        Assert.That(UsageLedger.CellAt(h, 6, 1)?.Value, Is.EqualTo("埋めた"));
    }

    [Test]
    public async Task 表の下の注記はキーの列ならレコードになりほかの列ならキーが空のエラーで表の右なら読まない()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => { s.Rows.Add(new()); s.Rows.Add(UsageLedger.Row("""[ "※ 金額は税抜" ]""")); });
        Assert.That(await UsageLedger.Ids(h), Is.EqualTo("A001,A002,A003,※ 金額は税抜"));

        h.EditSheet(UsageLedger.Sheet, s => { s.SetCell(6, 0, null); s.SetCell(6, 1, UsageLedger.C("\"※ 金額は税抜\"")); });
        Assert.That(FindException(Assert.CatchAsync(() => h.ListAsync("Item", null))!)!.Message, Does.Contain("the key column 'No' of row 6"));

        h.EditSheet(UsageLedger.Sheet, s => { s.SetCell(6, 1, null); s.SetCell(6, 6, UsageLedger.C("\"※ 金額は税抜\"")); });
        Assert.That(await UsageLedger.Ids(h), Is.EqualTo("A001,A002,A003"));
    }

    //基準を破る (メタ情報の更新が、エラーにならずに全部の列を文字にする)
    [Test]
    public async Task 途中でくり返す見出しと下に重ねた別の表はレコードになり列を文字にする()
    {
        await using var repeated = await UsageLedger.StartAsync(edit: s => s.Rows.Insert(2, UsageLedger.Row("""[ "No", "件名", "金額", "期日", "済" ]""")));
        Assert.That(await UsageLedger.Types(repeated.Connection), Is.EqualTo("No:String, 件名:String, 金額:String, 期日:String, 済:String"));
        Assert.That(await UsageLedger.Ids(repeated), Is.EqualTo("A001,A002,A003,No"));

        await using var stacked = await UsageLedger.StartAsync(edit: s =>
        {
            s.Rows.Add(new());
            s.Rows.Add(UsageLedger.Row("""[ "担当", "部署", "内線" ]"""));
            s.Rows.Add(UsageLedger.Row("""[ "山", "総務", "1234" ]"""));
        });
        Assert.That(await UsageLedger.Types(stacked.Connection), Does.Contain("金額:String"));
        Assert.That(await UsageLedger.Ids(stacked), Is.EqualTo("A001,A002,A003,山,担当"));
    }

    // ---------------------------------------------------------------- 表のまわり・見出し

    //依頼の 9。基準を破る (頼んだ行のほかを消す)。実物の deleteDimension も、行を丸ごと消す
    [Test]
    public async Task 依頼9_行の削除は同じ行の表の右に置いたものも消す()
    {
        await using var h = await UsageLedger.StartAsync(edit: s =>
        {
            s.SetCell(2, 7, UsageLedger.C("\"担当の一覧\""));
            s.SetCell(3, 7, UsageLedger.C("\"山\""));
            s.SetCell(4, 7, UsageLedger.C("\"川\""));
        });
        //見出しの行に何も無い右のメモは、メタ情報の更新を止めない
        Assert.That(await UsageLedger.Types(h.Connection), Is.EqualTo("No:String, 件名:String, 金額:Number, 期日:Date, 済:Bool"));

        Assert.That(UsageLedger.Succeeded(await h.DeleteAsync("Item", "A002")), Is.True);

        //A002 の行にあった「山」が消え、「川」が 1 行上がる
        var memo = h.Rows(UsageLedger.Sheet).Select(r => 7 < r.Count ? r[7] : null).ToList();
        Assert.That(memo, Is.EqualTo(new object?[] { null, "担当の一覧", "川" }));
    }

    //依頼の 8
    [TestCase("""{ "value": 46113, "format": "DATE" }""", "46113")]
    [TestCase("2026", "2026")]
    [TestCase("true", "TRUE")]
    public async Task 依頼8_日付と数と真偽の見出しは値の文字の名前の列になる(string header, string name)
    {
        await using var h = await UsageLedger.StartAsync("[ [ \"No\", " + header + " ], [ \"A001\", \"x\" ] ]");

        Assert.That(await UsageLedger.Types(h.Connection), Is.EqualTo($"No:String, {name}:String"));
    }

    //依頼の 16。エラーで伝わる。文言は、列の位置と理由を言う (表を A 列から始めることは言わない)
    [TestCase("""[ null, "No", "件名" ]""", "the header of column A of table 'Ledger' is empty")]
    [TestCase("""[ "No.", "件名" ]""", "the header of column A of table 'Ledger' has one of the characters / . , :")]
    [TestCase("""[ "No", "担当/部署" ]""", "the header of column B of table 'Ledger' has one of the characters / . , :")]
    [TestCase("""[ "No", "担当\n部署" ]""", "the header of column B of table 'Ledger' has a control character (a line break or a tab)")]
    [TestCase("""[ "No", "件名　" ]""", "the header of column B of table 'Ledger' has spaces at the start or the end")]
    [TestCase("""[ "No", "件名", null, "メモ" ]""", "the header of column C of table 'Ledger' is empty")]
    [TestCase("""[ "No", "備考", "備考" ]""", "the header '備考' appears more than once")]
    public async Task 依頼16_つなげない見出しはメタ情報の更新が列と理由を示すエラーにする(string header, string message)
    {
        await using var h = await UsageLedger.StartAsync("[ " + header + ", [ \"A001\", \"x\", \"y\", \"z\" ] ]");

        var e = Assert.CatchAsync<GoogleWorkspaceException>(() => h.Connection.GetTableDefinitionAsync("Ledger"))!;

        Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
        Assert.That(e.Message, Does.Contain(message));
    }

    [Test]
    public async Task 見出しが2行の表は1行目を見出しにするとエラーでHeaderRowを2にすれば読める()
    {
        await using var h = await UsageLedger.StartAsync("""
            [ [ "基本", null, "金額の内訳", null ], [ "No", "件名", "税抜", "税" ], [ "A001", "空調点検", 15000, 1500 ] ]
            """);

        var e = Assert.CatchAsync<GoogleWorkspaceException>(() => h.Connection.GetTableDefinitionAsync("Ledger"))!;
        Assert.That(e.Message, Does.Contain("the header of column B of table 'Ledger' is empty"));
        Assert.That(await UsageLedger.Types(UsageLedger.Fresh(h, extra: [("HeaderRow", "2")])), Is.EqualTo("No:String, 件名:String, 税抜:Number, 税:Number"));
    }

    [Test]
    public async Task 大文字と小文字だけが違う見出しは別の列として読み書きできる()
    {
        await using var h = await MockHarness.StartAsync(sheets: UsageLedger.Sheets,
            editMock: m =>
            {
                var sheet = new MockSheet { SheetId = UsageLedger.Sheet, Title = "台帳" };
                sheet.Rows.Add(UsageLedger.Row("""[ "No", "Name", "name" ]"""));
                sheet.Rows.Add(UsageLedger.Row("""[ "A001", "大文字", "小文字" ]"""));
                m.AddSheet(SpreadsheetId, sheet);
            },
            editDesign: d =>
            {
                var item = new ModuleDesign { Name = "Item", DataSourceName = DataSourceName, DbTable = "Ledger", CanCreate = true, CanUpdate = true, CanDelete = true };
                item.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "No", IsManualInput = true });
                item.Fields.Add(new TextFieldDesign { Name = "Upper", DbColumn = "Name" });
                item.Fields.Add(new TextFieldDesign { Name = "Lower", DbColumn = "name" });
                ((IEditableModuleDesign)d.Modules).Add(item);
            });

        var row = (await h.ListAsync("Item", null)).Single();
        Assert.That(UsageLedger.Value(row, "Upper"), Is.EqualTo("大文字"));
        Assert.That(UsageLedger.Value(row, "Lower"), Is.EqualTo("小文字"));
        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A001", d => d.Fields["Lower"] = new TextFieldData { Value = "変更" })), Is.True);
        Assert.That(h.Rows(UsageLedger.Sheet)[1], Is.EqualTo(new object?[] { "A001", "大文字", "変更" }));
    }

    //依頼の 14
    [Test]
    public async Task 依頼14_全角の空白だけのセルの行はキーが空のエラーになり末尾に空白のあるキーは別のレコードになる()
    {
        await using var h = await UsageLedger.StartAsync(edit: s => s.Rows.Add(UsageLedger.Row("""[ null, "　" ]""")));
        //何も無いように見える行。文言は、行とキーの列を言う (どのセルに何があるかは言わない)
        var e = FindException(Assert.CatchAsync(() => h.ListAsync("Item", null))!)!;
        Assert.That(e.Message, Does.Contain("the key column 'No' of row 5 of table 'Ledger' is empty. Every row must have a key."));

        h.EditSheet(UsageLedger.Sheet, s => { s.Rows.RemoveAt(4); s.Rows.Add(UsageLedger.Row("""[ "A001 ", "末尾に空白" ]""")); });
        Assert.That(await UsageLedger.Ids(h, Value("Id.Value", MatchComparison.Equal, "A001")), Is.EqualTo("A001"));
        Assert.That((await h.ListAsync("Item", null)).Select(Id), Does.Contain("A001 "));
        Assert.That(UsageLedger.Succeeded(await h.UpdateAsync("Item", "A001 ", d => d.Fields["Title"] = new TextFieldData { Value = "変更" })), Is.True);
        Assert.That(UsageLedger.CellAt(h, 5, 1)?.Value, Is.EqualTo("変更"));
        Assert.That(UsageLedger.CellAt(h, 2, 1)?.Value, Is.EqualTo("空調点検"));
    }
}
