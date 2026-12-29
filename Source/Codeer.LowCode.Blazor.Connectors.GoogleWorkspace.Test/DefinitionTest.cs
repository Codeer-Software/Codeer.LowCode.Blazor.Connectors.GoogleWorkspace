using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DataIO.Db.Definition;
using Codeer.LowCode.Blazor.Repository.Match;
using System.Text;
using System.Text.Json.Nodes;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>見出しとセルからの表の定義 (列の型の推定) と、メタ情報のファイル (書き出し・手で直した型を残す・読み込み)。</summary>
    public class DefinitionTest
    {
        MockHarness _h = null!;
        string _project = null!;

        [SetUp]
        public async Task SetUp()
        {
            _h = await MockHarness.StartAsync();
            _project = Path.Combine(Path.GetTempPath(), "clb-gs-project-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_project);
        }

        [TearDown]
        public async Task TearDown()
        {
            await _h.DisposeAsync();
            Directory.Delete(_project, true);
        }

        static Dictionary<string, (string Type, string Raw)> Columns(DbTableDefinition table)
            => table.Columns.ToDictionary(e => e.Name, e => (e.NetTypeFullName, e.RawDbTypeName));

        string MetadataPath => Path.Combine(_project, "ServerFiles", "googlesheets.GS.metadata.json");

        [Test]
        public async Task 見出しが列名で型はセルの値と書式から推定する()
        {
            var table = (await _h.Connector.GetTableDefinitionAsync("Projects"))!;

            Assert.That(table.Name, Is.EqualTo("Projects"));
            Assert.That(table.Columns.Select(e => e.Name), Is.EqualTo(new[] { "ProjectId", "Name", "Owner", "Status", "Amount", "DueDate" }));
            var columns = Columns(table);
            Assert.That(columns["ProjectId"], Is.EqualTo(("System.String", "sheets_text")));
            Assert.That(columns["Amount"], Is.EqualTo(("System.Decimal", "sheets_number")));
            Assert.That(columns["DueDate"], Is.EqualTo(("System.DateOnly", "sheets_date")));
            Assert.That(table.Columns.All(e => e.IsNullable && !e.IsUtcInstant), Is.True);
        }

        [Test]
        public async Task 日時と真偽と混在と空の列()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(1, 6, MockHarness.Cell("At"));
                s.SetCell(1, 7, MockHarness.Cell("Done"));
                s.SetCell(1, 8, MockHarness.Cell("Mixed"));
                s.SetCell(1, 9, MockHarness.Cell("Blank"));
                s.SetCell(2, 6, MockHarness.Cell(new JsonObject { ["value"] = 46376.5, ["format"] = "DATE_TIME" }));
                s.SetCell(2, 7, MockHarness.Cell(true));
                s.SetCell(2, 8, MockHarness.Cell(1));
                s.SetCell(3, 8, MockHarness.Cell("a"));
            });

            var columns = Columns((await _h.Connector.GetTableDefinitionAsync("Projects"))!);

            Assert.That(columns["At"].Type, Is.EqualTo("System.DateTime"));
            Assert.That(columns["Done"].Type, Is.EqualTo("System.Boolean"));
            Assert.That(columns["Mixed"].Type, Is.EqualTo("System.String"));
            Assert.That(columns["Blank"].Type, Is.EqualTo("System.String"));

        }

        [Test]
        public async Task 日付の書式の列に時刻のある値や日時の書式が混ざると日時と推定する()
        {
            //日付と推定すると、時刻のある値の行が読めない。型の混ざった列として文字にすると、値がシリアル値の数で出る
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(1, 6, MockHarness.Cell("Timed"));
                s.SetCell(1, 7, MockHarness.Cell("Both"));
                s.SetCell(1, 8, MockHarness.Cell("DateAndText"));
                s.SetCell(2, 6, MockHarness.Cell(new JsonObject { ["value"] = 46376, ["format"] = "DATE" }));
                s.SetCell(3, 6, MockHarness.Cell(new JsonObject { ["value"] = 46377.5, ["format"] = "DATE" }));
                s.SetCell(2, 7, MockHarness.Cell(new JsonObject { ["value"] = 46376, ["format"] = "DATE" }));
                s.SetCell(3, 7, MockHarness.Cell(new JsonObject { ["value"] = 46377.25, ["format"] = "DATE_TIME" }));
                s.SetCell(2, 8, MockHarness.Cell(new JsonObject { ["value"] = 46376, ["format"] = "DATE" }));
                s.SetCell(3, 8, MockHarness.Cell("未定"));
            });

            var columns = Columns((await _h.Connector.GetTableDefinitionAsync("Projects"))!);

            Assert.That(columns["Timed"], Is.EqualTo(("System.DateTime", "sheets_datetime")));
            Assert.That(columns["Both"], Is.EqualTo(("System.DateTime", "sheets_datetime")));
            Assert.That(columns["DateAndText"].Type, Is.EqualTo("System.String"));
            Assert.That(columns["DueDate"], Is.EqualTo(("System.DateOnly", "sheets_date")));
            //その定義で、タブが読める
            Assert.That(await _h.ListAsync("Project", null), Is.Not.Empty);
        }

        [Test]
        public async Task 書式だけのセルが続くタブでも型を推定でき行の数に数えない()
        {
            //実物は、fields に書式があると、値が無く書式だけのセルも返す (列全体に書式を付けたタブは、値の無い行も返る。2026-12-17 の実測)
            await using var h = await MockHarness.StartAsync(extra: [("MaxRows", "3")], editMock: m => m.EditSheet(MockHarness.SpreadsheetId, MockHarness.ProjectsSheet, s =>
            {
                for (var r = 5; r <= 30; r++) s.SetCell(r, 5, MockHarness.Cell(new JsonObject { ["format"] = "DATE" }));
            }));

            var columns = Columns((await h.Connector.GetTableDefinitionAsync("Projects"))!);

            Assert.That(columns["DueDate"], Is.EqualTo(("System.DateOnly", "sheets_date")));
            Assert.That(await h.ListAsync("Project", null), Has.Count.EqualTo(3));
        }

        [Test]
        public async Task キーの無い表は行番号の列を足す()
        {
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString(sheets: "Requests:102"));

            var table = (await connector.GetTableDefinitionAsync("Requests"))!;
            Assert.That(table.Columns.Last().Name, Is.EqualTo("__row"));
            Assert.That(Columns(table)["__row"], Is.EqualTo(("System.Decimal", "sheets_row")));
        }

        [TestCase("", "is empty")]
        [TestCase("A/B", "/")]
        [TestCase(" Name", "spaces")]
        [TestCase("__row", "__row")]
        public void 使えない見出しはエラーで理由を言う(string header, string reason)
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(1, 1, MockHarness.Cell(header));
                //空の見出しは右に見出しがあるときだけ問題になる (Name は 2 列目)
            });

            var e = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(e.Message, Does.Contain("column B").And.Contain(reason));
        }

        [Test]
        public void 重なる見出しはエラー()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 2, MockHarness.Cell("Name")));

            var e = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(e.Message, Does.Contain("'Name' appears more than once"));
        }

        [Test]
        public void 見出しのセルがエラーならそのセルを示す()
        {
            //実物: 許可の前の IMPORTRANGE を見出しの行に置いたタブ (2026-12-21 の実測。直す前は「no header row」)
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 2, MockHarness.Cell(new JsonObject { ["error"] = "#REF!", ["formula"] = "=IMPORTRANGE(\"x\",\"A1\")" })));

            var e = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("header cell of column C (row 1)").And.Contain("#REF!").And.Not.Contain("no header row"));
        }

        [Test]
        public void 見出しが先頭のエラーのセルだけでも見出しが無いとは言わない()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(1, 0, MockHarness.Cell(new JsonObject { ["error"] = "#REF!", ["formula"] = "=IMPORTRANGE(\"x\",\"A1\")" }));
                for (var c = 1; c < 8; c++) s.SetCell(1, c, null);
            });

            var e = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(e.Message, Does.Contain("header cell of column A (row 1)").And.Contain("#REF!").And.Not.Contain("no header row"));
        }

        [Test]
        public void 見出しの最後のセルがエラーならその列を黙って落とさない()
        {
            //見出しのすぐ右に続くエラーのセルは、見出しの最後の列がエラーになったもの (直す前は、例外にならずに、その列の無い表ができた)
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 5, MockHarness.Cell(new JsonObject { ["error"] = "#REF!", ["formula"] = "=IMPORTRANGE(\"x\",\"A1\")" })));

            var e = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("header cell of column F (row 1)").And.Contain("#REF!"));
        }

        [Test]
        public async Task 空のセルを挟んだ右のエラーのセルは見ない()
        {
            var before = (await _h.Connector.GetTableDefinitionAsync("Projects"))!;
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, before.Columns.Count + 1, MockHarness.Cell(new JsonObject { ["error"] = "#N/A", ["formula"] = "=NA()" })));

            var after = await _h.Connector.GetTableDefinitionAsync("Projects");
            Assert.That(after!.Columns.Select(e => e.Name), Is.EqualTo(before.Columns.Select(e => e.Name)));
        }

        [Test]
        public void キーの列が見出しに無ければエラー()
        {
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString(sheets: "Projects:101:Code"));

            var e = FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.NotFound));
            Assert.That(e.Message, Does.Contain("'Code'").And.Contain("Check Sheets of the connection string"));
        }

        [Test]
        public async Task 配列数式が流し込んだ列と見出しが数式の列は読み取り専用()
        {
            //実物では、配列数式の起点のセルだけに数式の印があり、流し込み先は値だけで入力が無い (2026-12-18 の実測。モックも同じ)
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                //G: 起点がデータの 1 行目 / H: 起点が見出しの行 / I: 見出しが数式でデータがまだ無い / J: ほかの列から横に流し込まれた値だけ / K: ふつうの値
                s.SetCell(1, 6, MockHarness.Cell("InData"));
                s.SetCell(2, 6, MockHarness.Cell(new JsonObject { ["formula"] = "=ARRAYFORMULA(E2:E*2)", ["value"] = 30000m }));
                s.SetCell(3, 6, MockHarness.Cell(new JsonObject { ["spill"] = 0m }));
                s.SetCell(1, 7, MockHarness.Cell(new JsonObject { ["formula"] = "={\"InHeader\";ARRAYFORMULA(E2:E*3)}", ["value"] = "InHeader" }));
                s.SetCell(2, 7, MockHarness.Cell(new JsonObject { ["spill"] = 45000m }));
                s.SetCell(1, 8, MockHarness.Cell(new JsonObject { ["formula"] = "={\"NoData\";ARRAYFORMULA(IF(A2:A=\"\",,1))}", ["value"] = "NoData" }));
                s.SetCell(1, 9, MockHarness.Cell("Sideways"));
                s.SetCell(2, 9, MockHarness.Cell(new JsonObject { ["spill"] = "x" }));
                s.SetCell(1, 10, MockHarness.Cell("Plain"));
                s.SetCell(2, 10, MockHarness.Cell(1m));
            });

            var definition = await _h.Connector.GetDefinitionAsync("Projects");

            Assert.That(definition.SheetColumns.Where(e => e.IsReadOnly).Select(e => e.Name), Is.EqualTo(new[] { "InData", "InHeader", "NoData", "Sideways" }));
        }

        [Test]
        public void 数式の列はキーにできない()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 0, MockHarness.Cell(new JsonObject { ["formula"] = "=\"000031\"", ["value"] = "000031" })));

            var e = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(e.Message, Does.Contain("formula"));
        }

        //ファイルの読み書きの失敗は、.NET の例外のままでなく、コネクターの例外にする (デザイナのデザインチェックと道具は、この型だけを受ける)
        [Test]
        public async Task ほかのプログラムが開いているメタ情報のファイルは読めないと伝える()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));

            using (new FileStream(MetadataPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var e = Assert.Throws<GoogleWorkspaceException>(() => GoogleSheetsMetadataFile.FromProject(_project).FindFieldProblems("GS", []))!;
                Assert.That(e.Message, Does.Contain("googlesheets.GS.metadata.json").And.Contain("could not be read").And.Not.Contain(_project).And.Not.Contain("App.zip"));
                Assert.That(e.InnerException, Is.InstanceOf<IOException>());

                Assert.That(Assert.ThrowsAsync<GoogleWorkspaceException>(() => connector.GetTableDefinitionAsync("Projects"))!.Message, Does.Contain("could not be read"));
                Assert.That(Assert.ThrowsAsync<GoogleWorkspaceException>(() => GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project))!.Message, Does.Contain("could not be read"));
            }

            //閉じた後は、読み直す
            Assert.That((await connector.GetTableDefinitionAsync("Projects"))!.Columns, Has.Count.EqualTo(6));
        }

        [Test]
        public async Task 読み取り専用のメタ情報のファイルは書けないと伝える()
        {
            //Windows 以外では、読み取り専用のファイルも置き換えられる (置き換えは、フォルダーの権限だけを見る) ので、失敗を起こせない
            if (!OperatingSystem.IsWindows()) Assert.Ignore("読み取り専用のファイルへの書き込みが失敗するのは、Windows だけです。");
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var before = File.ReadAllBytes(MetadataPath);
            File.SetAttributes(MetadataPath, FileAttributes.ReadOnly);
            try
            {
                var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project))!;

                Assert.That(e.Message, Does.Contain("googlesheets.GS.metadata.json").And.Contain("could not be written").And.Not.Contain(_project));
                Assert.That(e.InnerException, Is.Not.Null);
                Assert.That(File.ReadAllBytes(MetadataPath), Is.EqualTo(before));
            }
            finally
            {
                File.SetAttributes(MetadataPath, FileAttributes.Normal);
            }
        }

        //App.zip をコピーで差し替えている途中の要求は、書きかけの zip を読む
        [Test]
        public void 書きかけのAppZipは読めないと伝える()
        {
            File.WriteAllBytes(Path.Combine(_project, "App.zip"), [0x50, 0x4B, 0x03, 0x04, 0, 0, 0, 0]);
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromDeployedDesign(_project));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connector.GetTableDefinitionAsync("Projects"))!;

            Assert.That(e.Message, Does.Contain("could not be read from App.zip").And.Contain("deploy the design again").And.Not.Contain(_project));
            Assert.That(e.InnerException, Is.InstanceOf<InvalidDataException>());
        }

        [Test]
        public async Task メタ情報のファイルを書き出して読む()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);

            var json = JsonNode.Parse(File.ReadAllText(MetadataPath, Encoding.UTF8))!;
            var tables = json["Tables"]!.AsArray();
            Assert.That(tables.Select(e => e!["Name"]!.GetValue<string>()), Is.EqualTo(new[] { "Projects", "Requests" }));
            var projects = tables[0]!;
            Assert.That(projects["SheetId"]!.GetValue<int>(), Is.EqualTo(101));
            Assert.That(projects["Title"]!.GetValue<string>(), Is.EqualTo("Projects"));
            Assert.That(projects["Key"]!.GetValue<string>(), Is.EqualTo("ProjectId"));
            Assert.That(projects["Columns"]!.AsArray().Select(e => e!["Type"]!.GetValue<string>()), Is.EqualTo(new[] { "String", "String", "String", "String", "Number", "Date" }));
            //行番号の列はファイルに書かない
            Assert.That(File.ReadAllText(MetadataPath), Does.Not.Contain("__row"));

            //ファイルはデザインと一緒に配られるので、接続の情報 (スプレッドシートの ID・メールアドレス・鍵) は書かない
            Assert.That(json.AsObject().Select(e => e.Key), Is.EqualTo(new[] { "Tables" }));
            Assert.That(tables.SelectMany(e => e!.AsObject().Select(x => x.Key)).Distinct(), Is.EqualTo(new[] { "Name", "SheetId", "Title", "Key", "Columns" }));
            Assert.That(File.ReadAllText(MetadataPath), Does.Not.Contain(MockHarness.SpreadsheetId).And.Not.Contain(TestKeys.Email).And.Not.Contain("PRIVATE KEY"));

            //ファイルを使うコネクターは、表の定義のためにスプレッドシートを読まない
            var (connector, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            _h.Mock.ClearRequests();
            var table = (await connector.GetTableDefinitionAsync("Projects"))!;
            Assert.That(Columns(table)["DueDate"].Type, Is.EqualTo("System.DateOnly"));
            Assert.That(_h.Mock.Requests, Is.Empty);
            Assert.That(await MockHarness.ListAsync(io, "Project", null), Has.Count.EqualTo(3));
        }

        //セルの数は decimal で書く (MockCell は、コードで作った int の JSON の値を読めずに、空のセルにする)
        static string Describe(GoogleSheetsColumnChange e)
            => $"{e.Table}.{e.Column}" + (e.IsTypeChanged ? $" {e.PreviousType}->{e.Type}" : string.Empty) + (e.IsReadOnlyChanged ? (e.IsReadOnly ? " +RO" : " -RO") : string.Empty);

        [Test]
        public async Task メタ情報の更新は初めての更新と変わりの無い更新では変わった列を返さない()
        {
            var first = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            Assert.That(first.DataSourceName, Is.EqualTo("GS"));
            Assert.That(first.ChangedColumns, Is.Empty, "前のファイルが無ければ、比べる相手が無い");
            //型のそろった列 (文字だけの列も) は、文字にした列の知らせに入らない
            Assert.That(first.TypeNotes, Is.Empty);

            var second = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            Assert.That(second.ChangedColumns, Is.Empty);
            Assert.That(second.TypeNotes, Is.Empty);
        }

        static string Describe(GoogleSheetsTypeNote e)
            => $"{e.Table}.{e.Column} " + (e.Kind == GoogleSheetsTypeNoteKind.NoValues ? "NoValues" : $"{e.MajorType}/{e.OddType}@{e.OddRow}");

        [Test]
        public async Task メタ情報の更新は初めての更新でも型の混ざった列の食い違うセルの行と値の無い列を返す()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                //数値の列の 4 行目に文字・日付の列の 2 行目に文字 (多い方は日付)・見出しだけの列
                s.SetCell(4, 4, MockHarness.Cell("未定"));
                s.SetCell(2, 5, MockHarness.Cell("来月"));
                s.SetCell(1, 6, MockHarness.Cell("Memo"));
            });

            var result = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);

            Assert.That(result.ChangedColumns, Is.Empty);
            Assert.That(result.TypeNotes.Select(Describe), Is.EqualTo(new[] { "Projects.Amount Number/String@4", "Projects.DueDate Date/String@2", "Projects.Memo NoValues" }));
            var amount = result.TypeNotes[0];
            Assert.That((amount.Kind, amount.Table, amount.Column, amount.MajorType, amount.OddType, amount.OddRow),
                Is.EqualTo((GoogleSheetsTypeNoteKind.MixedTypes, "Projects", "Amount", (SheetsColumnType?)SheetsColumnType.Number, (SheetsColumnType?)SheetsColumnType.String, (int?)4)));
            Assert.That((result.TypeNotes[2].MajorType, result.TypeNotes[2].OddType, result.TypeNotes[2].OddRow), Is.EqualTo(((SheetsColumnType?)null, (SheetsColumnType?)null, (int?)null)));

            //変わっていなくても、更新のたびに返す
            Assert.That((await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project)).TypeNotes, Has.Count.EqualTo(3));

            //文字の列として使うと決めた列 (KeepType) は、返さない
            var json = JsonNode.Parse(File.ReadAllText(MetadataPath))!;
            foreach (var column in json["Tables"]![0]!["Columns"]!.AsArray().Where(e => e!["Name"]!.GetValue<string>() is "Amount" or "Memo")) column!["KeepType"] = true;
            File.WriteAllText(MetadataPath, json.ToJsonString());
            Assert.That((await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project)).TypeNotes.Select(Describe), Is.EqualTo(new[] { "Projects.DueDate Date/String@2" }));
        }

        [Test]
        public async Task メタ情報の更新の型の混ざった列の知らせは日付と日時を1つの型として数え表の名前の順に並べる()
        {
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                //日付の列に日時が 1 つ (日時の列になる。文字にならないので、知らせない)
                s.SetCell(3, 5, MockHarness.Cell(new JsonObject { ["value"] = 46397.5m, ["format"] = "DATE_TIME" }));
                //文字の列の 3 行目に数 (多い方は文字)
                s.SetCell(3, 3, MockHarness.Cell(new JsonObject { ["value"] = 1m }));
            });
            //数値の列に、日付と日時が 1 つずつ (多い方は数値でなく、日付と日時を合わせた 2 つ。食い違うのは、数値の最初のセル)
            _h.EditSheet(MockHarness.RequestsSheet, s =>
            {
                s.SetCell(2, 4, MockHarness.Cell(new JsonObject { ["value"] = 46357m, ["format"] = "DATE" }));
                s.SetCell(3, 4, MockHarness.Cell(new JsonObject { ["value"] = 46361.25m, ["format"] = "DATE_TIME" }));
                s.SetCell(4, 0, MockHarness.Cell("demo-op-0003"));
                s.SetCell(4, 4, MockHarness.Cell(new JsonObject { ["value"] = 100m }));
            });
            //接続文字列の表の順は Requests が先
            var connection = _h.CreateConnection(MockHarness.ConnectionString(sheets: "Requests:102:OperationId,Projects:101:ProjectId"));

            var result = await GoogleSheetsMetadataFile.UpdateAsync(connection, _project);

            Assert.That(result.TypeNotes.Select(Describe), Is.EqualTo(new[] { "Projects.Status String/Number@3", "Requests.Amount DateTime/Number@4" }));
            var due = JsonNode.Parse(File.ReadAllText(MetadataPath))!["Tables"]![0]!["Columns"]!.AsArray().Single(e => e!["Name"]!.GetValue<string>() == "DueDate")!;
            Assert.That(due["Type"]!.GetValue<string>(), Is.EqualTo("DateTime"));
        }

        [Test]
        public async Task メタ情報の更新は型の違う値が1つ混ざって文字に変わった列を返す()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            //数値の列に文字が 1 つ・日付の列に文字が 1 つ
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(3, 4, MockHarness.Cell("未定"));
                s.SetCell(4, 5, MockHarness.Cell("来月"));
            });

            var result = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);

            Assert.That(result.ChangedColumns.Select(Describe), Is.EqualTo(new[] { "Projects.Amount Number->String", "Projects.DueDate Date->String" }));
            Assert.That(result.TypeNotes.Select(Describe), Is.EqualTo(new[] { "Projects.Amount Number/String@3", "Projects.DueDate Date/String@4" }));
            var amount = result.ChangedColumns[0];
            Assert.That((amount.Table, amount.Column, amount.PreviousType, amount.Type, amount.WasReadOnly, amount.IsReadOnly, amount.IsTypeChanged, amount.IsReadOnlyChanged),
                Is.EqualTo(("Projects", "Amount", SheetsColumnType.Number, SheetsColumnType.String, false, false, true, false)));
            //ファイルは、変わった後の定義で書いてある
            var columns = JsonNode.Parse(File.ReadAllText(MetadataPath))!["Tables"]![0]!["Columns"]!.AsArray();
            Assert.That(columns.Select(e => e!["Type"]!.GetValue<string>()), Is.EqualTo(new[] { "String", "String", "String", "String", "String", "String" }));

            //同じ中身でもう一度更新すると、変わった列は無い (変わったことを知らせるのは、変わった更新の 1 回だけ。型の混ざった列は、直すまで返す)
            var again = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            Assert.That(again.ChangedColumns, Is.Empty);
            Assert.That(again.TypeNotes, Has.Count.EqualTo(2));

            //値を直して更新すると、戻ったことも返す
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(3, 4, MockHarness.Cell(new JsonObject { ["value"] = 100m }));
                s.SetCell(4, 5, MockHarness.Cell(new JsonObject { ["value"] = 46356m, ["format"] = "DATE" }));
            });
            var fixedResult = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            Assert.That(fixedResult.ChangedColumns.Select(Describe), Is.EqualTo(new[] { "Projects.Amount String->Number", "Projects.DueDate String->Date" }));
            Assert.That(fixedResult.TypeNotes, Is.Empty);
        }

        [Test]
        public async Task メタ情報の更新は数式が1つ入って読み取り専用に変わった列を返す()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 4, MockHarness.Cell(new JsonObject { ["formula"] = "=10000+5000", ["value"] = 15000m })));

            var result = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);

            Assert.That(result.ChangedColumns.Select(Describe), Is.EqualTo(new[] { "Projects.Amount +RO" }));
            Assert.That(result.TypeNotes, Is.Empty, "読み取り専用になっただけの列は、文字にした列に入らない");
            Assert.That((result.ChangedColumns[0].PreviousType, result.ChangedColumns[0].Type, result.ChangedColumns[0].IsTypeChanged), Is.EqualTo((SheetsColumnType.Number, SheetsColumnType.Number, false)));

            //数式を値に戻すと、読み取り専用でなくなったことを返す
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(2, 4, MockHarness.Cell(new JsonObject { ["value"] = 15000m })));
            Assert.That((await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project)).ChangedColumns.Select(Describe), Is.EqualTo(new[] { "Projects.Amount -RO" }));
        }

        [Test]
        public async Task メタ情報の更新は足された列と前のファイルに無い表を変わった列に入れない()
        {
            //前のファイルは Projects だけ
            await GoogleSheetsMetadataFile.UpdateAsync(_h.CreateConnection(MockHarness.ConnectionString(sheets: "Projects:101:ProjectId")), _project);
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 6, MockHarness.Cell("Memo")));

            var result = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);

            Assert.That(result.ChangedColumns, Is.Empty);
            //足された列は、値が無ければ、文字にした列として返る
            Assert.That(result.TypeNotes.Select(Describe), Is.EqualTo(new[] { "Projects.Memo NoValues" }));
            var tables = JsonNode.Parse(File.ReadAllText(MetadataPath))!["Tables"]!.AsArray();
            Assert.That(tables.Select(e => e!["Name"]!.GetValue<string>()), Is.EqualTo(new[] { "Projects", "Requests" }));
            Assert.That(tables[0]!["Columns"]!.AsArray().Select(e => e!["Name"]!.GetValue<string>()), Does.Contain("Memo"));
        }

        [Test]
        public async Task 表が1つも無い設定ではメタ情報のファイルを置き換えない()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var original = File.ReadAllBytes(MetadataPath);
            Assert.That(JsonNode.Parse(original)!["Tables"]!.AsArray(), Is.Not.Empty);

            //Sheets に表が無い接続文字列は、接続を作るときに断る (メタ情報の更新まで進まない)
            var e = Assert.Throws<GoogleWorkspaceException>(() => _h.CreateConnection(MockHarness.ConnectionString(sheets: ",,")))!;
            Assert.That(e.Message, Does.Contain("Sheets is required"));

            //作った後の接続の設定から表を全部外しても、更新は、前のファイルを空の一覧で置き換えない
            var connection = _h.CreateConnection(MockHarness.ConnectionString());
            connection.Settings.Sheets.Clear();
            var update = Assert.ThrowsAsync<GoogleWorkspaceException>(() => GoogleSheetsMetadataFile.UpdateAsync(connection, _project))!;
            Assert.That(update.Message, Does.Contain("was not updated").And.Contain("no table"));
            Assert.That(File.ReadAllBytes(MetadataPath), Is.EqualTo(original));
        }

        [Test]
        public async Task 手で直した型はKeepTypeで残る()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var json = JsonNode.Parse(File.ReadAllText(MetadataPath))!;
            var amount = json["Tables"]![0]!["Columns"]!.AsArray().Single(e => e!["Name"]!.GetValue<string>() == "Amount")!;
            amount["Type"] = "String";
            amount["KeepType"] = true;
            var due = json["Tables"]![0]!["Columns"]!.AsArray().Single(e => e!["Name"]!.GetValue<string>() == "DueDate")!;
            due["Type"] = "String";
            File.WriteAllText(MetadataPath, json.ToJsonString());

            var result = await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);

            //KeepType の列は型が変わらないので、変わった列に入らない。KeepType を書かずに直した列は、推定に戻ったことが分かる
            Assert.That(result.ChangedColumns.Select(Describe), Is.EqualTo(new[] { "Projects.DueDate String->Date" }));

            var updated = JsonNode.Parse(File.ReadAllText(MetadataPath))!["Tables"]![0]!["Columns"]!.AsArray();
            Assert.That(updated.Single(e => e!["Name"]!.GetValue<string>() == "Amount")!["Type"]!.GetValue<string>(), Is.EqualTo("String"));
            Assert.That(updated.Single(e => e!["Name"]!.GetValue<string>() == "Amount")!["KeepType"]!.GetValue<bool>(), Is.True);
            //KeepType の無い列は推定し直す
            Assert.That(updated.Single(e => e!["Name"]!.GetValue<string>() == "DueDate")!["Type"]!.GetValue<string>(), Is.EqualTo("Date"));

            //文字にした列の定義は文字
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            Assert.That(Columns((await connector.GetTableDefinitionAsync("Projects"))!)["Amount"].Type, Is.EqualTo("System.String"));
        }

        [Test]
        public void 打ったエラーの文字のセルは型の推定でセルを示して断る()
        {
            //書式が自動のセルに打った #N/A は、数式が無いのにエラーの値になる (実測)。入力はあるので、配列数式の流し込み先 (入力の無いセル) と取り違えない:
            //取り違えると、列が読み取り専用になり、キーの空の行なら、まだ使っていない行として黙って飛ばす
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(5, 4, MockHarness.Cell(new JsonObject { ["error"] = "#N/A" })));
            var unkeyed = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(unkeyed.Message, Does.Contain("row 5").And.Contain("'Amount'").And.Contain("is an error"));

            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(5, 4, null);
                s.SetCell(3, 4, MockHarness.Cell(new JsonObject { ["error"] = "#DIV/0!" }));
            });
            var keyed = FindException(Assert.CatchAsync(() => _h.Connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(keyed.Message, Does.Contain("row 3").And.Contain("'Amount'").And.Contain("is an error"));
        }

        //項目の名前の打ち間違いを黙って無視すると、"keepType": true と書いた列の型が、次の更新で推定に戻る (直した型が消える)
        [TestCase("{\"Tables\":[{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\",\"keepType\":true}]}]}", "keepType")]
        [TestCase("{\"Tables\":[{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\",\"KeepTypes\":true}]}]}", "KeepTypes")]
        [TestCase("{\"Tables\":[{\"Name\":\"Projects\",\"columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\"}]}]}", "columns")]
        [TestCase("{\"tables\":[{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\"}]}]}", "tables")]
        public async Task メタ情報のファイルの知らない項目はエラー(string content, string property)
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            File.WriteAllText(MetadataPath, content);

            var read = FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(read.Message, Does.Contain("cannot be read").And.Contain(property).And.Contain("The property names are case-sensitive"));

            //メタ情報の更新も止まり、ファイルは変わらない
            var update = FindException(Assert.CatchAsync(() => GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project)))!;
            Assert.That(update.Message, Does.Contain("cannot be read").And.Contain(property));
            Assert.That(File.ReadAllText(MetadataPath), Is.EqualTo(content));
        }

        [Test]
        public async Task 読めないメタ情報のファイルはエラー()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MetadataPath)!);
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));

            File.WriteAllText(MetadataPath, "{\"Tables\":[{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"Text\"}]}]}");
            Assert.That(FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!.Message, Does.Contain("Type must be one of"));

            File.WriteAllText(MetadataPath, "{\"Tables\":[{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":0}]}]}");
            Assert.That(FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!.Message, Does.Contain("cannot be read"));

            //真偽の項目に文字
            File.WriteAllText(MetadataPath, "{\"Tables\":[{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\",\"ReadOnly\":\"true\"}]}]}");
            Assert.That(FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!.Message, Does.Contain("ReadOnly and KeepType must be true or false"));

            File.WriteAllText(MetadataPath, "{\"Tables\":[{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\"},{\"Name\":\"ProjectId\",\"Type\":\"String\"}]}]}");
            Assert.That(FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!.Message, Does.Contain("invalid column"));

            //同じ名前の表が 2 つ (後の方を黙って使わない)
            File.WriteAllText(MetadataPath, "{\"Tables\":[{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\"}]},{\"Name\":\"Projects\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"Number\"}]}]}");
            Assert.That(FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!.Message, Does.Contain("more than one table 'Projects'"));

            //読めないファイルがあると、メタ情報の更新も止まる (直した型の KeepType を黙って捨てない)。文言は、直すか、消して更新し直すかを案内する
            var update = FindException(Assert.CatchAsync(() => GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project)))!;
            Assert.That(update.Message, Does.Contain("Fix the file, or delete it and update the Google Sheets metadata again"));
            File.Delete(MetadataPath);
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            Assert.That(File.Exists(MetadataPath), Is.True);

            //ファイルに無い表は、デザイナでの更新を案内する
            File.WriteAllText(MetadataPath, "{\"Tables\":[]}");
            var missing = FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(missing.Message, Does.Contain("Update the Google Sheets metadata"));
            await Task.CompletedTask;
        }

        [Test]
        public async Task 見出しが変わったらメタ情報の更新を案内する()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var (_, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 3, MockHarness.Cell("State")));

            var e = FindException(Assert.CatchAsync(() => MockHarness.ListAsync(io, "Project", null)))!;
            Assert.That(e.Message, Does.Contain("Update the Google Sheets metadata"));
        }

        [Test]
        public async Task メタ情報の後で表の右に足された列は更新するまで見えないだけ()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var (connector, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                s.SetCell(1, 6, MockHarness.Cell("Memo"));
                s.SetCell(2, 6, MockHarness.Cell("確認中"));
            });

            Assert.That(await MockHarness.ListAsync(io, "Project", null), Has.Count.EqualTo(3));
            Assert.That((await connector.GetTableDefinitionAsync("Projects"))!.Columns.Select(e => e.Name), Has.None.EqualTo("Memo"));

            //メタ情報を更新すると、足した列が入る
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            Assert.That((await connector.GetTableDefinitionAsync("Projects"))!.Columns.Select(e => e.Name), Has.Some.EqualTo("Memo"));
        }

        [Test]
        public async Task メタ情報の後で表の中に列を挿し込まれたらメタ情報の更新を案内する()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var (_, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            _h.EditSheet(MockHarness.ProjectsSheet, s =>
            {
                foreach (var row in s.Rows) row.Insert(1, null);
                s.SetCell(1, 1, MockHarness.Cell("Memo"));
            });

            //何度読んでも同じ例外 (メタ情報のファイルから作った定義は、ファイルを更新するまで変わらない)
            for (var i = 0; i < 2; i++)
            {
                var e = FindException(Assert.CatchAsync(() => MockHarness.ListAsync(io, "Project", null)))!;
                Assert.That(e.Message, Does.Contain("header row").And.Contain("Update the Google Sheets metadata"));
            }
        }

        [Test]
        public async Task 読み出しで見出しのセルがエラーならメタ情報の更新でなくセルを示す()
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var (_, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, 2, MockHarness.Cell(new JsonObject { ["error"] = "#REF!", ["formula"] = "=A1:A2" })));

            var e = FindException(Assert.CatchAsync(() => MockHarness.ListAsync(io, "Project", null)))!;
            Assert.That(e.Message, Does.Contain("header cell of column C (row 1)").And.Contain("#REF!").And.Not.Contain("Update the Google Sheets metadata"));
        }

        [Test]
        public async Task メタ情報の列のすぐ右のセルがエラーでも読めてメタ情報の更新はセルを示す()
        {
            //メタ情報を作った後で、見出しの右に足した列の見出しがエラー。定義より右は表の外なので、読み出しは止めない。
            //その列を表に入れる (メタ情報を更新する) ときは、エラーのセルを示して断る (見ないと、その列が無いままの定義ができる)
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var definition = (await _h.Connector.GetTableDefinitionAsync("Projects"))!;
            var (_, io) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            _h.EditSheet(MockHarness.ProjectsSheet, s => s.SetCell(1, definition.Columns.Count, MockHarness.Cell(new JsonObject { ["error"] = "#REF!", ["formula"] = "=A1:A2" })));

            Assert.That(await MockHarness.ListAsync(io, "Project", null), Has.Count.EqualTo(3));

            var e = FindException(Assert.CatchAsync(() => GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project)))!;
            Assert.That(e.Message, Does.Contain("header cell of column G (row 1)").And.Contain("#REF!"));
        }

        //名前の無い表を黙って飛ばすと、次の更新で、その表の直した型 (KeepType) が推定に戻る
        [TestCase("{\"Tables\":[{\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\",\"KeepType\":true}]}]}")]
        [TestCase("{\"Tables\":[{\"Name\":\"\",\"Columns\":[{\"Name\":\"ProjectId\",\"Type\":\"String\",\"KeepType\":true}]}]}")]
        public async Task メタ情報のファイルの名前の無い表はエラー(string content)
        {
            await GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project);
            var (connector, _) = _h.CreateIO(MockHarness.ConnectionString(), GoogleSheetsMetadataFile.FromProject(_project));
            File.WriteAllText(MetadataPath, content);

            var read = FindException(Assert.CatchAsync(() => connector.GetTableDefinitionAsync("Projects")))!;
            Assert.That(read.Message, Does.Contain("a table without Name"));

            var update = FindException(Assert.CatchAsync(() => GoogleSheetsMetadataFile.UpdateAsync(_h.Connection, _project)))!;
            Assert.That(update.Message, Does.Contain("a table without Name"));
            Assert.That(File.ReadAllText(MetadataPath), Is.EqualTo(content));
        }
    }
}
