using Codeer.LowCode.Blazor.Aggregation;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using GoogleWorkspace.Mock;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>モック + 本物のコネクター + 本体の ModuleDataIO で、一覧・条件・並び・結合・集計と読み出しのエラーを確かめる。</summary>
    public class ReadTest
    {
        MockHarness _h = null!;

        [SetUp]
        public async Task SetUp() => _h = await MockHarness.StartAsync();

        [TearDown]
        public async Task TearDown() => await _h.DisposeAsync();

        static SortCondition Sort(string variable, bool descending = false) => new() { Variable = variable, IsDescending = descending };

        [Test]
        public async Task 一覧は先頭ゼロと0円と日本語を保つ()
        {
            var items = await _h.ListAsync("Project", null, Sort("Id.Value"));

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "000031", "000032", "000033" }));
            Assert.That(items.Select(e => Text(e, "Name")), Is.EqualTo(new[] { "本社ビル空調点検", "倉庫照明交換", "支店防火設備点検" }));
            Assert.That(items.Select(e => Field<NumberFieldData>(e, "Amount")!.Value), Is.EqualTo(new decimal?[] { 15000m, 0m, 8000m }));
            Assert.That(Field<DateFieldData>(items[0], "DueDate")!.Value, Is.EqualTo(new DateOnly(2026, 12, 20)));
        }

        //表の行の読み出し (グリッドの実効値だけを読む要求。列の推定の読み出しは書式・数式も読む)
        static bool IsTableRead(global::GoogleWorkspace.Mock.MockRequest request)
            => request.Method == "GET" && request.Query.ContainsKey("ranges") && request.Query.GetValueOrDefault("fields")?.Contains("rowData(values(effectiveValue)))", StringComparison.Ordinal) == true;

        [Test]
        public async Task 一覧はタブをグリッドの実効値で読む()
        {
            await _h.ListAsync("Project", null);

            var get = _h.Mock.Requests.Single(IsTableRead);
            Assert.That(get.Query["ranges"], Is.EqualTo("'Projects'!1:1000"));
            Assert.That(get.Query["fields"], Does.Contain("rowData(values(effectiveValue))"));
            //行を読む応答に、タブの今の行数も入れさせる (行数を引いた後に行が足されたことに気づくため)
            Assert.That(get.Query["fields"], Does.Contain("gridProperties(rowCount,frozenRowCount)"));
        }

        //行数を引いた後・行を読む前に、ほかの人がタブを変えた形 (余りの行の無いタブ: 見出しと 3 件で 4 行)。always なら、行を読む要求のたびに変える
        void EditBeforeTableRead(Action<global::GoogleWorkspace.Mock.MockSheet> edit, bool always = false)
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.RowCount = s.Rows.Count);
            var done = false;
            _h.Mock.BeforeHandle = (request, mock) =>
            {
                if ((done && !always) || !IsTableRead(request)) return;
                done = true;
                mock.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, edit);
            };
        }

        [Test]
        public async Task 行数を引いた後に行を挿し込まれても最後の行を落とさない()
        {
            //2026-12-25 に実測: 4 行のタブの 2 行目に行を挿し込んだ後に 1:4 を読むと、最後の行が応答から欠け、応答のタブの行数は 5。
            //読み直さないと、前からあって今もある 000033 が、一覧・集計・キーの重なりの確かめから黙って落ちる
            EditBeforeTableRead(s =>
            {
                s.Rows.Insert(1, new());
                s.RowCount++;
            });

            var items = await _h.ListAsync("Project", null, Sort("Id.Value"));

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "000031", "000032", "000033" }));
            Assert.That(_h.Mock.Requests.Where(IsTableRead).Select(e => e.Query["ranges"]), Is.EqualTo(new[] { "'Projects'!1:4", "'Projects'!1:5" }));
        }

        [Test]
        public async Task 行数を引いた後に行が消されていたら読み直さずに今の行を読む()
        {
            //2026-12-25 に実測: タブより大きい範囲は、タブの大きさに切り詰めて返る (エラーにならない)
            EditBeforeTableRead(s =>
            {
                s.Rows.RemoveAt(3);
                s.RowCount--;
            });

            var sheet = await _h.Connection.ReadTableAsync(await _h.Connection.GetTableDefinitionAsync("Projects"));

            Assert.That(sheet.Rows.Select(e => e["ProjectId"]), Is.EqualTo(new object?[] { "000031", "000032" }));
            //行数は、行を読んだ応答のもの (削除が、最後の 1 件かを見分けるのに使う)
            Assert.That(sheet.RowCount, Is.EqualTo(3));
            Assert.That(_h.Mock.Requests.Count(IsTableRead), Is.EqualTo(1));
        }

        [Test]
        public async Task 読んでいる間に行が足され続けたら欠けたまま返さずに止める()
        {
            EditBeforeTableRead(s =>
            {
                s.Rows.Insert(1, new());
                s.RowCount++;
            }, always: true);
            var definition = await _h.Connection.GetTableDefinitionAsync("Projects");

            var e = Assert.ThrowsAsync<Server.GoogleWorkspaceException>(() => _h.Connection.ReadTableAsync(definition))!;

            Assert.That(e.Kind, Is.EqualTo(Server.GoogleWorkspaceErrorKind.Conflict));
            Assert.That(e.Message, Does.Contain("rows were being added").And.Contain("Try again"));
            Assert.That(_h.Mock.Requests.Count(IsTableRead), Is.EqualTo(3));
        }

        [Test]
        public async Task 条件の一致と大小()
        {
            Assert.That((await _h.ListAsync("Project", Value("Owner.Value", MatchComparison.Equal, "U01"), Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000031", "000032" }));
            Assert.That((await _h.ListAsync("Project", Value("Amount.Value", MatchComparison.GreaterThan, 0m), Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000031", "000033" }));
            Assert.That((await _h.ListAsync("Project", Value("Amount.Value", MatchComparison.LessThanOrEqual, 8000m), Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000032", "000033" }));
            Assert.That((await _h.ListAsync("Project", Value("DueDate.Value", MatchComparison.GreaterThanOrEqual, new DateOnly(2026, 12, 20)), Sort("Id.Value"))).Select(Id),
                Is.EqualTo(new[] { "000031", "000032" }));
            //文字の一致は大文字・小文字を区別する
            Assert.That(await _h.ListAsync("Project", Value("Owner.Value", MatchComparison.Equal, "u01")), Is.Empty);
        }

        [Test]
        public async Task 部分一致は大文字小文字を区別しない()
        {
            Assert.That((await _h.ListAsync("Project", Value("Name.Value", MatchComparison.Like, "点検"), Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000031", "000033" }));
            Assert.That((await _h.ListAsync("Project", Value("Owner.Value", MatchComparison.Like, "u0"))).Count, Is.EqualTo(3));
        }

        [Test]
        public async Task 空の値の条件()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(4, 1, null));

            Assert.That((await _h.ListAsync("Project", Value("Name.Value", MatchComparison.Equal, null))).Select(Id), Is.EqualTo(new[] { "000033" }));
            Assert.That((await _h.ListAsync("Project", Value("Name.Value", MatchComparison.NotEqual, null), Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000031", "000032" }));
            //空の値は比較にも、その否定にも合わない
            Assert.That((await _h.ListAsync("Project", Not(Value("Name.Value", MatchComparison.Like, "倉庫")), Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000031" }));
        }

        [Test]
        public async Task andとorと否定()
        {
            var and = MultiMatchCondition.And(Value("Owner.Value", MatchComparison.Equal, "U01"), Value("Status.Value", MatchComparison.Equal, "進行中"));
            Assert.That((await _h.ListAsync("Project", and, Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000031", "000032" }));

            var or = MultiMatchCondition.Or(Value("Owner.Value", MatchComparison.Equal, "U02"), Value("Amount.Value", MatchComparison.Equal, 0m));
            Assert.That((await _h.ListAsync("Project", or, Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000032", "000033" }));

            Assert.That((await _h.ListAsync("Project", Not(or), Sort("Id.Value"))).Select(Id), Is.EqualTo(new[] { "000031" }));
        }

        [Test]
        public async Task 並びと2ページ目と総件数()
        {
            var search = new SearchCondition("Project") { LimitCount = 2 };
            search.SortConditions.Add(Sort("Amount.Value", true));
            var first = await _h.IO.GetListAsync(search, 0);
            var second = await _h.IO.GetListAsync(search, 1);

            Assert.That(first.Items.Select(Id), Is.EqualTo(new[] { "000031", "000033" }));
            Assert.That(second.Items.Select(Id), Is.EqualTo(new[] { "000032" }));
            Assert.That(first.TotalCount, Is.EqualTo(3));
            Assert.That(second.TotalCount, Is.EqualTo(3));
        }

        [Test]
        public async Task 同じ値の並びはキーの順で決まる()
        {
            var items = await _h.ListAsync("Project", null, Sort("Owner.Value", true));

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "000033", "000031", "000032" }));
        }

        [Test]
        public async Task Idで1件()
        {
            var item = (await _h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, "000032"))).Single();

            Assert.That(Text(item, "Name"), Is.EqualTo("倉庫照明交換"));
            Assert.That(Field<NumberFieldData>(item, "Amount")!.Value, Is.EqualTo(0m));
            Assert.That(await _h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, "32")), Is.Empty);
        }

        [Test]
        public async Task リンクの結合とリンク越しの条件()
        {
            var items = await _h.ListAsync("Request", null, Sort("Id.Value"));

            Assert.That(items.Select(e => Text(e, "Project.Name")), Is.EqualTo(new[] { "本社ビル空調点検", "支店防火設備点検" }));
            Assert.That(items.Select(e => Field<LinkFieldData>(e, "Project")!.Value), Is.EqualTo(new[] { "000031", "000033" }));

            var linked = await _h.ListAsync("Request", Value("Project.Name.Value", MatchComparison.Like, "本社"));
            Assert.That(linked.Select(Id), Is.EqualTo(new[] { "demo-op-0001" }));

            //リンク越しの列で並べる
            var sorted = await _h.ListAsync("Request", null, Sort("Project.Name.Value"));
            Assert.That(sorted.Select(Id), Is.EqualTo(new[] { "demo-op-0002", "demo-op-0001" }));
        }

        [Test]
        public async Task 一覧をまたぐ条件()
        {
            var items = await _h.ListAsync("Project", Value("Requests.Status.Value", MatchComparison.Equal, "新規"));
            Assert.That(items.Select(Id), Is.EqualTo(new[] { "000031" }));

            var none = await _h.ListAsync("Project", Not(Value("Requests.Status.Value", MatchComparison.Equal, "新規")), Sort("Id.Value"));
            Assert.That(none.Select(Id), Is.EqualTo(new[] { "000032", "000033" }));
        }

        [Test]
        public async Task 一覧の行の読み出しは同じ要求の中でタブを1回だけ読む()
        {
            _h.Mock.ClearRequests();
            await _h.ListAsync("Request", Value("Project.Name.Value", MatchComparison.Like, "点検"), Sort("Project.Name.Value"));

            var reads = _h.Mock.Requests.Where(IsTableRead).Select(e => e.Query["ranges"]).ToList();
            Assert.That(reads.Count(e => e.Contains("'Projects'", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(reads.Count(e => e.Contains("'Requests'", StringComparison.Ordinal)), Is.EqualTo(1));
        }

        [Test]
        public async Task 集計の合計と件数()
        {
            var total = new AggregateCondition("Project");
            total.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Sum, Variable = "Amount.Value" });
            var sum = (await _h.IO.AggregateAsync(total)).Rows.Single();
            Assert.That(sum.Number(0), Is.EqualTo(23000m));

            var u01 = new AggregateCondition("Project")
            {
                Condition = MultiMatchCondition.And(Value("Owner.Value", MatchComparison.Equal, "U01"), Value("Status.Value", MatchComparison.Equal, "進行中")),
            };
            u01.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Count });
            u01.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Sum, Variable = "Amount.Value" });
            var row = (await _h.IO.AggregateAsync(u01)).Rows.Single();
            Assert.That(row.Number(0), Is.EqualTo(2m));
            Assert.That(row.Number(1), Is.EqualTo(15000m));
        }

        [Test]
        public async Task 集計の軸()
        {
            var condition = new AggregateCondition("Project");
            condition.Groups.Add(new ValueGroup { Variable = "Owner.Value" });
            condition.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Sum, Variable = "Amount.Value" });
            condition.SortConditions.Add(new AggregateSort { Target = AggregateSortTarget.Group, Index = 0 });
            var rows = (await _h.IO.AggregateAsync(condition)).Rows;

            Assert.That(rows.Select(e => e.Key(0)), Is.EqualTo(new object[] { "U01", "U02" }));
            Assert.That(rows.Select(e => e.Number(0)), Is.EqualTo(new decimal?[] { 15000m, 8000m }));
        }

        //軸の値の組は、文字にして突き合わせる。値の中に区切りの文字 (U+0001) があっても、別の組と 1 つにしない
        [Test]
        public async Task 集計の軸の値に区切りの文字があっても別の組をまとめない()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(2, 2, MockHarness.Cell("a\u0001vb"));
                s.SetCell(2, 3, MockHarness.Cell("c"));
                s.SetCell(3, 2, MockHarness.Cell("a"));
                s.SetCell(3, 3, MockHarness.Cell("b\u0001vc"));
            });
            var condition = new AggregateCondition("Project");
            condition.Groups.Add(new ValueGroup { Variable = "Owner.Value" });
            condition.Groups.Add(new ValueGroup { Variable = "Status.Value" });
            condition.Measures.Add(new AggregateMeasure { Function = AggregateFunction.Count });
            var result = await _h.IO.AggregateAsync(condition);

            Assert.That(result.Rows.Count, Is.EqualTo(3));
            Assert.That(result.Rows.Select(e => e.Number(0)), Is.All.EqualTo(1m));
        }

        //日時の範囲の端の値を丸めると、期間の始まりが範囲を出る。.NET の例外のまま外へ出さない
        [Test]
        public void 期間の始まりが日付の範囲を出る丸めはエラー()
        {
            //0001 年の日付を、4 月始まりの年度で丸める (始まりは 0000 年の 4 月)
            foreach (var unit in new[] { DateBucket.Year, DateBucket.Quarter })
            {
                var e = Assert.Throws<GoogleWorkspaceException>(() => QueryExecutor.Truncate(new DateOnly(1, 1, 1), new DateBucketSpec(unit, 0, 3)))!;
                Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
                Assert.That(e.Message, Does.Contain("0001-01-01").And.Contain("out of the range"));
            }
            //9999 年の末の日時に、正の時差を足す
            Assert.Throws<GoogleWorkspaceException>(() => QueryExecutor.Truncate(new DateTime(9999, 12, 31, 23, 0, 0), new DateBucketSpec(DateBucket.Day, 540, 0)));
            //範囲の中なら丸められる (0001 年の 4 月は、4 月始まりの年度の始まり)
            Assert.That(QueryExecutor.Truncate(new DateOnly(1, 5, 10), new DateBucketSpec(DateBucket.Year, 0, 3)), Is.EqualTo(new DateTime(1, 4, 1)));
        }

        // ---------------------------------------------------------------- タブの形

        [Test]
        public async Task タブの名前を変えてもタブのIDで読める()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.Title = "案件 (旧)");

            var items = await _h.ListAsync("Project", null);

            Assert.That(items, Has.Count.EqualTo(3));
            Assert.That(_h.Mock.Requests.Last(IsTableRead).Query["ranges"], Is.EqualTo("'案件 (旧)'!1:1000"));
        }

        [Test]
        public async Task 途中の空の行で打ち切らない()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.Rows.Add(new());
                s.Rows.Add(new());
                s.Rows.Add(new() { MockHarness.Cell("000040"), MockHarness.Cell("離れた行"), MockHarness.Cell("U03"), MockHarness.Cell("新規"), MockHarness.Cell(1) });
            });

            var items = await _h.ListAsync("Project", null, Sort("Id.Value"));

            Assert.That(items.Select(Id), Is.EqualTo(new[] { "000031", "000032", "000033", "000040" }));
            //末尾の省略された空のセルは空
            Assert.That(Field<DateFieldData>(items[3], "DueDate")?.Value, Is.Null);
        }

        [Test]
        public async Task 見出しより右のセルは読まない()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 8, MockHarness.Cell("メモ")));

            Assert.That(await _h.ListAsync("Project", null), Has.Count.EqualTo(3));
        }

        [TestCase(AggregateFunction.Sum)]
        [TestCase(AggregateFunction.Avg)]
        public void 合計が大きすぎる集計は列を示してエラー(AggregateFunction function)
        {
            //1 つずつは読める (約 7.9e28 まで)
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(2, 4, MockHarness.Cell(5e28m));
                s.SetCell(3, 4, MockHarness.Cell(5e28m));
            });
            var condition = new AggregateCondition("Project");
            condition.Measures.Add(new AggregateMeasure { Function = function, Variable = "Amount.Value" });

            var e = FindException(Assert.CatchAsync(() => _h.IO.AggregateAsync(condition)))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("Amount").And.Contain("too large"));
        }

        [Test]
        public void キーの重複はエラー()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(3, 0, MockHarness.Cell("000031")));

            var e = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("rows 2 and 3").And.Contain("ProjectId"));
        }

        //依頼のタブ (102) の下の方まで、先にチェックボックス (Done)・数式 (Tax・Rate)・配列数式の流し込み (Twice) を入れてある台帳の形。データは 2 行目と 3 行目だけ
        static void Prefill(MockSheet s)
        {
            s.SetCell(1, 6, MockHarness.Cell("Done"));
            s.SetCell(1, 7, MockHarness.Cell("Tax"));
            s.SetCell(1, 8, MockHarness.Cell("Rate"));
            s.SetCell(1, 9, MockHarness.Cell("Twice"));
            for (var row = 2; row <= 10; row++)
            {
                var isData = row <= 3;
                s.SetCell(row, 6, MockHarness.Cell(row == 2));
                s.SetCell(row, 7, MockHarness.Cell(new JsonObject { ["formula"] = $"=E{row}*0.1", ["value"] = isData ? 500m : 0m }));
                s.SetCell(row, 8, MockHarness.Cell(isData ? new JsonObject { ["formula"] = $"=1/E{row}", ["value"] = 0.5m } : new JsonObject { ["formula"] = $"=1/E{row}", ["error"] = "#DIV/0!" }));
                s.SetCell(row, 9, MockHarness.Cell(row == 2 ? new JsonObject { ["formula"] = "=ARRAYFORMULA(E2:E*2)", ["value"] = 10000m } : new JsonObject { ["spill"] = isData ? 6000m : 0m }));
            }
        }

        [Test]
        public async Task チェックボックスや数式だけの行は飛ばす()
        {
            //MaxRows (3) にも数えない (数えると、依頼のタブは 9 行)
            await using var h = await MockHarness.StartAsync(extra: [("MaxRows", "3")], editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.RequestsSheet, Prefill));

            Assert.That((await h.ListAsync("Request", null)).Select(Id), Is.EquivalentTo(new[] { "demo-op-0001", "demo-op-0002" }));
            var definition = await h.Connection.GetTableDefinitionAsync("Requests");
            Assert.That(new[] { "Done", "Tax", "Rate", "Twice" }.Select(e => (definition.FindColumn(e)!.Type, definition.FindColumn(e)!.IsReadOnly)),
                Is.EqualTo(new[] { (SheetsColumnType.Bool, false), (SheetsColumnType.Number, true), (SheetsColumnType.Number, true), (SheetsColumnType.Number, true) }));
        }

        [Test]
        public async Task チェックボックスや数式だけの行のあるタブに書ける()
        {
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.RequestsSheet, Prefill));

            var added = await h.AddAsync("Request", "demo-op-0003", d => d.Fields["Title"] = new TextFieldData { Value = "点検依頼" });
            Assert.That(added.ExceptionMessage, Is.Empty);
            var updated = await h.UpdateAsync("Request", "demo-op-0002", d => d.Fields["Title"] = new TextFieldData { Value = "変更" });
            Assert.That(updated.ExceptionMessage, Is.Empty);
            var deleted = await h.DeleteAsync("Request", "demo-op-0001");
            Assert.That(deleted.ExceptionMessage, Is.Empty);

            //足した行は、数式などを入れてある行の下に入る (実測。追加の前は 11 行目、上の行を 1 つ消した後は 10 行目)
            Assert.That(h.Rows(MockHarness.RequestsSheet)[9][0], Is.EqualTo("demo-op-0003"));
            Assert.That((await h.ListAsync("Request", null)).Select(e => (Id(e), Text(e, "Title"))), Is.EquivalentTo(new[] { ("demo-op-0002", "変更"), ("demo-op-0003", "点検依頼") }));
        }

        [Test]
        public async Task データの行がまだ無い台帳はチェックボックスと数式の行から型を決める()
        {
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.RequestsSheet, s =>
            {
                Prefill(s);
                s.Rows.RemoveRange(1, 2);
            }));

            Assert.That(await h.ListAsync("Request", null), Is.Empty);
            var definition = await h.Connection.GetTableDefinitionAsync("Requests");
            Assert.That(definition.FindColumn("Done")!.Type, Is.EqualTo(SheetsColumnType.Bool));
            Assert.That((definition.FindColumn("Tax")!.Type, definition.FindColumn("Tax")!.IsReadOnly), Is.EqualTo((SheetsColumnType.Number, true)));
        }

        [TestCase(2, "\"件名だけ\"")]
        [TestCase(4, "0")]
        [TestCase(6, "true")]
        public async Task 手で入れた値があるのにキーが空の行はエラーのまま(int column, string value)
        {
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.RequestsSheet, s =>
            {
                Prefill(s);
                s.SetCell(6, column, MockHarness.Cell(JsonNode.Parse(value)));
                //使っている行の数式のエラーは、キーの空より先にエラーになるので、消しておく
                s.SetCell(6, 8, null);
            }));

            var e = FindException(Assert.CatchAsync(() => h.ListAsync("Request", null)))!;
            Assert.That(e.Message, Does.Contain("row 6").And.Contain("is empty"));
        }

        [Test]
        public async Task 数式の列に手で入れた値があるのにキーが空の行はエラー()
        {
            //数式の列 (Tax) の 6 行目に、数式の代わりに値を打ち、キーを入れ忘れた形。数式のある列は、列ごと読み取り専用だが、
            //手で入れた値は、数式の結果と違って、データ。黙って飛ばすと、打った金額が一覧と集計から落ちる
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.RequestsSheet, s =>
            {
                Prefill(s);
                s.SetCell(6, 7, MockHarness.Cell(50000m));
                //使っている行の数式のエラーは、キーの空より先にエラーになるので、消しておく
                s.SetCell(6, 8, null);
            }));

            var e = FindException(Assert.CatchAsync(() => h.ListAsync("Request", null)))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("row 6").And.Contain("is empty"));
        }

        [Test]
        public async Task 数式が1つだけの列でも手で入れた値とキーの空に気づく()
        {
            //金額の列の 2 行目だけが数式で、5 行目は金額だけを打った行 (キーも、ほかの列も空)
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(2, 4, MockHarness.Cell(new JsonObject { ["formula"] = "=15000", ["value"] = 15000m }));
                s.SetCell(5, 4, MockHarness.Cell(50000m));
            }));

            Assert.That((await h.Connection.GetTableDefinitionAsync("Projects")).FindColumn("Amount")!.IsReadOnly, Is.True);
            var e = FindException(Assert.CatchAsync(() => h.ListAsync("Project", null)))!;
            Assert.That(e.Message, Does.Contain("row 5").And.Contain("is empty"));
        }

        [Test]
        public async Task 読み取り専用の列がある表だけセルが数式かどうかも読む()
        {
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.RequestsSheet, Prefill));

            await h.ListAsync("Request", null);
            await h.ListAsync("Project", null);

            //表の行の読み出し (型の推定の読み出しは、書式も読む)
            string Fields(string tab) => h.Mock.Requests.Last(e => e.Method == "GET" && e.Query.GetValueOrDefault("ranges")?.StartsWith("'" + tab + "'!", StringComparison.Ordinal) == true &&
                e.Query.GetValueOrDefault("fields")?.Contains("effectiveFormat", StringComparison.Ordinal) == false).Query["fields"];
            Assert.That(Fields("Requests"), Does.Contain("rowData(values(effectiveValue,userEnteredValue/formulaValue))"));
            Assert.That(Fields("Projects"), Does.Contain("rowData(values(effectiveValue))").And.Not.Contain("userEnteredValue"));
        }

        [Test]
        public async Task 型の推定も数式の列に手で入れた値のある行をデータの行として見る()
        {
            //読み出しと同じ見分け: 数式の列 (Tax) に文字を打った、キーの空の行は、まだ使っていない行ではない (列の型は、数値と文字が混ざって、文字)
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.RequestsSheet, s =>
            {
                Prefill(s);
                s.SetCell(6, 7, MockHarness.Cell("別途"));
                s.SetCell(6, 8, null);
            }));

            var tax = (await h.Connection.GetTableDefinitionAsync("Requests")).FindColumn("Tax")!;
            Assert.That((tax.Type, tax.IsReadOnly), Is.EqualTo((SheetsColumnType.String, true)));
        }

        [Test]
        public async Task キーの無い表は数式の結果だけの行も読む()
        {
            //IMPORTRANGE やピボット テーブルのタブは、数式の結果がデータ
            await using var h = await MockHarness.StartAsync(sheets: "Requests:102", editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.RequestsSheet, s =>
            {
                s.SetCell(1, 6, MockHarness.Cell("Twice"));
                for (var row = 2; row <= 5; row++) s.SetCell(row, 6, MockHarness.Cell(row == 2 ? new JsonObject { ["formula"] = "=ARRAYFORMULA(E2:E*2)", ["value"] = 10000m } : new JsonObject { ["spill"] = 0m }));
            }));

            var data = await h.Connection.ReadTableAsync(await h.Connection.GetTableDefinitionAsync("Requests"));
            Assert.That(data.RowNumbers, Is.EqualTo(new[] { 2, 3, 4, 5 }));
        }

        [Test]
        public void キーの空はエラー()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(3, 0, null));

            var e = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(e.Message, Does.Contain("row 3").And.Contain("empty"));
        }

        [Test]
        public async Task 表の右に列を足されても読めて追加と更新は元の列に入る()
        {
            //スプレッドシートから定義を作ったあとで、利用者が表の右の端に列を足した形 (見出しと値。データの行より下にも値がある)
            Assert.DoesNotThrowAsync(() => _h.ListAsync("Project", null));
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(1, 6, MockHarness.Cell("Memo"));
                s.SetCell(3, 6, MockHarness.Cell("確認中"));
            });

            var items = await _h.ListAsync("Project", null, Sort("Id.Value"));
            Assert.That(items.Select(Id), Is.EqualTo(new[] { "000031", "000032", "000033" }));
            Assert.That(items.Select(e => Text(e, "Status")), Is.EqualTo(new[] { "進行中", "進行中", "完了" }));

            var added = await _h.AddAsync("Project", "000034", d =>
            {
                d.Fields["Name"] = new TextFieldData { Value = "研修室改修" };
                d.Fields["Amount"] = new NumberFieldData { Value = 12000m };
            });
            var updated = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            Assert.That((added.ExceptionMessage, updated.ExceptionMessage), Is.EqualTo((string.Empty, string.Empty)));
            var rows = _h.Rows(MockHarness.ProjectsSheet);
            //足した列には書かない (追加した行は空・更新した行は元のまま)
            Assert.That(rows.Single(r => (string?)r[0] == "000034").Take(5), Is.EqualTo(new object?[] { "000034", "研修室改修", null, null, 12000m }));
            Assert.That(rows.Single(r => (string?)r[0] == "000034").ElementAtOrDefault(6), Is.Null);
            Assert.That(rows.Single(r => (string?)r[0] == "000032")[3], Is.EqualTo("完了"));
            Assert.That(rows.Single(r => (string?)r[0] == "000032")[6], Is.EqualTo("確認中"));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public void 表の右に足された見出しのセルがエラーでも読める()
        {
            //定義より右のセルは表の外 (許可の前の IMPORTRANGE を右に置いた形)
            Assert.DoesNotThrowAsync(() => _h.ListAsync("Project", null));
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 6, MockHarness.Cell(new JsonObject { ["error"] = "#REF!", ["formula"] = "=IMPORTRANGE(\"x\",\"A1\")" })));

            Assert.DoesNotThrowAsync(() => _h.ListAsync("Project", null));
        }

        //同じ定義を持って同時に走った 2 つの要求。先の要求が定義を捨てた後でも、後の要求に、使っていないメタ情報のファイルの更新を案内しない
        [Test]
        public async Task スプレッドシートから作った定義を別の要求が先に捨てていても読み直しを案内する()
        {
            var connection = _h.Connector.Connection;
            var definition = await connection.GetTableDefinitionAsync("Projects");
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                foreach (var row in s.Rows) row.Insert(1, null);
                s.SetCell(1, 1, MockHarness.Cell("Memo"));
            });

            var first = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connection.ReadTableAsync(definition))!;
            Assert.That(first.Message, Does.Contain("reads the columns again on the next read"));
            var second = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connection.ReadTableAsync(definition))!;
            Assert.That(second.Message, Does.Contain("reads the columns again on the next read").And.Not.Contain("Update the Google Sheets metadata"));

            //作り直した定義は、古い定義を持った要求が遅れて来ても捨てない (作り直しを繰り返さない)
            var renewed = await connection.GetTableDefinitionAsync("Projects");
            Assert.That(renewed, Is.Not.SameAs(definition));
            Assert.ThrowsAsync<GoogleWorkspaceException>(() => connection.ReadTableAsync(definition));
            Assert.That(await connection.GetTableDefinitionAsync("Projects"), Is.SameAs(renewed));
        }

        [Test]
        public async Task スプレッドシートから作った定義は見出しが変わったら次の読み出しで作り直す()
        {
            //スプレッドシートから定義を作ったあとで、表の中 (Name の前) に列を挿し込む
            Assert.DoesNotThrowAsync(() => _h.ListAsync("Project", null));
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                foreach (var row in s.Rows) row.Insert(1, null);
                s.SetCell(1, 1, MockHarness.Cell("Memo"));
            });

            //1 回目は例外 (同じ要求の中で定義を替えない)。メタ情報のファイルが無い構成なので、メタ情報の更新は案内しない
            var e = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("header row").And.Contain("reads the columns again on the next read").And.Not.Contain("Update the Google Sheets metadata"));

            //2 回目は、新しい見出しで読める (起動し直さなくてよい)
            var items = await _h.ListAsync("Project", null, Sort("Id.Value"));
            Assert.That(items.Select(e => Text(e, "Name")), Is.EqualTo(new[] { "本社ビル空調点検", "倉庫照明交換", "支店防火設備点検" }));
            Assert.That((await _h.Connection.GetTableDefinitionAsync("Projects")).SheetColumns.Select(e => e.Name), Is.EqualTo(new[] { "ProjectId", "Memo", "Name", "Owner", "Status", "Amount", "DueDate" }));
        }

        [Test]
        public void 列の順番の変更もエラー()
        {
            Assert.DoesNotThrowAsync(() => _h.ListAsync("Project", null));
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                foreach (var row in s.Rows) (row[1], row[2]) = (row[2], row[1]);
            });

            Assert.That(FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!.Message, Does.Contain("header row"));
        }

        [Test]
        public async Task MaxRowsを超えたらエラー()
        {
            await using var h = await MockHarness.StartAsync(extra: [("MaxRows", "2")]);

            var e = FindException(Assert.CatchAsync(() => h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, "000031"))))!;
            Assert.That(e.Message, Does.Contain("more than 2 rows").And.Contain("MaxRows"));
        }

        [Test]
        public void セルのエラーは行と列を示して例外()
        {
            Assert.DoesNotThrowAsync(() => _h.ListAsync("Project", null));
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(3, 4, MockHarness.Cell(new JsonObject { ["error"] = "#DIV/0!", ["formula"] = "=1/0" })));

            var e = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(e.Message, Does.Contain("row 3").And.Contain("'Amount'").And.Contain("#DIV/0!"));
        }

        [Test]
        public async Task エラーの文字を入力したセルは文字として読む()
        {
            //"#N/A" や "#REF!" と入力した (数式ではない) セルはエラーではない。エラーかは実効値の errorValue で見分ける
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(2, 1, MockHarness.Cell("#N/A"));
                s.SetCell(3, 1, MockHarness.Cell("#REF!"));
            });

            var items = await _h.ListAsync("Project", null, Sort("Id.Value"));

            Assert.That(items.Select(e => Text(e, "Name")).Take(2), Is.EqualTo(new[] { "#N/A", "#REF!" }));
        }

        [Test]
        public void 型に合わない値は行と列を示して例外()
        {
            Assert.DoesNotThrowAsync(() => _h.ListAsync("Project", null));
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 4, MockHarness.Cell("未定")));

            var e = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(e.Message, Does.Contain("row 2").And.Contain("'Amount'").And.Contain("not a number"));
        }

        [Test]
        public async Task 計算の結果の数値は15桁に丸めて読む()
        {
            //実物: 計算の結果は 17 桁まで返る (=0.1+0.2 は 0.30000000000000004、=1/3 は 0.33333333333333331。画面は 0.3)。2026-12-22 の実測
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(2, 4, MockHarness.Cell(new JsonObject { ["formula"] = "=0.1+0.2", ["value"] = 0.30000000000000004m }));
                s.SetCell(3, 4, MockHarness.Cell(new JsonObject { ["formula"] = "=1/3", ["value"] = 0.33333333333333331m }));
                s.SetCell(4, 4, MockHarness.Cell(new JsonObject { ["formula"] = "=2^53", ["value"] = 9007199254740992m }));
            });

            var items = await _h.ListAsync("Project", null, Sort("Id.Value"));
            Assert.That(items.Select(e => Field<NumberFieldData>(e, "Amount")!.Value), Is.EqualTo(new decimal?[] { 0.3m, 0.333333333333333m, 9007199254740990m }));

            //丸めた値で、一致の条件に合う (丸めないと 0.30000000000000004 で、0.3 に合わない)
            Assert.That((await _h.ListAsync("Project", Value("Amount.Value", MatchComparison.Equal, 0.3m))).Select(Id), Is.EqualTo(new[] { "000031" }));
        }

        //実物の JSON の字面 (2026-12-22 の実測。大きい値・小さい値は指数表記で返る)
        [TestCase("0.30000000000000004", "0.3")]
        [TestCase("0.33333333333333331", "0.333333333333333")]
        [TestCase("9007199254740992", "9007199254740990")]
        [TestCase("1.23456789012345e+17", "123456789012345000")]
        [TestCase("1e+20", "100000000000000000000")]
        [TestCase("1.5e-10", "0.00000000015")]
        [TestCase("1234567890.12345", "1234567890.12345")]
        [TestCase("15000", "15000")]
        [TestCase("0", "0")]
        public void JSONの数値は15桁に丸めたdecimalになる(string json, string expected)
        {
            using var document = JsonDocument.Parse(json);
            Assert.That(SheetsValues.TryGetNumber(document.RootElement, out var value), Is.True);
            Assert.That(value, Is.EqualTo(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)));
        }

        [Test]
        public void decimalに入らない大きさの数値は読めない()
        {
            //読み出しでは、型に合わない値として、行と列を示す例外になる
            using var document = JsonDocument.Parse("1e+300");
            Assert.That(SheetsValues.TryGetNumber(document.RootElement, out _), Is.False);
        }

        [TestCase(SheetsColumnType.Number)]
        [TestCase(SheetsColumnType.String)]
        public void decimalに入らない大きさの数値は大きすぎると伝える(SheetsColumnType type)
        {
            using var document = JsonDocument.Parse("1e+300");
            var column = new SheetsColumnDefinition { Name = "Amount", Type = type };

            var e = Assert.Throws<GoogleWorkspaceException>(() => SheetsValues.FromValue("Projects", column, 5, document.RootElement))!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("row 5").And.Contain("column 'Amount'").And.Contain("is a number too large to be read ('1e+300')"));
            Assert.That(e.Message, Does.Not.Contain("is not a number"));
        }

        [Test]
        public void 数値の列の文字は数値でないと伝える()
        {
            using var document = JsonDocument.Parse("\"abc\"");
            var column = new SheetsColumnDefinition { Name = "Amount", Type = SheetsColumnType.Number };

            var e = Assert.Throws<GoogleWorkspaceException>(() => SheetsValues.FromValue("Projects", column, 5, document.RootElement))!;

            Assert.That(e.Message, Does.Contain("is not a number ('abc')"));
        }

        //持ち主が、見出しの上に行 (表題の行・空の行) を挿し込むと、列は変わっていないのに、見出しの行が定義と違うことになる。
        //「メタ情報を更新して」「見出しの行に列の名前を書いて」だけでは、直らないか、悪くする (挿し込まれた行を見出しにした定義ができる) ので、上の行と HeaderRow を言う
        [Test]
        public async Task 見出しの上に行を挿し込まれたときは上の行とHeaderRowを案内する()
        {
            Assert.That(await _h.ListAsync("Project", null), Has.Count.EqualTo(3));
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.Rows.Insert(0, new()));

            var changed = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(changed.Message, Does.Contain("header row (row 1)").And.Contain("rows were inserted above the header row").And.Contain("HeaderRow of the connection string"));

            //定義を作り直す次の読み出しは、見出しの行が空
            var missing = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(missing.Message, Does.Contain("has no header row (row 1 is empty").And.Contain("rows were inserted above the header row").And.Contain("HeaderRow of the connection string"));
        }

        //キーのある表で、見出しの上に題の行を挿し込まれると、定義を作り直す 2 回目からは、題の行を見出しとして読むので、「キーの列が見出しに無い」になる。そこでも、上の行と HeaderRow を言う
        [Test]
        public async Task 見出しの上に題の行を挿し込まれたときもキーの列の文言で上の行とHeaderRowを案内する()
        {
            Assert.That(await _h.ListAsync("Project", null), Has.Count.EqualTo(3));
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.Rows.Insert(0, new());
                s.SetCell(1, 0, MockHarness.Cell("案件の一覧"));
            });

            var changed = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(changed.Message, Does.Contain("header row (row 1)").And.Contain("rows were inserted above the header row"));

            var key = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(key.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.NotFound));
            Assert.That(key.Message, Does.Contain("key column 'ProjectId'").And.Contain("rows were inserted above the header row").And.Contain("HeaderRow of the connection string"));
        }

        //絵文字を途中で切る数式 (LEFT・MID) の結果は、片割れのサロゲートになる見込み (実物では見ていない)。エスケープで届くと、.NET は文字に直せない (GetString が InvalidOperationException)
        [TestCase(SheetsColumnType.String)]
        [TestCase(SheetsColumnType.Number)]
        public void 文字に直せないセルは行と列を示して断る(SheetsColumnType type)
        {
            using var document = JsonDocument.Parse("{\"effectiveValue\":{\"stringValue\":\"ab\\ud83d\"}}");
            var column = new SheetsColumnDefinition { Name = "Name", Type = type };
            Assert.Throws<InvalidOperationException>(() => document.RootElement.GetProperty("effectiveValue").GetProperty("stringValue").GetString());

            var e = Assert.Throws<GoogleWorkspaceException>(() => SheetsValues.FromCell("Projects", column, 5, document.RootElement))!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("row 5").And.Contain("column 'Name'").And.Contain("cannot be read"));
            //値があるかの見分け (まだ使っていない行・型の推定) は、文字に直さずに見る
            Assert.That(SheetsValues.HasValue(document.RootElement), Is.True);
            using var empty = JsonDocument.Parse("{\"effectiveValue\":{\"stringValue\":\"\"}}");
            Assert.That(SheetsValues.HasValue(empty.RootElement), Is.False);
        }

        [Test]
        public void 接続文字列に無い表はエラー()
        {
            var e = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Unknown")))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.NotFound));
        }

        [Test]
        public async Task 無いタブのIDはエラー()
        {
            await using var h = await MockHarness.StartAsync(sheets: "Projects:999:ProjectId");

            var e = FindException(Assert.CatchAsync(() => h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(e.Message, Does.Contain("sheet id 999"));
        }

        [Test]
        public async Task キーの無い表は行番号をキーにして読む()
        {
            await using var h = await MockHarness.StartAsync(sheets: "Projects:101", editDesign: d =>
            {
                var module = new Codeer.LowCode.Blazor.Repository.Design.ModuleDesign { Name = "ProjectRow", DataSourceName = MockHarness.DataSourceName, DbTable = "Projects" };
                module.Fields.Add(new Codeer.LowCode.Blazor.Repository.Design.IdFieldDesign { Name = "Id", DbColumn = "__row" });
                module.Fields.Add(new Codeer.LowCode.Blazor.Repository.Design.TextFieldDesign { Name = "Code", DbColumn = "ProjectId" });
                ((Codeer.LowCode.Blazor.DesignLogic.IEditableModuleDesign)d.Modules).Add(module);
            });

            var items = await h.ListAsync("ProjectRow", null, Sort("Id.Value"));
            Assert.That(items.Select(Id), Is.EqualTo(new[] { "2", "3", "4" }));
            Assert.That(items.Select(e => Text(e, "Code")), Is.EqualTo(new[] { "000031", "000032", "000033" }));
            var one = await h.ListAsync("ProjectRow", Value("Id.Value", MatchComparison.Equal, "3"));
            Assert.That(one.Select(e => Text(e, "Code")), Is.EqualTo(new[] { "000032" }));
        }

        [TestCase("2026-12-06T08:00:00Z")]
        [TestCase("2026-12-06T08:00:00+09:00")]
        [TestCase("2026-12-06 08:00:00")]
        public void 日時の列に渡した文字は時差が付いていても書かれた時刻のまま読む(string text)
        {
            //日時は壁時計の時刻のまま扱う。Z や時差の付いた文字を、サーバーの時刻帯の時刻に換算しない
            Assert.That(SheetsValues.TryConvert(SheetsColumnType.DateTime, text, out var converted), Is.True);
            Assert.That(converted, Is.EqualTo(new DateTime(2026, 12, 6, 8, 0, 0, DateTimeKind.Unspecified)));
            Assert.That(((DateTime)converted!).Kind, Is.EqualTo(DateTimeKind.Unspecified));
        }

        //Convert.ToDecimal は桁区切りを読むので、文字の列の合計で "1,5" が 15 になる。条件の値の変換と同じ形だけを数として読む
        [Test]
        public void 合計に使う値は数の形の文字だけを数として読む()
        {
            Assert.That(SheetsValues.ToDecimal("15"), Is.EqualTo(15m));
            Assert.That(SheetsValues.ToDecimal(" 1.5e1 "), Is.EqualTo(15m));
            Assert.That(SheetsValues.ToDecimal(2.5), Is.EqualTo(2.5m));
            foreach (var value in new object[] { "1,5", "1,2,3", "", "abc", true })
            {
                var e = Assert.Throws<GoogleWorkspaceException>(() => SheetsValues.ToDecimal(value))!;
                Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            }
        }

        [Test]
        public void 丸めると範囲を出るシリアル値は日時にしない()
        {
            //9999-12-31 の最後の 0.5 ミリ秒は、丸めると 10000-01-01 になる
            Assert.That(SheetsValues.FromSerial(2958465.999999999m), Is.Null);
            Assert.That(SheetsValues.FromSerial(2958466m), Is.Null);
            Assert.That(SheetsValues.FromSerial(2958465.99999m), Is.EqualTo(new DateTime(9999, 12, 31, 23, 59, 59, 136)));
        }

        [Test]
        public void 数値のキーは末尾の0を落として返す()
        {
            Assert.That(SheetsValues.TryConvert(SheetsColumnType.Number, "1.00", out var converted), Is.True);
            Assert.That(Convert.ToString(SheetsValues.ToStored(SheetsColumnType.Number, converted), System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo("1"));
        }
    }
}
