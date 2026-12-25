using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest.Drivers;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest.Harness;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest
{
    /// <summary>
    /// デザイナ (Example/LowCodeApp.Designer) を起動して、メタ情報の更新の案内 (デザインチェック) と、メニューからのメタ情報の更新を確かめる。
    /// 実物の Google は使わない (接続先はこのプロセスの中に立てたモック。スプレッドシートの ID・サービス アカウントは作り物)。
    /// メタ情報「あり」は、プロジェクトの ServerFiles にメタ情報のファイルを置いて作る。
    /// </summary>
    [NonParallelizable]
    public class GoogleSheetsDesignerTest
    {
        const string DataSource = DesignProject.DataSourceName;
        static readonly TimeSpan LaunchLimit = TimeSpan.FromSeconds(120);
        static readonly TimeSpan Timeout = DesignerDriver.DefaultTimeout;

        MockServer _mock = null!;
        DesignProject _project = null!;
        readonly List<DesignerDriver> _designers = new();

        [SetUp]
        public async Task SetUp()
        {
            _mock = await MockServer.StartAsync();
            _project = new DesignProject(_mock.Url);
            _mock.Mock.ServiceAccountKeys[DesignProject.ServiceAccountEmail] = _project.PublicKey;
        }

        [TearDown]
        public async Task TearDown()
        {
            //このテストが起動したデザイナだけを止める
            foreach (var designer in _designers) designer.Dispose();
            _designers.Clear();
            _project.Dispose();
            await _mock.DisposeAsync();
        }

        DesignerDriver Launch()
        {
            _project.CleanIdeState();
            var designer = DesignerDriver.Launch(_project.ProjectFile, LaunchLimit);
            _designers.Add(designer);
            designer.SuspendFileWatcher();
            //開いた直後の非同期の処理が落ち着くのを待つ
            Thread.Sleep(2000);
            return designer;
        }

        [Test]
        public void メタ情報のファイルが無いとデザインチェックに更新の案内が1件出て行のダブルクリックでエラーにならない()
        {
            var designer = Launch();
            Assert.That(designer.GetTables(DataSource), Is.Empty);
            Assert.That(designer.GetOtherVisibleWindows(), Is.Empty, "開いたときにモーダルは出ない");
            //開いただけではスプレッドシートに取りに行かない
            Assert.That(_mock.Mock.Requests, Is.Empty);

            var check = designer.RunDesignCheck();
            foreach (var e in check) TestContext.WriteLine("デザインチェック: " + e);
            //本体の「表が無い」1 件と、データソースごとのメタ情報の更新の案内 (このコネクター) 1 件
            Assert.That(check, Has.Count.EqualTo(2));
            Assert.That(check, Has.One.Contains(" Project: ").And.Contains($"'{DesignProject.TableName}'").And.Contains($"'{DataSource}'"));
            Assert.That(check, Has.One.EqualTo("AppSettingsDesignCheckInfo : " + MissingMetadataMessage(DataSource))
                .Or.EqualTo("AppSettingsDesignCheckInfo : " + MissingMetadataMessageEnglish(DataSource)));
            Assert.That(designer.GetOtherVisibleWindows(), Is.Empty);

            //メニューの Design Check と同じ入口で出力の一覧に出し、案内の行をダブルクリックする (位置を持たない指摘。全体設定のタブが開くだけで、エラーにならない)
            var rows = designer.RunDesignCheckToOutput(2);
            foreach (var e in rows) TestContext.WriteLine($"出力の一覧: [{e.CheckerType}] [{e.Position}] {e.Detail}");
            var index = rows.FindIndex(e => e.Detail == MissingMetadataMessage(DataSource) || e.Detail == MissingMetadataMessageEnglish(DataSource));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "案内が出力の一覧にある");
            Assert.That(rows[index].CheckerType, Is.EqualTo("AppSettings"));
            Assert.That(rows[index].Position, Is.Empty, "位置の欄は空");
            designer.DoubleClickOutputRow(index);
            designer.WaitFor(designer.IsAppSettingsEditorOpen, Timeout, "app settings editor opened");
            Thread.Sleep(1000);
            Assert.That(designer.HasExited, Is.False);
            Assert.That(designer.GetOtherVisibleWindows(), Is.Empty, "ダブルクリックでエラーのモーダルが出ない");
            Assert.That(designer.CurrentToast, Is.Null, "エラーのトーストが出ない");
        }

        [Test]
        public void メタ情報のファイルがあるとデザインチェックに案内が出ない()
        {
            _project.WriteMetadataFile();
            var designer = Launch();

            Assert.That(designer.GetTables(DataSource).Select(e => e.Name), Is.EquivalentTo(new[] { DesignProject.TableName }));
            Assert.That(designer.RunDesignCheck(), Is.Empty);
            Assert.That(designer.GetOtherVisibleWindows(), Is.Empty);
            Assert.That(_mock.Mock.Requests, Is.Empty, "メタ情報があればスプレッドシートに取りに行かない");
        }

        [Test]
        public void メニューのメタ情報の更新でモックのタブから表の定義を作る()
        {
            var designer = Launch();
            Assert.That(designer.GetTables(DataSource), Is.Empty);
            var previous = designer.CurrentToast;

            designer.ClickExtensionMenu(UpdateMenu);
            var toast = designer.WaitForNewToast(previous, Timeout);
            TestContext.WriteLine($"トースト: [{(toast.IsSuccess ? "成功" : "失敗")}] {toast.Message}");
            Assert.That(toast.IsSuccess, Is.True);
            Assert.That(designer.GetOtherVisibleWindows(), Is.Empty);

            Assert.That(File.Exists(_project.MetadataFile), Is.True);
            var table = designer.GetTables(DataSource).Single();
            Assert.That(table.Name, Is.EqualTo(DesignProject.TableName));
            Assert.That(table.Columns.Select(e => e.Name), Is.EqualTo(new[] { "ProjectId", "Name", "Owner", "Status", "Amount", "DueDate" }));
            Assert.That(table.Columns.Select(e => e.NetTypeFullName), Is.EqualTo(new[] { "System.String", "System.String", "System.String", "System.String", "System.Decimal", "System.DateOnly" }));
            Assert.That(designer.RunDesignCheck(), Is.Empty, "更新した後は案内も表が無いも出ない");
        }

        //SpreadsheetId なし = 検証 (接続を作るとき) で落ちる / Sheets の書き方の誤り = 読み取りで落ちる / Sheets に表が無い = 検証で落ちる (メタ情報の更新が、表の無い定義を書かない)
        [TestCase("SpreadsheetId=mock-spreadsheet-0001;", "", "SpreadsheetId")]
        [TestCase("Sheets=Projects:101:ProjectId", "Sheets=Projects", "Sheets")]
        [TestCase("Sheets=Projects:101:ProjectId", "Sheets=", "Sheets")]
        public void 接続文字列が誤りでも開けてデザインチェックに接続文字列の誤りが1件出て更新はエラーの表示になる(string from, string to, string item)
        {
            Assert.That(_project.ConnectionString, Does.Contain(from));
            _project.WriteConnectionString(_project.ConnectionString.Replace(from, to));
            var designer = Launch();
            Assert.That(designer.HasExited, Is.False, "プロジェクトを開ける");
            Assert.That(designer.GetOtherVisibleWindows(), Is.Empty, "開いたときにモーダルは出ない");

            var check = designer.RunDesignCheck();
            foreach (var e in check) TestContext.WriteLine("デザインチェック: " + e);
            //接続文字列の誤りが 1 件 (理由に項目名)。メタ情報の更新の案内は出さない (更新しても直らない)
            var errors = check.Where(e => e.StartsWith("AppSettingsDesignCheckInfo : " + SettingsErrorPrefix(DataSource), StringComparison.Ordinal)
                || e.StartsWith("AppSettingsDesignCheckInfo : " + SettingsErrorPrefixEnglish(DataSource), StringComparison.Ordinal)).ToList();
            Assert.That(errors, Has.Count.EqualTo(1));
            Assert.That(errors[0], Does.Contain(item));
            Assert.That(errors[0], Does.Not.Contain("PRIVATE KEY"), "鍵を出さない");
            Assert.That(check, Has.None.Contains(MissingMetadataMessage(DataSource)).And.None.Contains(MissingMetadataMessageEnglish(DataSource)));

            //Tools のメニューで更新しても落ちない (エラーのメッセージが出る)
            designer.ClickExtensionMenu(UpdateMenu);
            var message = designer.WaitForMessageWindowAndClose(Timeout);
            TestContext.WriteLine("更新のエラー: " + message);
            Assert.That(message, Does.Contain(item));
            Assert.That(designer.HasExited, Is.False);
            Assert.That(designer.GetOtherVisibleWindows(), Is.Empty);
            Assert.That(File.Exists(_project.MetadataFile), Is.False);
            Assert.That(_mock.Mock.Requests, Is.Empty, "誤った接続文字列では送らない");
        }

        static List<string> SettingsErrors(List<string> check)
            => check.Where(e => e.StartsWith("AppSettingsDesignCheckInfo : " + SettingsErrorPrefix(DataSource), StringComparison.Ordinal)
                || e.StartsWith("AppSettingsDesignCheckInfo : " + SettingsErrorPrefixEnglish(DataSource), StringComparison.Ordinal)).ToList();

        [Test]
        public void 接続文字列を直すとデザインチェックの誤りの案内が消え誤りに戻すとまた出る()
        {
            //同じデザイナの中で、誤り → 直す → 誤りに戻す。コネクターは、前に検証して通った接続文字列の接続を持ち回る (FromDataSources) が、
            //誤りの案内は、そのときの接続文字列で決まる (通った設定の接続に、誤った設定を相乗りさせない)
            var wrong = _project.ConnectionString.Replace("SpreadsheetId=mock-spreadsheet-0001;", "");
            Assert.That(wrong, Is.Not.EqualTo(_project.ConnectionString));
            _project.WriteConnectionString(wrong);
            var designer = Launch();
            Assert.That(SettingsErrors(designer.RunDesignCheck()), Has.Count.EqualTo(1));

            _project.WriteConnectionString(_project.ConnectionString);
            Assert.That(designer.SetConnectionString(DataSource, _project.ConnectionString), Is.EqualTo(_project.ConnectionString));
            //2 回目は、持ち回った接続を使う
            for (var i = 0; i < 2; i++)
            {
                var check = designer.RunDesignCheck();
                foreach (var e in check) TestContext.WriteLine($"直した後のデザインチェック ({i + 1} 回目): " + e);
                Assert.That(SettingsErrors(check), Is.Empty);
                //正しい設定として扱われて、メタ情報の更新の案内に替わる
                Assert.That(check, Has.One.EqualTo("AppSettingsDesignCheckInfo : " + MissingMetadataMessage(DataSource))
                    .Or.EqualTo("AppSettingsDesignCheckInfo : " + MissingMetadataMessageEnglish(DataSource)));
            }

            _project.WriteConnectionString(wrong);
            Assert.That(designer.SetConnectionString(DataSource, wrong), Is.EqualTo(wrong));
            Assert.That(SettingsErrors(designer.RunDesignCheck()), Has.Count.EqualTo(1));
            Assert.That(designer.HasExited, Is.False);
            Assert.That(designer.GetOtherVisibleWindows(), Is.Empty);
            Assert.That(_mock.Mock.Requests, Is.Empty, "デザインチェックではスプレッドシートに取りに行かない");
        }

        static readonly string[] UpdateMenu = { "Google スプレッドシートのメタ情報を更新", "Update Google Sheets Metadata" };

        static string SettingsErrorPrefix(string dataSource)
            => $"Google スプレッドシートのデータソース '{dataSource}' の接続文字列に誤りがあります: ";

        static string SettingsErrorPrefixEnglish(string dataSource)
            => $"The connection string of the Google Sheets data source '{dataSource}' is invalid: ";

        static string MissingMetadataMessage(string dataSource)
            => $"Google スプレッドシートのデータソース '{dataSource}' のメタ情報がありません。メニューの Tools > Google スプレッドシートのメタ情報を更新 を実行してください。";

        static string MissingMetadataMessageEnglish(string dataSource)
            => $"There is no Google Sheets metadata for the data source '{dataSource}'. Run Tools > Update Google Sheets Metadata.";
    }
}
