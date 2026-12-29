using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using GoogleWorkspace.Mock;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>モック + 本物のコネクター + 本体の ModuleDataIO で、追加・更新・削除と、書けないときの断り方を確かめる。</summary>
    public class WriteTest
    {
        MockHarness _h = null!;

        [SetUp]
        public async Task SetUp() => _h = await MockHarness.StartAsync();

        [TearDown]
        public async Task TearDown() => await _h.DisposeAsync();

        static void AssertSucceeded(ModuleSubmitResult result) => Assert.That(result.ExceptionMessage, Is.Empty, result.ExceptionMessage);

        static void FillProject(ModuleData data)
        {
            data.Fields["Name"] = new TextFieldData { Value = "研修室改修" };
            data.Fields["Owner"] = new TextFieldData { Value = "U02" };
            data.Fields["Status"] = new TextFieldData { Value = "新規" };
            data.Fields["Amount"] = new NumberFieldData { Value = 12000m };
            data.Fields["DueDate"] = new DateFieldData { Value = new DateOnly(2027, 2, 1) };
        }

        [Test]
        public async Task 追加は見出しの順の1行をRAWで末尾に足す()
        {
            AssertSucceeded(await _h.AddAsync("Project", "000034", FillProject));

            var rows = _h.Rows(MockHarness.ProjectsSheet);
            Assert.That(rows, Has.Count.EqualTo(5));
            //日付はシリアル値 (2027-02-01 = 46419)。先頭ゼロの文字はそのまま
            Assert.That(rows[4], Is.EqualTo(new object?[] { "000034", "研修室改修", "U02", "新規", 12000m, 46419m }));
            var append = _h.WriteRequests.Single();
            Assert.That(append.Path, Does.EndWith(":append"));
            Assert.That(append.Query["valueInputOption"], Is.EqualTo("RAW"));
            Assert.That(append.Query["insertDataOption"], Is.EqualTo("INSERT_ROWS"));

            var item = (await _h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, "000034"))).Single();
            Assert.That(Field<DateFieldData>(item, "DueDate")!.Value, Is.EqualTo(new DateOnly(2027, 2, 1)));
        }

        [Test]
        public async Task 途中に空の行があるタブへの追加は最初のかたまりのすぐ下に入る()
        {
            //実物の values:append は、見出しから続く行のかたまりのすぐ下に行を挿し込む (2026-12-17 の実測)。空の行とその下の行は下へずれ、上書きされない
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.Rows.Add(new());
                s.Rows.Add(new() { MockHarness.Cell("000040"), MockHarness.Cell("離れた行"), MockHarness.Cell("U03"), MockHarness.Cell("新規"), MockHarness.Cell(1) });
            });

            AssertSucceeded(await _h.AddAsync("Project", "000034", FillProject));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Select(e => e.ElementAtOrDefault(0)),
                Is.EqualTo(new object?[] { "ProjectId", "000031", "000032", "000033", "000034", null, "000040" }));
            //足した行も、ずれた行も読める
            Assert.That((await _h.ListAsync("Project", null)).Select(Id), Is.EquivalentTo(new[] { "000031", "000032", "000033", "000034", "000040" }));
        }

        [Test]
        public async Task タブのIDが0のタブも読めて目印で書ける()
        {
            //実物では、ブックに最初からあるタブの ID は 0。タブの一覧とグリッドの sheetId は 0 でも入り、目印の位置の sheetId は 0 のとき無い (2026-12-17・18 の実測)
            await using var h = await MockHarness.StartAsync(sheets: "Projects:0:ProjectId,Requests:102:OperationId",
                editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s => s.SheetId = 0));

            Assert.That(await h.ListAsync("Project", null), Has.Count.EqualTo(3));
            AssertSucceeded(await h.AddAsync("Project", "000034", FillProject));
            AssertSucceeded(await h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));
            AssertSucceeded(await h.DeleteAsync("Project", "000031"));

            Assert.That(h.Rows(0).Skip(1).Select(e => (e[0], e[3])), Is.EqualTo(new (object?, object?)[] { ("000032", "完了"), ("000033", "完了"), ("000034", "新規") }));
            Assert.That(h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 更新しても日付の列の書式は残る()
        {
            //実物の RAW の書き込みは、セルの書式を変えない (2026-12-17 の実測)。日付の列を書き換えた後に表の定義を作り直しても、日付のまま
            AssertSucceeded(await _h.UpdateAsync("Project", "000031", d => d.Fields["DueDate"] = new DateFieldData { Value = new DateOnly(2027, 3, 1) }));

            var definition = await new Server.GoogleSheetsConnector(_h.CreateConnection(MockHarness.ConnectionString())).GetDefinitionAsync("Projects");
            Assert.That(definition.FindColumn("DueDate")!.Type, Is.EqualTo(Server.SheetsColumnType.Date));
            var item = (await _h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, "000031"))).Single();
            Assert.That(Field<DateFieldData>(item, "DueDate")!.Value, Is.EqualTo(new DateOnly(2027, 3, 1)));
        }

        [Test]
        public async Task 空の文字のキーでの作成はGUIDを採番しキーを空の文字にする更新は断る()
        {
            //空の文字をそのまま書くと、キーの空の行ができて、タブが読めなくなる。コネクターをじかに呼んで確かめる (本体が空の文字のキーを渡すことがあるかは見ていない)
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString());
            var inserted = await connector.InsertAsync(new ConnectorInsertCommand
            {
                TableName = "Requests",
                KeyColumnNames = new() { "OperationId" },
                Values = new() { new() { ColumnName = "OperationId", Value = "" }, new() { ColumnName = "Title", Value = "点検依頼" } },
            });
            Assert.That(Guid.TryParse((string)inserted.KeyValues.Single(), out _), Is.True);
            Assert.That(_h.Rows(MockHarness.RequestsSheet)[3][0], Is.EqualTo(inserted.KeyValues.Single()));

            var existing = _h.Rows(MockHarness.RequestsSheet)[1][0]!;
            var e = Assert.CatchAsync<GoogleWorkspaceException>(() => connector.UpdateAsync(new ConnectorUpdateCommand
            {
                TableName = "Requests",
                Key = new() { new() { ColumnName = "OperationId", Value = existing } },
                Values = new() { new() { ColumnName = "OperationId", Value = "" } },
            }));
            Assert.That(e!.Message, Does.Contain("cannot be made empty"));
            Assert.That(_h.Rows(MockHarness.RequestsSheet)[1][0], Is.EqualTo(existing));
            Assert.That(await _h.ListAsync("Request", null), Has.Count.EqualTo(3));
        }

        [Test]
        public async Task 文字のキーが空ならGUIDを採番する()
        {
            var result = await _h.AddAsync("Request", null, data =>
            {
                data.Fields["Project"] = new LinkFieldData { Value = "000033" };
                data.Fields["Title"] = new TextFieldData { Value = "点検依頼" };
                data.Fields["Status"] = new TextFieldData { Value = "新規" };
                data.Fields["Amount"] = new NumberFieldData { Value = 11000m };
            });

            AssertSucceeded(result);
            var row = _h.Rows(MockHarness.RequestsSheet)[3];
            Assert.That(Guid.TryParse((string)row[0]!, out _), Is.True);
            Assert.That(row.Skip(1).Take(4), Is.EqualTo(new object?[] { "000033", "点検依頼", "新規", 11000m }));
            Assert.That((await _h.ListAsync("Request", Value("Id.Value", MatchComparison.Equal, (string)row[0]!))).Single().Fields.ContainsKey("Title"), Is.True);
        }

        [Test]
        public async Task 同じキーの追加は送らずに断る()
        {
            var result = await _h.AddAsync("Project", "000031", FillProject);

            Assert.That(result.ExceptionMessage, Does.Contain("same key"));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Has.Count.EqualTo(4));
        }

        [Test]
        public async Task 更新は書く列のセルだけを書く()
        {
            AssertSucceeded(await _h.UpdateAsync("Project", "000032", data =>
            {
                data.Fields["Status"] = new TextFieldData { Value = "完了" };
                data.Fields["Amount"] = new NumberFieldData { Value = 500m };
                data.Fields["Name"] = new TextFieldData { Value = null };
            }));

            var row = _h.Rows(MockHarness.ProjectsSheet)[2];
            Assert.That(row, Is.EqualTo(new object?[] { "000032", null, "U01", "完了", 500m, 46397m }));
            var update = _h.WriteRequests.Single();
            Assert.That(update.Path, Does.EndWith("/values:batchUpdateByDataFilter"));
            var body = JsonNode.Parse(update.Body)!;
            Assert.That(body["valueInputOption"]!.GetValue<string>(), Is.EqualTo("RAW"));
            //行は目印で指す (行番号の範囲ではない)。書かない列 (Id・Owner・DueDate) は null で飛ばす・空にする Name は ""
            var data = body["data"]!.AsArray().Single()!;
            Assert.That(data["dataFilter"]!["developerMetadataLookup"]!["metadataId"], Is.Not.Null);
            Assert.That(data["range"], Is.Null);
            var cells = data["values"]![0]!.AsArray();
            Assert.That(cells.Select(e => e == null ? "null" : e.GetValueKind() == System.Text.Json.JsonValueKind.String ? e.GetValue<string>() : e.ToJsonString()),
                Is.EqualTo(new[] { "null", "", "null", "完了", "500", "null" }));
            //目印は付けた後に消す
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            var create = _h.MarkerRequests.First();
            var metadata = JsonNode.Parse(create.Body)!["requests"]![0]!["createDeveloperMetadata"]!["developerMetadata"]!;
            Assert.That(metadata["location"]!["dimensionRange"]!.ToJsonString(), Is.EqualTo("{\"sheetId\":101,\"dimension\":\"ROWS\",\"startIndex\":2,\"endIndex\":3}"));
        }

        [Test]
        public async Task 無い行の更新は失敗にする()
        {
            var result = await _h.UpdateAsync("Project", "000099", data => data.Fields["Status"] = new TextFieldData { Value = "完了" });

            Assert.That(result.ExceptionMessage, Is.Not.Empty);
            Assert.That(_h.WriteRequests, Is.Empty);
        }

        //読んだ後・目印を付ける前に、ほかの人が上に行を挿し込んだ形 (目印は別の行に付く)
        void InsertBeforeMarking()
        {
            var inserted = false;
            _h.Mock.BeforeHandle = (request, mock) =>
            {
                if (inserted || !request.Body.Contains("createDeveloperMetadata", StringComparison.Ordinal)) return;
                inserted = true;
                mock.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s => s.Rows.Insert(1, new() { MockHarness.Cell("000030"), MockHarness.Cell("割り込み") }));
            };
        }

        //目印の行を確かめた後・書く (消す) 前に、ほかの人がタブを変えた形
        void EditAfterCheck(string pathEnd, Action<MockSheet> edit)
        {
            var done = false;
            _h.Mock.BeforeHandle = (request, mock) =>
            {
                //目印だけを付け外しする要求は除く (行を消す要求は、目印の付け外しと一緒に送られる)
                var isMarkerOnly = request.Body.Contains("DeveloperMetadata\"", StringComparison.Ordinal) && !request.Body.Contains("deleteDimension", StringComparison.Ordinal);
                if (done || !request.Path.EndsWith(pathEnd, StringComparison.Ordinal) || isMarkerOnly) return;
                done = true;
                mock.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, edit);
            };
        }

        [Test]
        public async Task 保存の途中で列が挿し込まれたら書かない()
        {
            //タブを読んだ後・書く前の確かめ (目印の行と見出しの行を読む要求) までの間に、ほかの人が Name の列の前に列を挿し込んだ形。
            //書く要求は A 列からの位置で書くので、見出しを見比べないと、値が 1 つ左の列に入る
            var done = false;
            _h.Mock.BeforeHandle = (request, mock) =>
            {
                if (done || !request.Path.EndsWith(":batchGetByDataFilter", StringComparison.Ordinal)) return;
                done = true;
                mock.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s => { foreach (var row in s.Rows) row.Insert(1, null); });
            };

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(e.Message, Does.Contain("columns of the tab").And.Contain("Nothing was written"));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Single(r => (string?)r[0] == "000032"), Has.None.EqualTo("完了"));
        }

        [Test]
        public async Task 見出しのセルが数式の列があっても更新できる()
        {
            //数式のまま読むと、見出しのセルが数式の列は数式の文字で返る (列名と見比べられない)。その列は飛ばして、ほかの列の見出しで確かめる
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 5, MockHarness.Cell(new JsonObject { ["formula"] = "=\"DueDate\"", ["value"] = "DueDate" })));

            AssertSucceeded(await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Single(r => (string?)r[0] == "000032")[3], Is.EqualTo("完了"));
        }

        //定義の最後の列 (DueDate) の前に、見出しが数式の列 (見出しのセルに配列数式を書く形) を挿し込む
        static void InsertFormulaHeaderColumnBeforeDueDate(MockSheet sheet)
        {
            foreach (var row in sheet.Rows) row.Insert(5, null);
            sheet.SetCell(1, 5, MockHarness.Cell(new JsonObject { ["formula"] = "={\"Total\";ARRAYFORMULA(E2:E*2)}", ["value"] = "Total" }));
        }

        [Test]
        public async Task 保存の途中で最後の列の前に数式の見出しの列が挿し込まれたら書かない()
        {
            //見出しのセルが数式の列は、名前を見比べられないので飛ばすが、飛ばすのは、定義で読み取り専用の列だけ。
            //どの列でも飛ばすと、定義の最後の列の位置に数式の見出しが来たときに、右へずれた DueDate に気づかずに、DueDate の値を挿し込まれた列に書く
            EditAfterCheck(":batchGetByDataFilter", InsertFormulaHeaderColumnBeforeDueDate);

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["DueDate"] = new DateFieldData { Value = new DateOnly(2027, 3, 1) });

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(e.Message, Does.Contain("column 'DueDate'").And.Contain("is a formula").And.Contain("Nothing was written"));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            //挿し込まれた列 (F 列) には何も書かれず、DueDate (G 列) も元のまま
            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[2].Skip(5), Is.EqualTo(new object?[] { null, 46397m }));

            //スプレッドシートから作った定義は捨てられ、次の保存で作り直される (挿し込まれた列は読み取り専用の列になり、DueDate は G 列に書く)
            AssertSucceeded(await _h.UpdateAsync("Project", "000032", d => d.Fields["DueDate"] = new DateFieldData { Value = new DateOnly(2027, 3, 1) }));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[2].Skip(5), Is.EqualTo(new object?[] { null, 46447m }));
        }

        [Test]
        public async Task 保存の途中で最後の列が消されて右にあった数式の見出しの列が詰まってきたら書かない()
        {
            //表の右 (定義の外) に、見出しが数式の列がある。確かめの前に、定義の最後の列 (DueDate) が消されると、その列が DueDate の位置に来る
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 6, MockHarness.Cell(new JsonObject { ["formula"] = "={\"Total\";ARRAYFORMULA(E2:E*2)}", ["value"] = "Total" })));
            EditAfterCheck(":batchGetByDataFilter", s =>
            {
                foreach (var row in s.Rows)
                    if (5 < row.Count) row.RemoveAt(5);
            });

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["DueDate"] = new DateFieldData { Value = new DateOnly(2027, 3, 1) });

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(e.Message, Does.Contain("column 'DueDate'").And.Contain("is a formula").And.Contain("Nothing was written"));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            //詰まってきた列 (F 列) には、何も書かれていない
            Assert.That(_h.Mock.GetSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet).Cell(3, 5)?.Value, Is.Null);
        }

        [Test]
        public async Task 定義を作った後に書ける列の見出しを数式に変えた表は書かずに定義を作り直す()
        {
            //見出しを数式に変えた (列は同じ) のか、見出しが数式の列が挿し込まれた (列がずれた) のかは、数式の文字からは見分けられないので、どちらでも書かない。
            //読み出しは、計算した後の値で見出しを見比べるので、通る
            Assert.That(await _h.ListAsync("Project", null), Has.Count.EqualTo(3));
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 5, MockHarness.Cell(new JsonObject { ["formula"] = "=\"DueDate\"", ["value"] = "DueDate" })));
            Assert.That(await _h.ListAsync("Project", null), Has.Count.EqualTo(3));

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(e.Message, Does.Contain("column 'DueDate'").And.Contain("is a formula").And.Contain("reads the columns again"));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));

            //作り直した定義では、DueDate は読み取り専用の列 (見出しのセルが数式)。ほかの列の更新は通る
            AssertSucceeded(await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));
            Assert.That((await _h.Connection.GetTableDefinitionAsync("Projects")).FindColumn("DueDate")!.IsReadOnly, Is.True);
        }

        [Test]
        public async Task メタ情報を作った後に書ける列の見出しを数式に変えた表は書かずにメタ情報の更新を案内する()
        {
            var project = Path.Combine(Path.GetTempPath(), "clb-gs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(project);
            try
            {
                await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, project);
                var (_, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(project));
                _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 5, MockHarness.Cell(new JsonObject { ["formula"] = "=\"DueDate\"", ["value"] = "DueDate" })));

                var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }, io);

                var e = FindException(result.Exception)!;
                Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
                Assert.That(e.Message, Does.Contain("column 'DueDate'").And.Contain("is a formula").And.Contain("update the Google Sheets metadata"));
                Assert.That(_h.WriteRequests, Is.Empty);
                Assert.That(_h.MarkerCount, Is.EqualTo(0));

                //メタ情報を更新すると、その列は読み取り専用になり、ほかの列の更新が通る
                await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, project);
                (_, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(project));
                AssertSucceeded(await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }, io));
            }
            finally
            {
                Directory.Delete(project, true);
            }
        }

        [Test]
        public async Task 目印を付ける前に行がずれていたら書かない()
        {
            InsertBeforeMarking();
            var update = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });
            Assert.That(update.ExceptionMessage, Does.Contain("moved"));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));

            InsertBeforeMarking();
            var delete = await _h.DeleteAsync("Project", "000033");
            Assert.That(delete.ExceptionMessage, Does.Contain("moved"));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000030", "000030", "000031", "000032", "000033" }));
        }

        [Test]
        public async Task 確かめた後に上へ行が挿し込まれても目印の行に書く()
        {
            var before = _h.Rows(MockHarness.ProjectsSheet);
            EditAfterCheck("/values:batchUpdateByDataFilter", s => s.Rows.Insert(1, new() { MockHarness.Cell("000030"), MockHarness.Cell("割り込み") }));

            AssertSucceeded(await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));

            var rows = _h.Rows(MockHarness.ProjectsSheet);
            Assert.That(rows.Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000030", "000031", "000032", "000033" }));
            //000032 だけが変わり、ほかの行 (挿し込まれた行・行番号 3 に来た 000031) は元のまま
            Assert.That(rows.Skip(1).Select(e => e.ElementAtOrDefault(3)), Is.EqualTo(new[] { null, before[1][3], "完了", before[3][3] }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 確かめた後に並べ替えられても目印の行に書く()
        {
            //データの行を逆順に並べ替える (見出しの行はそのまま)
            EditAfterCheck("/values:batchUpdateByDataFilter", s =>
            {
                var data = s.Rows.Skip(1).Reverse().ToList();
                s.Rows.RemoveRange(1, data.Count);
                s.Rows.AddRange(data);
            });

            AssertSucceeded(await _h.UpdateAsync("Project", "000031", d => d.Fields["Amount"] = new NumberFieldData { Value = 777m }));

            var rows = _h.Rows(MockHarness.ProjectsSheet);
            Assert.That(rows.Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000033", "000032", "000031" }));
            Assert.That(rows.Skip(1).Select(e => e[4]), Is.EqualTo(new object?[] { 8000m, 0m, 777m }));
        }

        [Test]
        public async Task 確かめた後に行が消されていたら書かずに更新できなかったことにする()
        {
            var before = _h.Rows(MockHarness.ProjectsSheet);
            EditAfterCheck("/values:batchUpdateByDataFilter", s => s.Rows.RemoveAt(2));

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            Assert.That(result.ExceptionMessage, Is.Not.Empty);
            var rows = _h.Rows(MockHarness.ProjectsSheet);
            Assert.That(rows, Is.EqualTo(new[] { before[0], before[1], before[3] }));
            Assert.That(_h.WriteRequests.Single().Path, Does.EndWith("/values:batchUpdateByDataFilter"));
        }

        [Test]
        public async Task 確かめた後に行のセルが上へ詰められて別のレコードに書いたら結果不明で伝える()
        {
            //制限 (防げない): 確かめの後・書く要求の前に、上の行 (000031) のセルが消されて上に詰められた形。行の番号は変わらないので、目印は 3 行目に付いたまま (実測 2026-12-28)。
            //3 行目には 000033 のセルが来ていて、書く要求は、そのレコードに書く。書く要求の応答 (updatedData) の、行のキーで気づいて伝える (成功にしない)
            EditAfterCheck("/values:batchUpdateByDataFilter", s =>
            {
                for (var i = 1; i < s.Rows.Count; i++)
                {
                    var next = i + 1 < s.Rows.Count ? s.Rows[i + 1].ToList() : new List<MockCell?>();
                    s.Rows[i].Clear();
                    s.Rows[i].AddRange(next);
                }
            });

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Name"] = new TextFieldData { Value = "書き換えた名前" });

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
            Assert.That(e.Message, Does.Contain("written over another record").And.Contain("in row 3").And.Contain("Version history"));
            //文言にキーの値は入れない
            Assert.That(e.Message, Does.Not.Contain("000032").And.Not.Contain("000033"));
            var rows = _h.Rows(MockHarness.ProjectsSheet);
            Assert.That(rows[1][0], Is.EqualTo("000032"));
            Assert.That(rows[2].Take(2), Is.EqualTo(new object?[] { "000033", "書き換えた名前" }));
            //送り直さない・目印は残さない
            Assert.That(_h.Mock.Requests.Count(IsUpdateRequest), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 確かめた後に別のレコードを上書きで貼り付けられて書いたら結果不明で伝える()
        {
            //制限 (防げない): 上書きの貼り付けでも、目印は動かない (実測)。確かめの前なら、キーの見比べで Conflict になる
            EditAfterCheck("/values:batchUpdateByDataFilter", s =>
            {
                s.SetCell(3, 0, MockHarness.Cell("000050"));
                s.SetCell(3, 1, MockHarness.Cell("貼り付けた行"));
            });

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
            Assert.That(e.Message, Does.Contain("written over another record").And.Contain("in row 3"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[2].Take(4), Is.EqualTo(new object?[] { "000050", "貼り付けた行", _h.Rows(MockHarness.ProjectsSheet)[2][2], "完了" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task キーを変える更新は書いた後の行を新しいキーで確かめる()
        {
            //書く要求の応答の行のキーは、書いた後の値。キーを変える更新を、別のレコードに書いたことにしない
            var existing = _h.Rows(MockHarness.RequestsSheet)[1][0]!;
            var result = await _h.Connector.UpdateAsync(new ConnectorUpdateCommand
            {
                TableName = "Requests",
                Key = new() { new() { ColumnName = "OperationId", Value = existing } },
                Values = new() { new() { ColumnName = "OperationId", Value = "op-renamed" }, new() { ColumnName = "Title", Value = "名前を変えた依頼" } },
            });

            Assert.That(result.IsUpdated, Is.True);
            Assert.That(_h.Rows(MockHarness.RequestsSheet)[1].Take(1), Is.EqualTo(new object?[] { "op-renamed" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 書く要求の応答に書いた行が無ければ結果不明で伝える()
        {
            //実物では見ていない形 (実測では、includeValuesInResponse を付けた要求の応答に、いつも updatedData があった)。書いた行のキーを確かめられないので、成功にしない
            _h.Mock.OmitUpdatedData = true;

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
            Assert.That(e.Message, Does.Contain("does not tell whether the row was written"));
            Assert.That(_h.Mock.Requests.Count(IsUpdateRequest), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 削除は目印の今の位置の行を消す()
        {
            //読んだ後・目印を付けた後 (目印の行を読む前) に上へ行が挿し込まれても、目印の今の位置を消す
            EditAfterCheck("/values:batchGetByDataFilter", s => s.Rows.Insert(1, new() { MockHarness.Cell("000030"), MockHarness.Cell("割り込み") }));

            AssertSucceeded(await _h.DeleteAsync("Project", "000032"));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000030", "000031", "000033" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 位置を引いてから消すまでに上へ行が挿し込まれたら何も消さない()
        {
            //目印の位置を読んでから消す要求を送るまでの間に行が動くと、その番号には別の行が居る。消す要求は、目印がその行にあるときだけ通るので、何も消えない
            EditAfterCheck(":batchUpdate", s => s.Rows.Insert(1, new() { MockHarness.Cell("000030"), MockHarness.Cell("割り込み") }));

            var result = await _h.DeleteAsync("Project", "000032");

            Assert.That(result.ExceptionMessage, Does.Contain("were moved while deleting").And.Contain("Nothing was deleted"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000030", "000031", "000032", "000033" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));

            //やり直せば消える
            AssertSucceeded(await _h.DeleteAsync("Project", "000032"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000030", "000031", "000033" }));
        }

        [Test]
        public async Task 位置を引いてから消すまでにその行が動かされても何も消さない()
        {
            //頼んだ行 (3 行目) が一番下へ動かされ、3 行目には 000033 が詰まってくる
            EditAfterCheck(":batchUpdate", s =>
            {
                var row = s.Rows[2];
                s.Rows.RemoveAt(2);
                s.Rows.Add(row);
            });

            var result = await _h.DeleteAsync("Project", "000032");

            Assert.That(result.ExceptionMessage, Does.Contain("Nothing was deleted"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000033", "000032" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 位置を引いてから消すまでにほかの人が同じ行を消したら別の行を消したことを伝える()
        {
            //残る隙間: 頼んだ行が目印ごと消えると、消す要求は通り、詰まって同じ番号に来た行 (000033) を消す。防げないが、応答 (外した目印が無い) で気づいて伝える
            EditAfterCheck(":batchUpdate", s => s.Rows.RemoveAt(2));

            var result = await _h.DeleteAsync("Project", "000032");

            Assert.That(result.ExceptionMessage, Does.Contain("deleted by someone else").And.Contain("another row"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 消す要求がほかの理由で断られたらその理由のまま伝える()
        {
            //行は動いていない (目印は同じ行にある) ので、「行が動いた」とは言わない
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Skip = 1, Status = 400, Message = "Invalid requests[2].deleteDimension: something else." });

            var result = await _h.DeleteAsync("Project", "000032");

            Assert.That(result.ExceptionMessage, Does.Contain("something else").And.Not.Contain("were moved"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000032", "000033" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        //空の行を足す要求と、行を消す要求は、1 つの batchUpdate。消す要求が断られたら、足す要求も行われない
        [Test]
        public async Task 最後の1件の削除が保護で断られたら空の行も足されない()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.Rows.RemoveRange(2, 2);
                s.RowCount = 2;
                s.FrozenRowCount = 1;
                s.ProtectedColumns.Add(4);
            });

            AssertProtected(await _h.DeleteAsync("Project", "000031"));

            Assert.That(_h.Mock.GetSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet).RowCount, Is.EqualTo(2));
            Assert.That((await _h.ListAsync("Project", null)).Select(Id), Is.EqualTo(new[] { "000031" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [TestCase(1, 2, true)]
        [TestCase(2, 3, true)]
        [TestCase(1, 3, false)]
        [TestCase(0, 2, false)]
        public async Task 最後の1件は固定していない行がほかに無いときだけ空の行を足してから消す(int frozenRowCount, int rowCount, bool isAppended)
        {
            //見出しと、データの行が 1 つ。固定した行が 2 のときは、その行まで固定してあるタブ
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.Rows.RemoveRange(2, 2);
                if (frozenRowCount == 2) s.Rows.Insert(1, new());
                s.RowCount = rowCount;
                s.FrozenRowCount = frozenRowCount;
            });

            AssertSucceeded(await _h.DeleteAsync("Project", "000031"));

            Assert.That(await _h.ListAsync("Project", null), Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            var requests = JsonNode.Parse(_h.WriteRequests.Single().Body)!["requests"]!.AsArray();
            Assert.That(requests.Select(e => ((JsonObject)e!).Single().Key), Is.EqualTo(isAppended
                ? new[] { "deleteDeveloperMetadata", "createDeveloperMetadata", "appendDimension", "deleteDimension" }
                : new[] { "deleteDeveloperMetadata", "createDeveloperMetadata", "deleteDimension" }));
            if (isAppended) Assert.That(requests[2]!["appendDimension"]!.ToJsonString(), Is.EqualTo("{\"sheetId\":101,\"dimension\":\"ROWS\",\"length\":1}"));

            //その後も足せる
            AssertSucceeded(await _h.AddAsync("Project", "000034", FillProject));
            Assert.That((await _h.ListAsync("Project", null)).Select(Id), Is.EqualTo(new[] { "000034" }));
        }

        [Test]
        public async Task 削除はその行を消す()
        {
            AssertSucceeded(await _h.DeleteAsync("Project", "000032"));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000033" }));
            var delete = _h.WriteRequests.Single();
            Assert.That(delete.Path, Does.EndWith(":batchUpdate"));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            //目印を外す (その行にあるときだけ)・同じ ID で付け直す・行を消す、の 3 つを 1 つの要求で送る
            var requests = JsonNode.Parse(delete.Body)!["requests"]!.AsArray();
            Assert.That(requests.Select(e => ((JsonObject)e!).Single().Key), Is.EqualTo(new[] { "deleteDeveloperMetadata", "createDeveloperMetadata", "deleteDimension" }));
            Assert.That(requests[1]!["createDeveloperMetadata"]!["developerMetadata"]!["metadataId"]!.GetValue<long>(),
                Is.EqualTo(requests[0]!["deleteDeveloperMetadata"]!["dataFilter"]!["developerMetadataLookup"]!["metadataId"]!.GetValue<long>()));
            //消した後に、目印が残っているかを読みに行かない (応答で分かる)
            Assert.That(_h.Mock.Requests.Any(e => e.Path.Contains("/developerMetadata/", StringComparison.Ordinal)), Is.False);
            var range = requests[2]!["deleteDimension"]!["range"]!;
            Assert.That(range["sheetId"]!.GetValue<int>(), Is.EqualTo(101));
            Assert.That(range["startIndex"]!.GetValue<int>(), Is.EqualTo(2));
            Assert.That(range["endIndex"]!.GetValue<int>(), Is.EqualTo(3));
        }

        [Test]
        public async Task AllowWriteがfalseなら書かない()
        {
            var (_, io) = _h.CreateIO(MockHarness.ConnectionString(allowWrite: false));

            Assert.That((await _h.AddAsync("Project", "000034", FillProject, io)).ExceptionMessage, Does.Contain("read-only"));
            Assert.That((await _h.UpdateAsync("Project", "000031", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }, io)).ExceptionMessage, Does.Contain("read-only"));
            Assert.That((await _h.DeleteAsync("Project", "000031", io)).ExceptionMessage, Does.Contain("read-only"));
            Assert.That(_h.WriteRequests, Is.Empty);
            //読むのは読み取りのスコープのトークン
            Assert.That(await MockHarness.ListAsync(io, "Project", null), Has.Count.EqualTo(3));
        }

        [Test]
        public async Task 読み取りのスコープのトークンではモックも書き込みを断る()
        {
            var connection = _h.CreateConnection(MockHarness.ConnectionString(allowWrite: false));
            var definition = await new Server.GoogleSheetsConnector(connection).GetDefinitionAsync("Projects");

            var e = Assert.ThrowsAsync<Server.GoogleWorkspaceException>(() => connection.DeleteAnchoredRowAsync(definition.SheetId, 1, 2))!;
            Assert.That(e.Kind, Is.EqualTo(Server.GoogleWorkspaceErrorKind.Forbidden));
        }

        [Test]
        public async Task キーの無い表は読み取り専用()
        {
            await using var h = await MockHarness.StartAsync(sheets: "Projects:101:ProjectId,Requests:102");

            var result = await h.UpdateAsync("Request", "2", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });
            Assert.That(result.ExceptionMessage, Does.Contain("read-only"));
            Assert.That(h.WriteRequests, Is.Empty);
        }

        //Projects の G 列を、配列数式の列にする (起点は originRow。それより下の行は流し込んだ値)。数値は decimal で渡す (int の JsonValue は、モックが値として読めない)
        static void AddArrayColumn(MockSheet s, int originRow)
        {
            s.SetCell(1, 6, MockHarness.Cell(originRow == 1 ? new JsonObject { ["formula"] = "={\"Double\";ARRAYFORMULA(E2:E*2)}", ["value"] = "Double" } : "Double"));
            if (originRow == 2) s.SetCell(2, 6, MockHarness.Cell(new JsonObject { ["formula"] = "=ARRAYFORMULA(E2:E*2)", ["value"] = 30000m }));
            for (var r = originRow + 1; r <= 4; r++) s.SetCell(r, 6, MockHarness.Cell(new JsonObject { ["spill"] = r == 2 ? 30000m : r == 3 ? 0m : 16000m }));
        }

        [TestCase(2)]
        [TestCase(1)]
        public async Task 配列数式の列がある表に行を足しても配列数式は壊れない(int originRow)
        {
            //実物では、配列数式の流し込み先に "" を書くと、起点が #REF! になって列の値が全部消える (2026-12-18 の実測。モックも同じ)。
            //流し込み先には数式の印が無いので、「値があるのに入力が無いセル」の列を読み取り専用と推定し、追加では null を送る (書かない)
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s => AddArrayColumn(s, originRow)));

            AssertSucceeded(await h.AddAsync("Project", "000034", FillProject));

            var sheet = h.Mock.GetSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet);
            Assert.That(sheet.Cell(originRow, 6)!.Error, Is.Null);
            Assert.That(sheet.Cell(4, 6)!.Value, Is.EqualTo(16000m));
            //配列数式の列 (7 列目) は null (書かない)
            Assert.That(h.WriteRequests.Single().Body, Does.EndWith(",46419,null]]}"));
            //足した後も読める (壊れていれば、起点のセルのエラーで例外になる)
            Assert.That((await h.ListAsync("Project", null)).Select(Id), Is.EquivalentTo(new[] { "000031", "000032", "000033", "000034" }));
        }

        [Test]
        public async Task 配列数式が流し込んだ列は更新できない()
        {
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s =>
            {
                //金額の列を、見出しの行に起点を置いた配列数式にする (データの行には数式の印が無い)
                s.SetCell(1, 4, MockHarness.Cell(new JsonObject { ["formula"] = "={\"Amount\";ARRAYFORMULA(H2:H*2)}", ["value"] = "Amount" }));
                for (var r = 2; r <= 4; r++) s.SetCell(r, 4, MockHarness.Cell(new JsonObject { ["spill"] = 1000m * r }));
            }));

            var result = await h.UpdateAsync("Project", "000031", d => d.Fields["Amount"] = new NumberFieldData { Value = 1m });
            Assert.That(result.ExceptionMessage, Does.Contain("formulas"));
            Assert.That(h.WriteRequests, Is.Empty);
        }

        [Test]
        public async Task 追加で値の無い列は空の文字でなくnullを送る()
        {
            //"" を送ると、見えない空の文字がセルに入る (実物では ISBLANK が FALSE になる。2026-12-18 の実測)
            AssertSucceeded(await _h.AddAsync("Project", "000034", d => d.Fields["Name"] = new TextFieldData { Value = "名前だけ" }));

            var body = _h.WriteRequests.Single().Body;
            Assert.That(body, Does.Not.Contain("\"\""));
            Assert.That(body, Does.EndWith(",null,null,null,null]]}"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[4].Take(2), Is.EqualTo(new object?[] { "000034", "名前だけ" }));
        }

        [Test]
        public async Task 数式の列は読み取り専用で更新できない()
        {
            await using var h = await MockHarness.StartAsync(editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s =>
            {
                for (var r = 2; r <= 4; r++) s.SetCell(r, 4, MockHarness.Cell(new JsonObject { ["formula"] = "=1000*" + r, ["value"] = 1000 * r }));
            }));

            var result = await h.UpdateAsync("Project", "000031", d => d.Fields["Amount"] = new NumberFieldData { Value = 1m });
            Assert.That(result.ExceptionMessage, Does.Contain("formulas"));
            Assert.That(h.WriteRequests, Is.Empty);
        }

        [Test]
        public async Task 定義の後に数式になったセルは上書きしない()
        {
            await _h.ListAsync("Project", null);
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 4, MockHarness.Cell(new JsonObject { ["formula"] = "=SUM(1,2)", ["value"] = 3 })));

            var result = await _h.UpdateAsync("Project", "000031", d => d.Fields["Amount"] = new NumberFieldData { Value = 1m });
            Assert.That(result.ExceptionMessage, Does.Contain("formula"));
            Assert.That(_h.WriteRequests, Is.Empty);

            //メタ情報のファイルを使わない構成では、メタ情報の更新を案内しない (更新するものが無い)。定義を捨てて、次の読み出しで作り直す (その列は読み取り専用になる)
            var e = FindException(result.Exception)!;
            Assert.That(e.Message, Does.Contain("Nothing was written").And.Contain("reads the columns again").And.Not.Contain("Update the Google Sheets metadata"));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            Assert.That((await _h.Connection.GetTableDefinitionAsync("Projects")).FindColumn("Amount")!.IsReadOnly, Is.True);
        }

        [Test]
        public async Task メタ情報を作った後に数式になったセルは上書きせずにメタ情報の更新を案内する()
        {
            var project = Path.Combine(Path.GetTempPath(), "clb-gs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(project);
            try
            {
                await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, project);
                var (_, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(project));
                _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 4, MockHarness.Cell(new JsonObject { ["formula"] = "=SUM(1,2)", ["value"] = 3 })));

                var result = await _h.UpdateAsync("Project", "000031", d => d.Fields["Amount"] = new NumberFieldData { Value = 1m }, io);

                var e = FindException(result.Exception)!;
                Assert.That(e.Message, Does.Contain("has a formula").And.Contain("Nothing was written").And.Contain("Update the Google Sheets metadata").And.Not.Contain("reads the columns again"));
                Assert.That(_h.WriteRequests, Is.Empty);
                Assert.That(_h.MarkerCount, Is.EqualTo(0));
            }
            finally
            {
                Directory.Delete(project, true);
            }
        }

        [Test]
        public async Task 上限ちょうどの表への追加は送らずに断り表は読み書きできるまま()
        {
            //MaxRows=3 で、行が 3 つ。足すと、その後は読み出しが上限の例外になり、更新も削除もできなくなる
            await using var h = await MockHarness.StartAsync(extra: [("MaxRows", "3")]);

            var result = await h.AddAsync("Project", "000034", FillProject);

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("already has 3 rows").And.Contain("MaxRows").And.Contain("Nothing was written"));
            Assert.That(h.WriteRequests, Is.Empty);
            Assert.That((await h.ListAsync("Project", null)).Select(Id), Is.EquivalentTo(new[] { "000031", "000032", "000033" }));

            //同じキーの追加は、上限より先に、キーの重なりで断る
            Assert.That(FindException((await h.AddAsync("Project", "000031", FillProject)).Exception)!.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));

            //断った後も、更新と削除はできて、1 件減れば足せる
            AssertSucceeded(await h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));
            AssertSucceeded(await h.DeleteAsync("Project", "000031"));
            AssertSucceeded(await h.AddAsync("Project", "000034", FillProject));
            Assert.That((await h.ListAsync("Project", null)).Select(Id), Is.EquivalentTo(new[] { "000032", "000033", "000034" }));
        }

        [Test]
        public async Task 上限の1件手前の表には追加できて数えるのは値のある行だけ()
        {
            //MaxRows=4 で、行が 3 つ。下に、チェックボックスだけの行 (まだ使っていない行) と空の行があっても、数えない
            await using var h = await MockHarness.StartAsync(extra: [("MaxRows", "4")]);
            h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(6, 3, MockHarness.Cell(false));
                s.SetCell(7, 3, MockHarness.Cell(false));
            });

            AssertSucceeded(await h.AddAsync("Project", "000034", FillProject));
            Assert.That(await h.ListAsync("Project", null), Has.Count.EqualTo(4));

            var e = FindException((await h.AddAsync("Project", "000035", FillProject)).Exception)!;
            Assert.That(e.Message, Does.Contain("already has 4 rows"));
            Assert.That(await h.ListAsync("Project", null), Has.Count.EqualTo(4));
        }

        [Test]
        public async Task イコールで始まるキーの行も更新と削除ができる()
        {
            //画面でアポストロフィつきで打ったキー ('=abc・'001) は、実物では、グリッドでも、数式のまま読む要求でも、アポストロフィの無い文字で返る (2026-12-25 に実測)。
            //書く前のキーの確かめは、数式のまま読んだ文字と見比べるので、同じ文字で返れば通る (先頭ゼロのキーは、ほかのテストの 000031)
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 0, MockHarness.Cell("=abc")));

            AssertSucceeded(await _h.UpdateAsync("Project", "=abc", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Single(e => (string?)e[0] == "=abc")[3], Is.EqualTo("完了"));

            AssertSucceeded(await _h.DeleteAsync("Project", "=abc"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => (string?)e[0]), Is.EqualTo(new[] { "000032", "000033" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task イコールで始まる文字を保存した項目も更新できる()
        {
            //実物は、RAW で書いた「=」で始まる文字を文字のまま持ち、数式のまま読む要求には、数式と同じ形 (=1+1) で返す (実測)。数式と取り違えて断らない
            AssertSucceeded(await _h.UpdateAsync("Project", "000031", d => d.Fields["Name"] = new TextFieldData { Value = "=====" }));
            AssertSucceeded(await _h.UpdateAsync("Project", "000031", d => d.Fields["Name"] = new TextFieldData { Value = "=1+1" }));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Single(e => (string?)e[0] == "000031")[1], Is.EqualTo("=1+1"));
            Assert.That((await _h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, "000031"))).Single().Fields["Name"], Is.InstanceOf<TextFieldData>().And.Property("Value").EqualTo("=1+1"));

            AssertSucceeded(await _h.UpdateAsync("Project", "000031", d => d.Fields["Name"] = new TextFieldData { Value = "点検" }));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Single(e => (string?)e[0] == "000031")[1], Is.EqualTo("点検"));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 文字の列の数式は結果が文字でも上書きしない()
        {
            await _h.ListAsync("Project", null);
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 1, MockHarness.Cell(new JsonObject { ["formula"] = "=\"=a\"&\"b\"", ["value"] = "=ab" })));

            var result = await _h.UpdateAsync("Project", "000031", d => d.Fields["Name"] = new TextFieldData { Value = "x" });
            Assert.That(result.ExceptionMessage, Does.Contain("formula"));
            Assert.That(_h.WriteRequests, Is.Empty);
        }

        //保護された範囲 (サービス アカウントが「編集できるユーザー」に入っていない)。実物は 403 でなく 400 で断る (REQ-01 の 38)。権限の問題なので Forbidden にする
        static void AssertProtected(ModuleSubmitResult result)
        {
            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Forbidden), e.Message);
            Assert.That(e.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.BadRequest));
            Assert.That(e.ErrorStatus, Is.EqualTo("INVALID_ARGUMENT"));
            Assert.That(e.Message, Does.Contain("You are trying to edit a protected cell or object").And.Contain("editors of the protected range"));
        }

        [Test]
        public async Task 保護した列への更新はForbiddenで何も書かず目印も残さない()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.ProtectedColumns.Add(4));
            var before = _h.Rows(MockHarness.ProjectsSheet);

            AssertProtected(await _h.UpdateAsync("Project", "000032", data => data.Fields["Amount"] = new NumberFieldData { Value = 500m }));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Is.EqualTo(before));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 列を保護したタブは保護していない列の更新だけが通り追加と削除はForbidden()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.ProtectedColumns.Add(4));

            //保護していない列だけの更新は通る
            AssertSucceeded(await _h.UpdateAsync("Project", "000032", data => data.Fields["Status"] = new TextFieldData { Value = "完了" }));
            var before = _h.Rows(MockHarness.ProjectsSheet);
            Assert.That(before[2][3], Is.EqualTo("完了"));

            //行の追加と削除は、保護した列に値を書かなくても断られる (実測)
            AssertProtected(await _h.AddAsync("Project", "000034", data => data.Fields["Name"] = new TextFieldData { Value = "研修室改修" }));
            AssertProtected(await _h.DeleteAsync("Project", "000032"));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Is.EqualTo(before));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task ほかの400はInvalidRequestのまま()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "batchUpdateByDataFilter", Status = 400, Message = "Invalid data[0]: something else." });

            var e = FindException((await _h.UpdateAsync("Project", "000032", data => data.Fields["Amount"] = new NumberFieldData { Value = 500m })).Exception)!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Not.Contain("protected range"));
        }

        [Test]
        public async Task 目印がいっぱいのタブの更新と削除は掃除を案内して何も書かない()
        {
            //外しそこねた目印が、タブの上限まで溜まった形 (実測: キー 18 文字 + 値 32 文字の目印が 600 個で 30,000 文字。REQ-01 の 33)
            for (var i = 0; i < 600; i++)
                _h.Mock.AddDeveloperMetadata(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, 2, GoogleSheetsConnection.RowAnchorKey, Guid.NewGuid().ToString("N"));
            var before = _h.Rows(MockHarness.ProjectsSheet);

            foreach (var result in new[]
            {
                await _h.UpdateAsync("Project", "000032", data => data.Fields["Amount"] = new NumberFieldData { Value = 500m }),
                await _h.DeleteAsync("Project", "000032"),
            })
            {
                var e = FindException(result.Exception)!;
                Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest), e.Message);
                Assert.That(e.Message, Does.Contain("full of row markers").And.Contain("Nothing was written").And.Contain("deleteDeveloperMetadata").And.Contain("'codeer.lowcode.row'"));
                //Google の文言も残す
                Assert.That(e.Message, Does.Contain("would exceed the allowed storage limit").And.Contain("HTTP 400"));
            }
            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Is.EqualTo(before));
            Assert.That(_h.MarkerCount, Is.EqualTo(600));

            //追加は目印を使わないので通る
            AssertSucceeded(await _h.AddAsync("Project", "000034", FillProject));
        }

        [Test]
        public async Task 目印が上限の1つ手前までなら更新できる()
        {
            for (var i = 0; i < 599; i++)
                _h.Mock.AddDeveloperMetadata(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, 2, GoogleSheetsConnection.RowAnchorKey, Guid.NewGuid().ToString("N"));

            AssertSucceeded(await _h.UpdateAsync("Project", "000032", data => data.Fields["Amount"] = new NumberFieldData { Value = 500m }));

            Assert.That(_h.MarkerCount, Is.EqualTo(599));
        }

        [Test]
        public async Task 書き込みの5xxは結果不明で送り直さない()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":append", Status = 503, Count = 5 });

            var result = await _h.AddAsync("Project", "000034", FillProject);

            Assert.That(result.ExceptionMessage, Does.Contain("unknown"));
            Assert.That(_h.WriteRequests.Count(e => e.Path.EndsWith(":append", StringComparison.Ordinal)), Is.EqualTo(1));
        }

        [Test]
        public async Task 書き込みの応答が届かなければ結果不明で送り直さない()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":append", Mode = "DropAfter" });

            var result = await _h.AddAsync("Project", "000034", FillProject);

            Assert.That(result.ExceptionMessage, Does.Contain("unknown"));
            Assert.That(_h.WriteRequests.Count(e => e.Path.EndsWith(":append", StringComparison.Ordinal)), Is.EqualTo(1));
            //モックは処理したので行はある
            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Has.Count.EqualTo(5));
        }

        [Test]
        public async Task 書き込みの429は待って送り直す()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":append", Status = 429, RetryAfterSeconds = 2 });

            AssertSucceeded(await _h.AddAsync("Project", "000034", FillProject));

            Assert.That(_h.WriteRequests.Count(e => e.Path.EndsWith(":append", StringComparison.Ordinal)), Is.EqualTo(2));
            Assert.That(_h.Delays, Does.Contain(TimeSpan.FromSeconds(2)));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Has.Count.EqualTo(5));
        }

        //案件のモジュールを、論理削除 (LogicalDelete の項目 → タブの Deleted の列) にした形。withCheckboxes なら、データの行にオフのチェックボックスを入れておく
        static Task<MockHarness> StartWithLogicalDeleteAsync(bool withCheckboxes)
            => MockHarness.StartAsync(
                editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s =>
                {
                    s.SetCell(1, 6, MockHarness.Cell("Deleted"));
                    if (withCheckboxes) for (var row = 2; row <= 4; row++) s.SetCell(row, 6, MockHarness.Cell(false));
                }),
                editDesign: d => d.Modules.Find("Project")!.Fields.Add(new Codeer.LowCode.Blazor.Repository.Design.BooleanFieldDesign { Name = "LogicalDelete", DbColumn = "Deleted" }));

        [TestCase(true)]
        [TestCase(false)]
        public async Task 論理削除のモジュールは削除が更新になり行はタブに残る(bool withCheckboxes)
        {
            //本体は、論理削除の項目のあるモジュールの削除を、更新 (LogicalDelete = true) として呼ぶ。コネクターの削除 (行番号で消す要求) は呼ばれない。
            //更新は目印の行に書くので、消す要求の「同じ瞬間にほかの人が同じ行を消すと、別の行を消す」形が起きない
            await using var h = await StartWithLogicalDeleteAsync(withCheckboxes);

            AssertSucceeded(await h.DeleteAsync("Project", "000032"));

            var rows = h.Rows(MockHarness.ProjectsSheet);
            Assert.That(rows.Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000032", "000033" }));
            //列にチェックボックスがあれば、真偽の列になり、TRUE が入る。空の列のまま定義を作ると、文字の列になり、文字の True が入る (一覧からは外れるが、チェックボックスにならない)
            Assert.That((await h.Connection.GetTableDefinitionAsync("Projects")).FindColumn("Deleted")!.Type, Is.EqualTo(withCheckboxes ? SheetsColumnType.Bool : SheetsColumnType.String));
            Assert.That(rows[2][6], Is.EqualTo(withCheckboxes ? true : "True"));
            Assert.That(h.WriteRequests.Select(e => e.Path.Split(':').Last()), Is.EqualTo(new[] { "batchUpdateByDataFilter" }));
            Assert.That(h.Mock.Requests.Any(e => e.Body.Contains("deleteDimension", StringComparison.Ordinal)), Is.False);
            Assert.That(h.MarkerCount, Is.EqualTo(0));
            //消した行は一覧から外れる (Deleted が空のセルの行は残る)
            Assert.That((await h.ListAsync("Project", null)).Select(Id), Is.EquivalentTo(new[] { "000031", "000033" }));

            //行はタブに残っているので、同じキーの行は足せない
            var added = await h.AddAsync("Project", "000032", FillProject);
            Assert.That(added.ExceptionMessage, Does.Contain("already has a row with the same key"));
        }

        //書き込みの要求が 429 で断られて、コネクターが待っている間に、ほかの人がタブを変えた形 (待つ時間は進めない)。skip は、先に通す要求の数
        void EditDuringQuotaWait(string pathContains, Action edit, int skip = 0)
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = pathContains, Status = 429, Skip = skip });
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

        [Test]
        public async Task 削除が429で待っている間にほかの人が同じ行を消しても別の行を消さない()
        {
            //消す要求は行番号で消す。待った後に同じ要求を送ると、詰まって同じ番号に来た 000033 を消す (目印が行ごと消えているので、目印の付け直しも通る)
            EditDuringQuotaWait(":batchUpdate", () => _h.EditSheet(MockHarness.ProjectsSheet, s => s.Rows.RemoveAt(2)), skip: 1);

            AssertSucceeded(await _h.DeleteAsync("Project", "000032"));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000033" }));
            Assert.That(_h.Delays.Select(e => (int)e.TotalSeconds), Is.EqualTo(new[] { 4 }));
            //消す要求は 1 回だけ (待った後は、タブを読み直して、行が無いので送らない)
            Assert.That(_h.WriteRequests.Count(e => e.Body.Contains("deleteDimension", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 削除が429で待っている間に行が動いたら今の位置で頼んだ行を消す()
        {
            //頼んだ行 (3 行目) が一番下へ動かされ、3 行目には 000033 が詰まってくる
            EditDuringQuotaWait(":batchUpdate", () => _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                var row = s.Rows[2];
                s.Rows.RemoveAt(2);
                s.Rows.Add(row);
            }), skip: 1);

            AssertSucceeded(await _h.DeleteAsync("Project", "000032"));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000033" }));
            var deletes = _h.WriteRequests.Where(e => e.Body.Contains("deleteDimension", StringComparison.Ordinal)).Select(e => e.Body).ToList();
            Assert.That(deletes, Has.Count.EqualTo(2));
            Assert.That(deletes[1], Is.Not.EqualTo(deletes[0]));
            //目印は付けたまま使い回す (付け直さない)
            Assert.That(_h.MarkerRequests.Count(e => e.Body.Contains("createDeveloperMetadata", StringComparison.Ordinal) && !e.Body.Contains("deleteDimension", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 更新が429で待っている間に列が挿し込まれたら書かない()
        {
            //書く要求は A 列からの位置で書く。待った後に同じ要求を送ると、Status の値が、1 つ左の Owner の列に入る
            EditDuringQuotaWait(":batchUpdateByDataFilter", () => _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                foreach (var row in s.Rows) row.Insert(1, null);
                s.SetCell(1, 1, MockHarness.Cell("NewColumn"));
            }));

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            Assert.That(result.ExceptionMessage, Does.Contain("different from the columns"));
            var rows = _h.Rows(MockHarness.ProjectsSheet);
            Assert.That(rows[0], Is.EqualTo(new object?[] { "ProjectId", "NewColumn", "Name", "Owner", "Status", "Amount", "DueDate" }));
            Assert.That(rows[2][3], Is.EqualTo("U01"));
            Assert.That(rows[2][4], Is.EqualTo("進行中"));
            Assert.That(_h.WriteRequests.Count(e => e.Path.EndsWith(":batchUpdateByDataFilter", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 更新が429で待っている間に行が動いたら確かめ直して頼んだ行に書く()
        {
            EditDuringQuotaWait(":batchUpdateByDataFilter", () => _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                var row = s.Rows[2];
                s.Rows.RemoveAt(2);
                s.Rows.Add(row);
            }));

            AssertSucceeded(await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));

            var rows = _h.Rows(MockHarness.ProjectsSheet);
            Assert.That(rows.Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000033", "000032" }));
            Assert.That(rows.Skip(1).Select(e => e[3]), Is.EqualTo(new object?[] { "進行中", "完了", "完了" }));
            Assert.That(_h.Delays.Select(e => (int)e.TotalSeconds), Is.EqualTo(new[] { 4 }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 更新が429で待っている間にほかの人が同じ行を消したら書かない()
        {
            EditDuringQuotaWait(":batchUpdateByDataFilter", () => _h.EditSheet(MockHarness.ProjectsSheet, s => s.Rows.RemoveAt(2)));

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            //行が無いので、更新できなかった (本体が、ほかの人の変更として伝える)。成功にはならない
            Assert.That(result.ExceptionMessage, Is.Not.Empty);
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[3]), Is.EqualTo(new object?[] { "進行中", "完了" }));
            Assert.That(_h.WriteRequests.Count(e => e.Path.EndsWith(":batchUpdateByDataFilter", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 追加が429で待っている間にタブの名前が入れ替わっても別のタブに足さない()
        {
            //足す要求は、タブを名前で指す。待った後に同じ要求を送ると、元の名前を付けられた別のタブ (102) に行が入る
            EditDuringQuotaWait(":append", () =>
            {
                _h.EditSheet(MockHarness.ProjectsSheet, s => s.Title = "Projects_Old");
                _h.EditSheet(MockHarness.RequestsSheet, s => s.Title = "Projects");
            });
            var requests = _h.Rows(MockHarness.RequestsSheet).Count;

            AssertSucceeded(await _h.AddAsync("Project", "000034", FillProject));

            Assert.That(_h.Rows(MockHarness.RequestsSheet), Has.Count.EqualTo(requests));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000032", "000033", "000034" }));
            var appends = _h.WriteRequests.Where(e => e.Path.EndsWith(":append", StringComparison.Ordinal)).Select(e => Uri.UnescapeDataString(e.Path)).ToList();
            Assert.That(appends, Has.Count.EqualTo(2));
            Assert.That(appends[0], Does.Contain("'Projects'!"));
            Assert.That(appends[1], Does.Contain("'Projects_Old'!"));
        }

        [Test]
        public async Task 追加が429で待っている間に同じキーの行が足されたら重なりで断る()
        {
            EditDuringQuotaWait(":append", () => _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(5, 0, MockHarness.Cell("000034"))));

            var result = await _h.AddAsync("Project", "000034", FillProject);

            Assert.That(result.ExceptionMessage, Does.Contain("already has a row with the same key"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Has.Count.EqualTo(5));
            Assert.That(_h.WriteRequests.Count(e => e.Path.EndsWith(":append", StringComparison.Ordinal)), Is.EqualTo(1));
        }

        [Test]
        public async Task 位置で書く要求が一分ごとの割り当てに当たり続けたら何も書かずに案内つきで伝える()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":append", Status = 429, Count = 4 });

            var result = await _h.AddAsync("Project", "000034", FillProject);

            Assert.That(result.ExceptionMessage, Does.Contain("A per-minute quota of the Google API was exceeded")
                .And.Contain("This request was not processed.").And.Contain("Wait about a minute and try again"));
            Assert.That(_h.Delays.Select(e => (int)e.TotalSeconds), Is.EqualTo(new[] { 4, 8, 16 }));
            Assert.That(_h.WriteRequests.Count(e => e.Path.EndsWith(":append", StringComparison.Ordinal)), Is.EqualTo(4));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Has.Count.EqualTo(4));
        }

        [Test]
        public async Task 更新が一分ごとの割り当てに当たり続けたら書かずに目印を外す()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdateByDataFilter", Status = 429, Count = 4 });

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            Assert.That(result.ExceptionMessage, Does.Contain("A per-minute quota of the Google API was exceeded").And.Contain("This request was not processed."));
            Assert.That(_h.Delays.Select(e => (int)e.TotalSeconds), Is.EqualTo(new[] { 4, 8, 16 }));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[2][3], Is.EqualTo("進行中"));
            Assert.That(_h.WriteRequests.Count(e => e.Path.EndsWith(":batchUpdateByDataFilter", StringComparison.Ordinal)), Is.EqualTo(4));
            //目印は 1 回だけ付けて使い回し、最後に外す
            Assert.That(_h.MarkerRequests.Count(e => e.Body.Contains("createDeveloperMetadata", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 削除が一分ごとの割り当てに当たり続けたら消さずに目印を外す()
        {
            //最初の batchUpdate は目印を付ける要求。消す要求の 4 回を断り、最後の、目印を外す要求は通す
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429, Skip = 1, Count = 4 });

            var result = await _h.DeleteAsync("Project", "000032");

            Assert.That(result.ExceptionMessage, Does.Contain("A per-minute quota of the Google API was exceeded").And.Contain("This request was not processed."));
            Assert.That(_h.Delays.Select(e => (int)e.TotalSeconds), Is.EqualTo(new[] { 4, 8, 16 }));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000032", "000033" }));
            Assert.That(_h.WriteRequests.Count(e => e.Body.Contains("deleteDimension", StringComparison.Ordinal)), Is.EqualTo(4));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 削除の目印を付ける要求が429で待っている間に行が消されても別の行を消さない()
        {
            //目印を付ける要求も行番号で指すが、位置で書く 3 つの要求と違って、待った後に同じ要求を送り直す。
            //待っている間に頼んだ行が消されると、目印は、詰まって同じ番号に来た 000033 に付く。次の確かめ (目印の行のキーの見比べ) が止める
            EditDuringQuotaWait(":batchUpdate", () => _h.EditSheet(MockHarness.ProjectsSheet, s => s.Rows.RemoveAt(2)));

            var result = await _h.DeleteAsync("Project", "000032");

            Assert.That(FindException(result.Exception)!.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(result.ExceptionMessage, Does.Contain("were moved while writing").And.Contain("Nothing was written"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000033" }));
            Assert.That(_h.WriteRequests.Any(e => e.Body.Contains("deleteDimension", StringComparison.Ordinal)), Is.False);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 更新の目印を付ける要求が429で待っている間に行が消されても別の行に書かない()
        {
            EditDuringQuotaWait(":batchUpdate", () => _h.EditSheet(MockHarness.ProjectsSheet, s => s.Rows.RemoveAt(2)));

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "保留" });

            Assert.That(FindException(result.Exception)!.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(result.ExceptionMessage, Does.Contain("were moved while writing").And.Contain("Nothing was written"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[3]), Is.EqualTo(new object?[] { "進行中", "完了" }));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        // ---- トークンの取り直し (位置で書く要求は、トークンが切れていた・401 で断られたとき、取り直して送らずに、タブの読み直しからやり直す。
        //      トークンの口で待つのは、その読み出し。429 の待ちと同じく、待った後に、同じ要求をそのまま送らない)

        //取り直しのトークンの要求を 1 回 503 で断り、コネクターが待っている間に、ほかの人がタブを変えた形 (待つ時間は進めない)
        void EditDuringTokenWait(Action edit)
        {
            //1 回目のトークンの要求 (最初の読み出しの前) は通す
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

        //at の要求を受けた時に、コネクターの時計を 2 時間進める (持っているトークンの期限が切れ、次の要求の前にトークンを取り直す)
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

        //at の要求が 401 で断られる (その要求を受けた時に、モックが出したトークンを全部取り消す)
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

        static bool IsCheckRequest(MockRequest request) => request.Path.EndsWith(":batchGetByDataFilter", StringComparison.Ordinal);
        static bool IsUpdateRequest(MockRequest request) => request.Path.EndsWith(":batchUpdateByDataFilter", StringComparison.Ordinal);
        static bool IsDeleteRowRequest(MockRequest request) => request.Body.Contains("deleteDimension", StringComparison.Ordinal);
        static bool IsAppendRequest(MockRequest request) => request.Path.EndsWith(":append", StringComparison.Ordinal);
        static bool IsGridRead(MockRequest request) => request.Method == "GET" && request.Query.ContainsKey("ranges");

        void InsertColumnBeforeName() => _h.EditSheet(MockHarness.ProjectsSheet, s =>
        {
            foreach (var row in s.Rows) row.Insert(1, null);
            s.SetCell(1, 1, MockHarness.Cell("NewColumn"));
        });

        [TestCase(true)]
        [TestCase(false)]
        public async Task 更新の書く要求の前にトークンが切れたら確かめ直してから書く(bool expired)
        {
            //expired: 確かめの後に、トークンの期限が切れた (書く要求は、送らずに戻る)。そうでなければ、書く要求が 401 で断られた
            if (expired) ExpireTokenAt(IsCheckRequest);
            else RevokeTokenAt(IsUpdateRequest);
            //表の定義を先に作っておく (下で数える読み出しに、定義を作る読み出しを混ぜない)
            await _h.Connection.GetTableDefinitionAsync("Projects");
            var before = _h.Mock.Requests.Count;

            AssertSucceeded(await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[2][3], Is.EqualTo("完了"));
            //タブの読み出し・確かめを、もう 1 回行ってから書いている。目印は 1 つを使い回して、外してある
            var requests = _h.Mock.Requests.Skip(before).ToList();
            Assert.That(requests.Count(IsGridRead), Is.EqualTo(2));
            Assert.That(requests.Count(IsCheckRequest), Is.EqualTo(2));
            Assert.That(requests.Count(IsUpdateRequest), Is.EqualTo(expired ? 1 : 2));
            Assert.That(requests.Count(e => e.Body.Contains("createDeveloperMetadata", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(_h.Connection.TokenRequestCount, Is.EqualTo(2));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task 更新がトークンの取り直しで待っている間に列が挿し込まれたら書かない(bool expired)
        {
            //待った後に、確かめ直さずに書く要求を送ると、Status の値が、1 つ左の Owner の列に入る
            if (expired) ExpireTokenAt(IsCheckRequest);
            else RevokeTokenAt(IsUpdateRequest);
            EditDuringTokenWait(InsertColumnBeforeName);

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            Assert.That(result.ExceptionMessage, Does.Contain("header row"));
            //Owner (D 列に動いた) も Status (E 列) も元のまま
            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[2].Skip(3).Take(2), Is.EqualTo(new object?[] { "U01", "進行中" }));
            Assert.That(_h.Mock.Requests.Count(IsUpdateRequest), Is.EqualTo(expired ? 0 : 1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task 削除がトークンの取り直しで待っている間にほかの人が同じ行を消しても別の行を消さない(bool expired)
        {
            //待った後に、同じ要求 (行番号で消す) を送ると、詰まって同じ番号に来た 000033 を消す
            if (expired) ExpireTokenAt(IsCheckRequest);
            else RevokeTokenAt(IsDeleteRowRequest);
            EditDuringTokenWait(() => _h.EditSheet(MockHarness.ProjectsSheet, s => s.Rows.RemoveAt(2)));

            AssertSucceeded(await _h.DeleteAsync("Project", "000032"));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000033" }));
            Assert.That(_h.Mock.Requests.Count(IsDeleteRowRequest), Is.EqualTo(expired ? 0 : 1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 追加がトークンの取り直しで待っている間にタブの名前が入れ替わっても別のタブに足さない()
        {
            //足す要求は、タブを名前で指す。待った後に同じ要求を送ると、元の名前を付けられた別のタブ (102) に行が入る
            RevokeTokenAt(IsAppendRequest);
            EditDuringTokenWait(() =>
            {
                _h.EditSheet(MockHarness.ProjectsSheet, s => s.Title = "Projects_Old");
                _h.EditSheet(MockHarness.RequestsSheet, s => s.Title = "Projects");
            });

            AssertSucceeded(await _h.AddAsync("Project", "000034", FillProject));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000032", "000033", "000034" }));
            Assert.That(_h.Rows(MockHarness.RequestsSheet), Has.Count.EqualTo(3));
        }

        [Test]
        public async Task 足す要求の直前に見出しの上へ空の行が挿し込まれて見出しの行の位置に入ったら結果不明で伝える()
        {
            //制限 (防げない。実測 2026-12-28 の形のモック): タブを読んだ後・足す要求の前に、ほかの人が見出しの上に空の行を挿し込んだ形。
            //足す要求の範囲 (見出しの行の番号 = 1 行目) のセルが空なので、Google は、すぐ下の表を探さずに、1 行目に行を挿し込む (既にある行は、上書きされずに下へずれる)。
            //行は入った後。応答に tableRange が無いことで気づいて、足した行が表の下に無いことを伝える (成功にしない)
            EditAfterCheck(":append", s =>
            {
                s.Rows.Insert(0, new());
                s.RowCount++;
            });

            var result = await _h.AddAsync("Project", "000034", FillProject);

            var e = FindException(result.Exception)!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
            Assert.That(e.Message, Does.Contain("not under the table").And.Contain("row 1").And.Contain("do not delete it"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Select(e => e.ElementAtOrDefault(0)), Is.EqualTo(new object?[] { "000034", null, "ProjectId", "000031", "000032", "000033" }));
            //送り直さない (行が重なる)
            Assert.That(_h.Mock.Requests.Count(IsAppendRequest), Is.EqualTo(1));
            //この後の読み出しは、見出しが定義と違うというエラーで止まる (足した行を見出しとして、黙って読まない)
            var read = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(read.Message, Does.Contain("header row"));
        }

        [Test]
        public async Task 足す要求の直前に見出しの上へ題の行と空の行が挿し込まれると気づけずに題のすぐ下に入る()
        {
            //制限 (防げず、気づけない。実測 2026-12-28 の形のモック): 範囲 (1 行目) に題の文字があるので、Google は、題のセルを表と見なして、そのすぐ下に行を挿し込む。
            //応答に tableRange があるので、表の下に入ったときと見分けられず、成功になる。足した行は、見出しより上に入る
            EditAfterCheck(":append", s =>
            {
                s.Rows.Insert(0, new());
                s.Rows.Insert(0, new() { MockHarness.Cell("案件の台帳") });
                s.RowCount += 2;
            });

            AssertSucceeded(await _h.AddAsync("Project", "000034", FillProject));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Select(e => e.ElementAtOrDefault(0)), Is.EqualTo(new object?[] { "案件の台帳", "000034", null, "ProjectId", "000031", "000032", "000033" }));
            //この後の読み出しは、見出しのエラーで止まる
            var read = FindException(Assert.CatchAsync(() => _h.ListAsync("Project", null)))!;
            Assert.That(read.Message, Does.Contain("header row"));
        }

        [Test]
        public async Task トークンの寿命が5分より短くても更新できる()
        {
            //ふつうの要求は、期限の 5 分前でトークンを取り直すので、寿命が 5 分以下のトークンは、要求のたびに取り直す。
            //位置で書く要求が、同じ見方で「期限切れなら送らずに戻る」と、取ったばかりのトークンでも送れず、書き込みがいつも通らない (本当の期限で見る)
            _h.Mock.TokenLifetimeSeconds = 200;

            AssertSucceeded(await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));

            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[2][3], Is.EqualTo("完了"));
            Assert.That(_h.Mock.Requests.Count(IsUpdateRequest), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 足す要求が401で断られ続けたら4回で打ち切ってエラー()
        {
            //401 のたびに、タブの読み直しからやり直す。回数は、429 のやり直しと同じ上限
            _h.Mock.BeforeHandle = (request, mock) =>
            {
                if (IsAppendRequest(request)) mock.RevokeTokens();
            };

            var result = await _h.AddAsync("Project", "000034", FillProject);

            Assert.That(FindException(result.Exception)!.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Authentication));
            Assert.That(result.ExceptionMessage, Does.Contain("401"));
            Assert.That(_h.Mock.Requests.Count(IsAppendRequest), Is.EqualTo(4));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet), Has.Count.EqualTo(4));
        }

        [Test]
        public async Task 更新の目印を付ける要求が401で断られて取り直しを待つ間に行が消されても別の行に書かない()
        {
            //目印を付ける要求は、401 の後も、同じ要求 (行番号) を送り直す (429 のときと同じ)。目印は別の行に付くが、次の確かめ (キーの見比べ) で止まる
            RevokeTokenAt(request => request.Body.Contains("createDeveloperMetadata", StringComparison.Ordinal));
            EditDuringTokenWait(() => _h.EditSheet(MockHarness.ProjectsSheet, s => s.Rows.RemoveAt(2)));

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "保留" });

            Assert.That(FindException(result.Exception)!.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(result.ExceptionMessage, Does.Contain("were moved while writing").And.Contain("Nothing was written"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[3]), Is.EqualTo(new object?[] { "進行中", "完了" }));
            Assert.That(_h.WriteRequests, Is.Empty);
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public async Task 読み出しが一分ごとの割り当てに当たったら長めに待って読む()
        {
            //モックの 429 (文言も Retry-After も仕込まない) は、実物の Sheets API の割り当ての形
            _h.Mock.AddFault(new MockFault { Method = "GET", PathContains = "/v4/spreadsheets/", Status = 429 });

            var items = await _h.ListAsync("Project", null);

            Assert.That(items, Has.Count.EqualTo(3));
            Assert.That(_h.Delays, Has.Count.EqualTo(1));
            Assert.That(_h.Delays[0].TotalSeconds, Is.GreaterThanOrEqualTo(4).And.LessThan(5));
        }

        [Test]
        public async Task 書き込みが一分ごとの割り当てに当たり続けたら何も書かずに案内つきで伝える()
        {
            //更新の初めの書き込み (目印を付ける要求) が断られ続ける
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429, Count = 4 });

            var result = await _h.UpdateAsync("Project", "000032", d => d.Fields["Status"] = new TextFieldData { Value = "完了" });

            Assert.That(result.ExceptionMessage, Does.Contain("Quota exceeded for quota metric 'Write requests'").And.Contain("A per-minute quota of the Google API was exceeded")
                .And.Contain("This request was not processed.").And.Contain("Wait about a minute and try again"));
            Assert.That(_h.Delays.Select(e => (int)e.TotalSeconds), Is.EqualTo(new[] { 4, 8, 16 }));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet)[2][3], Is.EqualTo("進行中"));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
        }

        [Test]
        public void 大きすぎて倍精度と往復できない数は書かない()
        {
            var column = new SheetsColumnDefinition { Name = "Amount", Type = SheetsColumnType.Number };
            foreach (var value in new[] { decimal.MaxValue, decimal.MinValue })
            {
                var e = Assert.Throws<GoogleWorkspaceException>(() => SheetsValues.ToCell("Projects", column, value))!;
                Assert.That(e.Message, Does.Contain("cannot be stored exactly").And.Contain("Amount"));
            }
        }

        static ConnectorColumnValue ColumnValue(string name, object? value) => new() { ColumnName = name, Value = value };

        [Test]
        public void 日付のキーは時刻を落として重なりを確かめる()
        {
            //2 行目の DueDate は 2026-12-20 (46376)
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString("Projects:101:DueDate"));
            var noon = new DateTime(2026, 12, 20, 12, 0, 0);

            var insert = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connector.InsertAsync(new() { TableName = "Projects", KeyColumnNames = ["DueDate"], Values = [ColumnValue("DueDate", noon)] }))!;
            var update = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connector.UpdateAsync(new() { TableName = "Projects", Key = [ColumnValue("DueDate", new DateOnly(2027, 1, 10))], Values = [ColumnValue("DueDate", noon)] }))!;

            Assert.That(insert.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(update.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(_h.WriteRequests, Is.Empty);
        }

        [Test]
        public async Task 日時のキーはミリ秒までにして重なりを確かめ書いた値を返す()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                for (var row = 2; row <= 4; row++) s.SetCell(row, 5, MockHarness.Cell(new System.Text.Json.Nodes.JsonObject { ["value"] = 46376.5m + row, ["format"] = "DATE_TIME" }));
            });
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString("Projects:101:DueDate"));
            var existing = new DateTime(2026, 12, 22, 12, 0, 0);

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connector.InsertAsync(new() { TableName = "Projects", KeyColumnNames = ["DueDate"], Values = [ColumnValue("DueDate", existing.AddTicks(1234))] }))!;
            var added = await connector.InsertAsync(new() { TableName = "Projects", KeyColumnNames = ["DueDate"], Values = [ColumnValue("DueDate", existing.AddHours(1).AddTicks(1234))] });

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Conflict));
            Assert.That(added.KeyValues, Is.EqualTo(new object[] { existing.AddHours(1) }));
        }

        [Test]
        public async Task 倍精度で表せない数は書かない()
        {
            var result = await _h.UpdateAsync("Project", "000031", d => d.Fields["Amount"] = new NumberFieldData { Value = 1234567890.123456789m });

            Assert.That(result.ExceptionMessage, Does.Contain("cannot be stored exactly"));
            Assert.That(_h.WriteRequests, Is.Empty);
        }

        //目印の行が無いのは、行が消されたときだけではない。目印の掃除 (キーで指す deleteDeveloperMetadata) を、ほかの人が同じときに行うと、行は残って目印だけが無くなる
        [Test]
        public async Task 削除の途中で目印だけが外されたら消さずにConflictで伝える()
        {
            EditAfterCheck(":batchGetByDataFilter", _ => _h.Mock.ClearDeveloperMetadata(MockHarness.SpreadsheetId));

            var result = await _h.DeleteAsync("Project", "000032");

            Assert.That(result.ExceptionMessage, Does.Contain("row marker").And.Contain("Nothing was deleted"));
            Assert.That(_h.Rows(MockHarness.ProjectsSheet).Skip(1).Select(e => e[0]), Is.EqualTo(new object?[] { "000031", "000032", "000033" }));
            Assert.That(_h.WriteRequests, Is.Empty);
        }

        //書く要求が割り当てで断られ続けた後の、目印を外す要求は、同じ割り当てに掛かっても待たない (エラーを返すまでの時間と、錠を持つ時間が倍にならない)
        [Test]
        public async Task 削除が割り当てで断られ続けた後の目印を外す要求は待たずに1回だけ送る()
        {
            //最初の batchUpdate は目印を付ける要求。消す要求の 4 回と、目印を外す要求を断る
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429, Skip = 1, Count = 9 });

            var result = await _h.DeleteAsync("Project", "000032");

            Assert.That(result.ExceptionMessage, Does.Contain("A per-minute quota of the Google API was exceeded"));
            Assert.That(_h.Delays.Select(e => (int)e.TotalSeconds), Is.EqualTo(new[] { 4, 8, 16 }));
            Assert.That(_h.MarkerRequests.Count(e => e.Body.Contains("deleteDeveloperMetadata", StringComparison.Ordinal) && !e.Body.Contains("deleteDimension", StringComparison.Ordinal)), Is.EqualTo(1));
            Assert.That(_h.MarkerCount, Is.EqualTo(1));

            //残った目印は、次の書き込みの、目印を付ける要求と一緒に外す (溜めない。要求は増えない)
            _h.Mock.ClearFaults();
            var before = _h.MarkerRequests.Count;
            AssertSucceeded(await _h.UpdateAsync("Project", "000031", d => d.Fields["Status"] = new TextFieldData { Value = "完了" }));
            Assert.That(_h.MarkerCount, Is.EqualTo(0));
            var create = _h.MarkerRequests.Skip(before).First();
            Assert.That(create.Body, Does.Contain("deleteDeveloperMetadata").And.Contain("createDeveloperMetadata"));
            //目印の要求は、ふだんの更新と同じ 3 つ (付ける・確かめる・外す)
            Assert.That(_h.MarkerRequests.Count - before, Is.EqualTo(3));
        }
    }
}
