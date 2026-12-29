using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Harness;
using System.Diagnostics;
using NUnit.Framework.Interfaces;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using Selenium.StandardControls;
using Selenium.StandardControls.PageObjectUtility;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest
{
    /// <summary>
    /// モックのシナリオ (Scenario) 全体で 1 つずつ: Google Workspace のモック (このプロセスの中)・Example の Web アプリ (別プロセス)・Chrome (ヘッドレス)。
    /// 起動と停止は Scenario の SetUpFixture (ScenarioSetUp) から呼ぶ。
    /// 最初に admin / admin でログインまで済ませる。終わったら、ここで起動したものだけを止める。
    /// </summary>
    public static class WebDriverManager
    {
        /// <summary>画面の変化を待つ上限。超えたらフリーズとみなして失敗にする。</summary>
        public static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// ログインしてから最初の画面 (Blazor WebAssembly) が出るまでの上限。ふつうは数秒。
        /// 超えたら、どのテストも画面を待って時間切れになるだけなので、テストを始めずに全体を失敗にする
        /// (Example のクライアントのビルド出力が食い違って、_framework のファイルが 404 になっているとき)。
        /// </summary>
        public static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(10);

        static MockServer? _mock;
        static AppServer? _server;
        static IWebDriver? _driver;

        public static MockServer Mock => _mock ?? throw new InvalidOperationException("not started");
        public static IWebDriver Driver => _driver ?? throw new InvalidOperationException("not started");
        public static AppServer Server => _server ?? throw new InvalidOperationException("not started");
        public static string BaseUrl => Server.BaseUrl;

        public static async Task StartAsync()
        {
            Settings.DefaultWaitTime = WaitTimeout;
            try
            {
                _mock = await MockServer.StartAsync();
                //Google Chat の通知 (メンションの届け方) もモックへ送る
                _server = await AppServer.StartAsync(_mock.ConnectionString(), settings: _mock.ChatSettings());

                _driver = CreateChrome();

                _driver.Url = BaseUrl;
                _driver.AttachLoginForm().Login("admin", "admin");
                _driver.WaitUntil(() => !_driver.Url.Contains("login.html", StringComparison.OrdinalIgnoreCase));
                WaitClientStarted(_driver);
            }
            catch
            {
                //ここで失敗すると、この名前空間のテストは 1 つも走らない。起動したものは止めておく
                await StopAsync();
                throw;
            }
        }

        /// <summary>
        /// 最初の画面が出るまで待つ。出なければ、原因の見当と直し方を付けて失敗にする。
        /// index.html は、クライアントが動き出すまで読み込みの表示 (.loading-progress) を出し、止まると #blazor-error-ui を出す。
        /// </summary>
        static void WaitClientStarted(IWebDriver driver)
        {
            const string script =
                "var e = document.getElementById('blazor-error-ui'); if (e && getComputedStyle(e).display !== 'none') return 'error';" +
                "var a = document.getElementById('app'); return a && a.children.length > 0 && !a.querySelector('.loading-progress') ? 'started' : 'loading';";
            var watch = Stopwatch.StartNew();
            var state = "loading";
            while (watch.Elapsed < StartupTimeout)
            {
                state = (string)((IJavaScriptExecutor)driver).ExecuteScript(script)!;
                if (state != "loading") break;
                Thread.Sleep(200);
            }
            if (state == "started")
            {
                TestContext.Progress.WriteLine($"The client started in {watch.Elapsed.TotalSeconds:0.0} seconds.");
                return;
            }

            var errors = new List<string>();
            try
            {
                errors.AddRange(driver.Manage().Logs.GetLog(LogType.Browser).Select(e => e.Message).Where(e => e.Contains("404", StringComparison.Ordinal) || e.Contains("_framework", StringComparison.Ordinal)).Take(5));
            }
            catch (WebDriverException) { }
            throw new InvalidOperationException(
                (state == "error"
                    ? $"The client (Blazor WebAssembly) stopped with an unhandled error {watch.Elapsed.TotalSeconds:0.0} seconds after login."
                    : $"The client (Blazor WebAssembly) did not start within {StartupTimeout.TotalSeconds:0} seconds after login.") +
                " No test was run. The build output of Example/LowCodeApp.Client is probably inconsistent (files under _framework return 404)." +
                " Rebuild it, then run the tests again: dotnet build Example/LowCodeApp.Server -m:1 --no-incremental" +
                (errors.Count == 0 ? string.Empty : "\nBrowser console:\n" + string.Join("\n", errors)));
        }

        public static async Task StopAsync()
        {
            //ブラウザを閉じる所が例外になっても (ブラウザが先に落ちていたとき)、サーバーとモックは止める
            try
            {
                if (_driver != null)
                {
                    try { _driver.Quit(); }
                    finally { _driver.Dispose(); _driver = null; }
                }
            }
            finally
            {
                try { _server?.Dispose(); }
                finally
                {
                    _server = null;
                    if (_mock != null) await _mock.DisposeAsync();
                    _mock = null;
                }
            }
        }

        /// <summary>ヘッドレスの Chrome。Selenium Manager がインストール済み Chrome に合う chromedriver を自動取得する。</summary>
        public static IWebDriver CreateChrome()
        {
            var options = new ChromeOptions();
            options.AddArgument("--headless=new");
            options.AddArgument("--window-size=1600,1000");
            return new ChromeDriver(options);
        }

        /// <summary>ページ内の URL へ移動する ("/Main/Project" のようにルート相対で渡す)。</summary>
        public static void Navigate(string relativePath) => Navigate(Driver, BaseUrl, relativePath);

        /// <summary>driver で baseUrl のアプリのページ内の URL へ移動する。</summary>
        public static void Navigate(IWebDriver driver, string baseUrl, string relativePath)
        {
            driver.Url = baseUrl + "/" + relativePath.TrimStart('/');
            WaitLoading(driver);
        }

        /// <summary>ローディング表示 (backdrop) が無くなるまで待つ。</summary>
        public static void WaitLoading() => WaitLoading(Driver);

        public static void WaitLoading(IWebDriver driver)
            => driver.WaitUntil(() => driver.FindElements(By.ClassName("backdrop")).Count == 0);

        /// <summary>
        /// 各テストの [TearDown] から呼ぶ。失敗したらスクリーンショットとサーバーの出力を残す。
        /// </summary>
        public static void FailedCleanup() => FailedCleanup(_driver, _server);

        /// <summary>失敗したらスクリーンショット (driver) とサーバーの出力 (server) を残す。</summary>
        public static void FailedCleanup(IWebDriver? driver, AppServer? server)
        {
            if (TestContext.CurrentContext.Result.Outcome.Status != TestStatus.Failed) return;
            SaveFailure(driver, server);
        }

        static int _screenshotNumber;

        /// <summary>
        /// スクリーンショット (driver) とサーバーの出力 (server) を残す。テストの本体の catch から呼ぶ
        /// (本体の中では、時間切れなどの例外が、まだテストの結果に記録されていないので、結果を見て決める <see cref="FailedCleanup()"/> は何も残さない)。
        /// </summary>
        public static void SaveFailure(IWebDriver? driver, AppServer? server)
        {
            try
            {
                if (driver is ITakesScreenshot shot)
                {
                    var dir = Path.Combine(AppContext.BaseDirectory, "TestResults");
                    Directory.CreateDirectory(dir);
                    var name = string.Join("_", TestContext.CurrentContext.Test.FullName.Split(Path.GetInvalidFileNameChars()));
                    //同じテストが、本体の catch (そのテストのブラウザ) と TearDown (共有のブラウザ) の 2 回残すことがあるので、名前に通し番号を付ける (同じ秒でも上書きしない)
                    var path = Path.Combine(dir, $"{name}_{DateTime.Now:yyyyMMdd_HHmmss}_{Interlocked.Increment(ref _screenshotNumber)}.png");
                    shot.GetScreenshot().SaveAsFile(path);
                    TestContext.AddTestAttachment(path);
                }
            }
            catch (WebDriverException) { }
            if (server != null) TestContext.Out.WriteLine(server.Log);
        }
    }
}
