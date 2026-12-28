using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Design;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>
    /// メタ情報のファイルの列の定義と、モジュールのフィールドの食い違い (<see cref="GoogleSheetsMetadataFile.FindFieldProblems"/>。デザイナのデザインチェックが出す)。
    /// メタ情報のファイルは手で書いたもの (スプレッドシートに取りに行かない)。最後の 1 件だけ、食い違った組み合わせの実行時の動きをモックで確かめる。
    /// </summary>
    public class FieldProblemTest
    {
        const string DataSource = "GS";

        string _project = null!;

        [SetUp]
        public void SetUp()
        {
            _project = Path.Combine(Path.GetTempPath(), "clb-gs-fields-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_project, "ServerFiles"));
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_project, true);

        //表 Ledger: 文字・数値・日付・日時・真偽の列と、読み取り専用の数値の列
        void WriteMetadata(string? content = null)
            => File.WriteAllText(Path.Combine(_project, "ServerFiles", $"googlesheets.{DataSource}.metadata.json"), content ?? """
                {
                  "Tables": [
                    {
                      "Name": "Ledger",
                      "SheetId": 201,
                      "Title": "台帳",
                      "Key": "No",
                      "Columns": [
                        { "Name": "No", "Type": "String" },
                        { "Name": "Text", "Type": "String" },
                        { "Name": "Number", "Type": "Number" },
                        { "Name": "Date", "Type": "Date" },
                        { "Name": "DateTime", "Type": "DateTime" },
                        { "Name": "Bool", "Type": "Bool" },
                        { "Name": "Total", "Type": "Number", "ReadOnly": true }
                      ]
                    }
                  ]
                }
                """);

        static ModuleDesign Module(string name = "Item", string table = "Ledger", string dataSource = DataSource)
        {
            var module = new ModuleDesign { Name = name, DataSourceName = dataSource, DbTable = table };
            module.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "No", IsManualInput = true });
            return module;
        }

        static GridLayoutDesign Grid(params LayoutDesignBase[] layouts)
        {
            var row = new GridRow();
            foreach (var layout in layouts) row.Columns.Add(new GridColumn { Layout = layout });
            var grid = new GridLayoutDesign();
            grid.Rows.Add(row);
            return grid;
        }

        List<string> Find(params ModuleDesign[] modules)
            => GoogleSheetsMetadataFile.FromProject(_project).FindFieldProblems(DataSource, modules)
                .Select(e => $"{e.Kind} {e.Module}.{e.Field} {e.FieldType} {e.Table}.{e.Column} {e.ColumnType}" + (e.Layout == null ? string.Empty : $" [{e.Layout}]")).ToList();

        [Test]
        public void 文字の列に結んだ日付と日時と数値と真偽のフィールドを知らせる()
        {
            WriteMetadata();
            var module = Module();
            //同じ列にいくつも結ぶのは、見比べを確かめるためだけ
            module.Fields.Add(new DateFieldDesign { Name = "D", DbColumn = "Text" });
            module.Fields.Add(new DateTimeFieldDesign { Name = "T", DbColumn = "Text" });
            module.Fields.Add(new NumberFieldDesign { Name = "N", DbColumn = "Text" });
            module.Fields.Add(new BooleanFieldDesign { Name = "B", DbColumn = "Text" });
            module.Fields.Add(new TextFieldDesign { Name = "S", DbColumn = "Text" });

            Assert.That(Find(module), Is.EqualTo(new[]
            {
                "TypeMismatch Item.D DateField Ledger.Text String",
                "TypeMismatch Item.T DateTimeField Ledger.Text String",
                "TypeMismatch Item.N NumberField Ledger.Text String",
                "TypeMismatch Item.B BooleanField Ledger.Text String",
            }));
        }

        [Test]
        public void 列の型に合う種類のフィールドは知らせない()
        {
            WriteMetadata();
            var module = Module();
            module.Fields.Add(new NumberFieldDesign { Name = "N", DbColumn = "Number" });
            module.Fields.Add(new DateFieldDesign { Name = "D1", DbColumn = "Date" });
            module.Fields.Add(new DateFieldDesign { Name = "D2", DbColumn = "DateTime" });
            module.Fields.Add(new DateTimeFieldDesign { Name = "T1", DbColumn = "DateTime" });
            module.Fields.Add(new DateTimeFieldDesign { Name = "T2", DbColumn = "Date" });
            module.Fields.Add(new BooleanFieldDesign { Name = "B", DbColumn = "Bool" });
            //決まった型の値を持たない種類は、どの型の列でも見ない
            module.Fields.Add(new TextFieldDesign { Name = "S1", DbColumn = "Number" });
            module.Fields.Add(new TextFieldDesign { Name = "S2", DbColumn = "Date" });
            module.Fields.Add(new SelectFieldDesign { Name = "S3", DbColumn = "Bool" });
            module.Fields.Add(new LinkFieldDesign { Name = "S4", DbColumn = "Number" });

            Assert.That(Find(module), Is.Empty);
        }

        [Test]
        public void 文字でない列でも型の合わない種類のフィールドを知らせる()
        {
            WriteMetadata();
            var module = Module();
            module.Fields.Add(new DateFieldDesign { Name = "D", DbColumn = "Number" });
            module.Fields.Add(new NumberFieldDesign { Name = "N", DbColumn = "Date" });
            module.Fields.Add(new BooleanFieldDesign { Name = "B", DbColumn = "Number" });
            module.Fields.Add(new DateTimeFieldDesign { Name = "T", DbColumn = "Bool" });

            Assert.That(Find(module), Is.EqualTo(new[]
            {
                "TypeMismatch Item.D DateField Ledger.Number Number",
                "TypeMismatch Item.N NumberField Ledger.Date Date",
                "TypeMismatch Item.B BooleanField Ledger.Number Number",
                "TypeMismatch Item.T DateTimeField Ledger.Bool Bool",
            }));
        }

        [Test]
        public void 読み取り専用の列のフィールドが詳細のレイアウトで入力できると知らせる()
        {
            WriteMetadata();
            var module = Module();
            module.Fields.Add(new NumberFieldDesign { Name = "Total", DbColumn = "Total" });
            module.Fields.Add(new NumberFieldDesign { Name = "Number", DbColumn = "Number" });
            module.DetailLayouts[string.Empty] = new DetailLayoutDesign { Layout = Grid(new FieldLayoutDesign("Id"), new FieldLayoutDesign("Number"), new FieldLayoutDesign("Total")) };

            //書ける列のフィールドは、入力できても知らせない
            Assert.That(Find(module), Is.EqualTo(new[] { "ReadOnlyColumn Item.Total NumberField Ledger.Total Number []" }));
        }

        [Test]
        public void 読み取り専用の列のフィールドが表示だけなら知らせない()
        {
            WriteMetadata();
            var module = Module();
            module.Fields.Add(new NumberFieldDesign { Name = "Total", DbColumn = "Total" });

            //置いた所で表示だけ
            module.DetailLayouts[string.Empty] = new DetailLayoutDesign { Layout = Grid(new FieldLayoutDesign("Total") { IsViewOnly = true }) };
            Assert.That(Find(module), Is.Empty);

            //外側のレイアウトの表示だけを引き継ぐ (タブ・キャンバス・入れ子のグリッドの中でも)
            var inner = Grid(new FieldLayoutDesign("Total"));
            var canvas = new CanvasLayoutDesign();
            canvas.Elements.Add(new CanvasElement { Layout = inner });
            var tab = new TabLayoutDesign { IsViewOnly = true };
            tab.Layouts.Clear();
            tab.Layouts.Add(canvas);
            module.DetailLayouts[string.Empty] = new DetailLayoutDesign { Layout = Grid(tab) };
            Assert.That(Find(module), Is.Empty);

            //外側が表示だけでも、置いた所で外してあれば、入力できる
            ((FieldLayoutDesign)inner.Rows[0].Columns[0].Layout!).IsViewOnly = false;
            Assert.That(Find(module), Is.EqualTo(new[] { "ReadOnlyColumn Item.Total NumberField Ledger.Total Number []" }));

            //外側の設定が無ければ、タブ・キャンバスの中のフィールドも入力できる
            ((FieldLayoutDesign)inner.Rows[0].Columns[0].Layout!).IsViewOnly = null;
            tab.IsViewOnly = null;
            Assert.That(Find(module), Is.EqualTo(new[] { "ReadOnlyColumn Item.Total NumberField Ledger.Total Number []" }));
        }

        [Test]
        public void 読み取り専用の列のフィールドは置いていなければ知らせず名前のあるレイアウトなら名前を返す()
        {
            WriteMetadata();
            var module = Module();
            module.Fields.Add(new NumberFieldDesign { Name = "Total", DbColumn = "Total" });

            //どのレイアウトにも置いていない (一覧にだけ出す・スクリプトで使う)
            Assert.That(Find(module), Is.Empty);

            module.DetailLayouts["Edit"] = new DetailLayoutDesign { Layout = Grid(new FieldLayoutDesign("Total")) };
            module.DetailLayouts["View"] = new DetailLayoutDesign { Layout = Grid(new FieldLayoutDesign("Total") { IsViewOnly = true }) };
            Assert.That(Find(module), Is.EqualTo(new[] { "ReadOnlyColumn Item.Total NumberField Ledger.Total Number [Edit]" }));

            //追加も更新もしないモジュールは、書かないので知らせない (どちらかができれば知らせる)
            module.CanCreate = false;
            Assert.That(Find(module), Has.Count.EqualTo(1));
            module.CanUpdate = false;
            Assert.That(Find(module), Is.Empty);
        }

        [Test]
        public void ほかのデータソースのモジュールとメタ情報に無い表と列とリンク越しのフィールドは見ない()
        {
            WriteMetadata();
            var other = Module("Other", dataSource: "SqlServer");
            other.Fields.Add(new DateFieldDesign { Name = "D", DbColumn = "Text" });
            var unknownTable = Module("UnknownTable", table: "Nothing");
            unknownTable.Fields.Add(new DateFieldDesign { Name = "D", DbColumn = "Text" });
            var module = Module();
            module.Fields.Add(new DateFieldDesign { Name = "Unknown", DbColumn = "NoSuchColumn" });
            module.Fields.Add(new DateFieldDesign { Name = "Unbound", DbColumn = string.Empty });
            //リンク越しのフィールドの列は、相手のモジュールの表の列 (この表に同じ名前の列があっても、見比べない)
            module.Fields.Add(new LinkFieldDesign { Name = "Parent", DbColumn = "Number" });
            module.Fields.Add(new DateFieldDesign { Name = "Parent.Text", DbColumn = "Text" });

            Assert.That(Find(other, unknownTable, module), Is.Empty);
        }

        [Test]
        public void メタ情報のファイルが無ければ何も知らせず読めなければ例外にする()
        {
            var module = Module();
            module.Fields.Add(new DateFieldDesign { Name = "D", DbColumn = "Text" });
            Assert.That(Find(module), Is.Empty);

            WriteMetadata("""{ "Tables": [ { "Name": "Ledger", "Columns": [ { "Name": "Text", "type": "String" } ] } ] }""");
            var e = Assert.Throws<GoogleWorkspaceException>(() => Find(module))!;
            Assert.That(e.Message, Does.Contain("cannot be read"));
        }

        //知らせる組み合わせが、実行時に本当に困る形であること (文字の列は点検のテストで確かめてある。ここは、文字でない列。本体が、列の型の値に変換する所で断る)
        [Test]
        public async Task 型の合わない列への保存は失敗して何も書かれない()
        {
            await using var h = await MockHarness.StartAsync(editDesign: d =>
            {
                var module = new ModuleDesign { Name = "Mismatch", DataSourceName = DataSource, DbTable = "Projects", CanCreate = true, CanUpdate = true, CanDelete = true };
                module.Fields.Add(new IdFieldDesign { Name = "Id", DbColumn = "ProjectId", IsManualInput = true });
                module.Fields.Add(new DateFieldDesign { Name = "OnNumber", DbColumn = "Amount" });
                module.Fields.Add(new NumberFieldDesign { Name = "OnDate", DbColumn = "DueDate" });
                ((IEditableModuleDesign)d.Modules).Add(module);
            });
            var project = Path.Combine(_project, "live");
            Directory.CreateDirectory(project);
            await GoogleSheetsMetadataFile.UpdateAsync(h.Connection, project);
            var problems = GoogleSheetsMetadataFile.FromProject(project).FindFieldProblems(DataSource, h.Design.Modules.ToList());
            Assert.That(problems.Select(e => $"{e.Kind} {e.Module}.{e.Field} {e.ColumnType}"), Is.EqualTo(new[] { "TypeMismatch Mismatch.OnNumber Number", "TypeMismatch Mismatch.OnDate Date" }));

            async Task<(decimal? Amount, DateOnly? DueDate)> ReadAsync()
            {
                var row = (await h.ListAsync("Project", null)).Single(e => TestUtil.Id(e) == "000031");
                return (((NumberFieldData)row.Fields["Amount"]).Value, ((DateFieldData)row.Fields["DueDate"]).Value);
            }
            var before = await ReadAsync();
            Assert.That(before.Amount, Is.EqualTo(15000m));

            var date = await h.UpdateAsync("Mismatch", "000031", d => d.Fields["OnNumber"] = new DateFieldData { Value = new DateOnly(2027, 1, 10) });
            Assert.That(date.ExceptionMessage, Is.Not.Empty);
            var number = await h.UpdateAsync("Mismatch", "000031", d => d.Fields["OnDate"] = new NumberFieldData { Value = 5m });
            Assert.That(number.ExceptionMessage, Is.Not.Empty);
            TestContext.WriteLine("DateField → 数値の列: " + date.ExceptionMessage);
            TestContext.WriteLine("NumberField → 日付の列: " + number.ExceptionMessage);
            //どちらも書かれていない
            Assert.That(await ReadAsync(), Is.EqualTo(before));
        }
    }
}
