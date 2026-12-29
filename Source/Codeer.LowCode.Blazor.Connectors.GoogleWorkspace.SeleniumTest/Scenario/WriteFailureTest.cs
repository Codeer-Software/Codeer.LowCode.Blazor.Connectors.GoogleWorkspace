using Codeer.LowCode.Blazor.SeleniumDrivers;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Harness;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.PageObject;
using GoogleWorkspace.Mock;
using OpenQA.Selenium;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Scenario;

/// <summary>
/// 保存の失敗が利用者に分かる文言で出ること: 書き込みの 5xx (書けたか分からない)・回数の上限 (429)・キーの重なり・保存の途中の行のずれ・保護された列・AllowWrite=false (読むだけ) の Web アプリ。
/// </summary>
public class WriteFailureTest
{
    IWebDriver _driver = default!;

    [SetUp]
    public void SetUp() => _driver = WebDriverManager.Driver;

    [TearDown]
    public void TearDown()
    {
        WebDriverManager.Mock.Mock.ClearFaults();
        WebDriverManager.Mock.Mock.BeforeHandle = null;
        //テストが挿し込んだ行を戻す (途中で失敗しても、後のテストに残さない)
        WebDriverManager.Mock.RemoveRows(MockServer.ProjectsSheet, key => key == InterruptingKey);
        WebDriverManager.FailedCleanup();
    }

    //保存の途中に、ほかの人が挿し込んだ行のキー
    const string InterruptingKey = "000030";

    [Test]
    public void 書き込みの5xxは書けたか分からないことを伝える()
    {
        var mock = WebDriverManager.Mock;
        var detail = OpenDetail(_driver, "000033");
        mock.Mock.AddFault(new MockFault { Method = "POST", PathContains = "batchUpdateByDataFilter", Status = 503 });

        detail.Amount.Input.Edit("9999");
        var message = _driver.WaitErrorMessage(() => detail.SubmitButton.Submit.Click());
        message.Contains("書き込みの結果を確認できませんでした").IsTrue();
        _driver.CloseErrorToasts();
        //モックは 503 を返して書いていない
        mock.FindRow(MockServer.ProjectsSheet, "000033")![4].Is(8000m);
    }

    [Test]
    public void 回数の上限で断られた保存は待ってやり直すよう伝えて何も書かない()
    {
        var mock = WebDriverManager.Mock;
        var detail = OpenDetail(_driver, "000033");
        //行に目印を付ける要求が 429。Retry-After が 60 秒を超えるので、コネクターは待たずに失敗にする (テストを待たせない)
        mock.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 429, RetryAfterSeconds = 120 });

        detail.Amount.Input.Edit("9999");
        var message = _driver.WaitErrorMessage(() => detail.SubmitButton.Submit.Click());
        message.Contains("Google の API の回数の上限に達しました。この行は書き込んでいません。").IsTrue();
        _driver.CloseErrorToasts();
        mock.FindRow(MockServer.ProjectsSheet, "000033")![4].Is(8000m);
        mock.Mock.DeveloperMetadataCount(MockServer.SpreadsheetId).Is(0);
    }

    [Test]
    public void 目印を付けられなかった保存は結果不明と言わない()
    {
        var mock = WebDriverManager.Mock;
        var detail = OpenDetail(_driver, "000033");
        //行に目印を付ける要求が 503。行には何も書いていないので、コネクターは「何も書いていない」と伝える (元の結果不明の例外は、内側に持つ)。
        //内側の種類を見て「書き込みの結果を確認できませんでした」と出さない
        mock.Mock.AddFault(new MockFault { Method = "POST", PathContains = ":batchUpdate", Status = 503 });

        detail.Amount.Input.Edit("9999");
        var message = _driver.WaitErrorMessage(() => detail.SubmitButton.Submit.Click());
        message.Contains("Nothing was written to the rows").IsTrue();
        message.Contains("書き込みの結果を確認できませんでした").IsFalse();
        _driver.CloseErrorToasts();
        mock.FindRow(MockServer.ProjectsSheet, "000033")![4].Is(8000m);
    }

    [Test]
    public void 削除の途中で行がずれたら何も消さずにやり直しを促す()
    {
        var mock = WebDriverManager.Mock;
        WebDriverManager.Navigate("/Main/Project");
        var page = _driver.AttachProjectListPage();
        _driver.WaitUntil(() => page.List.Items.Count >= 3);
        var items = page.List.Items;
        var row = Enumerable.Range(0, items.Count).Select(i => items.GetItem(i)).First(e => e.Id.Element.Text == "000032");
        //目印の位置を読んでから消す要求までの間に、ほかの人が上に行を挿し込んだ形。Google は消す要求を 400 で断り、コネクターは Conflict に言い換える
        //(Google の 400 は、内側に持つ)。内側の種類を見て「入力した値の形式」の文言を出さない
        var done = false;
        mock.Mock.BeforeHandle = (request, m) =>
        {
            if (done || !request.Body.Contains("deleteDimension", StringComparison.Ordinal)) return;
            done = true;
            m.EditSheet(MockServer.SpreadsheetId, MockServer.ProjectsSheet, s => s.Rows.Insert(1, new() { new MockCell { Value = InterruptingKey }, new MockCell { Value = "割り込み" } }));
        };

        var message = _driver.WaitErrorMessage(() =>
        {
            row.Delete.Click();
            _driver.ClickMessageBoxButton(0);
        });
        message.Contains("ほかの人が行か列を動かしました").IsTrue();
        message.Contains("入力した値の形式").IsFalse();
        _driver.CloseErrorToasts();
        (mock.FindRow(MockServer.ProjectsSheet, "000032") != null).IsTrue();
        mock.Mock.DeveloperMetadataCount(MockServer.SpreadsheetId).Is(0);
    }

    [Test]
    public void 既にある案件番号での作成はキーの重なりを伝えて何も書かない()
    {
        var mock = WebDriverManager.Mock;
        //依頼の無い案件の番号を使う。依頼のある案件の番号を新規作成の画面に入れると、その依頼が画面の一覧に出て、
        //本体の入力の検査 (サーバーへ送る前) が「不正な入力があります」で止めるので、コネクターまで届かない
        mock.Rows(MockServer.RequestsSheet).Any(e => e.Count > 1 && Equals(e[1], "000032")).IsFalse();
        var before = mock.Rows(MockServer.ProjectsSheet).Select(e => string.Join("|", e)).ToList();

        WebDriverManager.Navigate("/Main/Project");
        _driver.AttachProjectListPage().Create.Click();
        var create = _driver.AttachProjectDetailPage().Detail;
        create.Id.Input.Edit("000032");
        create.ProjectName.Input.Edit("Selenium 重複");

        var message = _driver.WaitErrorMessage(() => create.SubmitButton.Submit.Click());
        message.Contains("ほかの行とキーが重なっているか").IsTrue();
        _driver.CloseErrorToasts();
        mock.Rows(MockServer.ProjectsSheet).Select(e => string.Join("|", e)).Is(before);
        mock.Mock.DeveloperMetadataCount(MockServer.SpreadsheetId).Is(0);
    }

    [Test]
    public void 保存の途中で行がずれたら何も書かずにやり直しを促す()
    {
        var mock = WebDriverManager.Mock;
        var detail = OpenDetail(_driver, "000033");
        //行に目印を付ける要求の前に、ほかの人が上に行を挿し込んだ形
        var done = false;
        mock.Mock.BeforeHandle = (request, m) =>
        {
            if (done || !request.Body.Contains("createDeveloperMetadata", StringComparison.Ordinal)) return;
            done = true;
            m.EditSheet(MockServer.SpreadsheetId, MockServer.ProjectsSheet, s => s.Rows.Insert(1, new() { new MockCell { Value = InterruptingKey }, new MockCell { Value = "割り込み" } }));
        };

        detail.Amount.Input.Edit("9999");
        var message = _driver.WaitErrorMessage(() => detail.SubmitButton.Submit.Click());
        message.Contains("ほかの人が行か列を動かしました").IsTrue();
        _driver.CloseErrorToasts();
        mock.FindRow(MockServer.ProjectsSheet, "000033")![4].Is(8000m);
        mock.Mock.DeveloperMetadataCount(MockServer.SpreadsheetId).Is(0);
    }

    [Test]
    public void 保護された列への保存は権限が無いことを伝えて何も書かない()
    {
        var mock = WebDriverManager.Mock;
        var detail = OpenDetail(_driver, "000033");
        //金額の列を保護して、サービス アカウントを「編集できるユーザー」に入れていない形 (実物は 400 で断る)
        mock.Mock.EditSheet(MockServer.SpreadsheetId, MockServer.ProjectsSheet, s => s.ProtectedColumns.Add(4));
        try
        {
            detail.Amount.Input.Edit("9999");
            var message = _driver.WaitErrorMessage(() => detail.SubmitButton.Submit.Click());
            message.Contains("書き込む権限がありません").IsTrue();
            _driver.CloseErrorToasts();
            mock.FindRow(MockServer.ProjectsSheet, "000033")![4].Is(8000m);
            mock.Mock.DeveloperMetadataCount(MockServer.SpreadsheetId).Is(0);
        }
        finally
        {
            mock.Mock.EditSheet(MockServer.SpreadsheetId, MockServer.ProjectsSheet, s => s.ProtectedColumns.Clear());
        }
    }

    [Test]
    public async Task AllowWriteがfalseなら保存はエラーになりタブは変わらない()
    {
        var mock = WebDriverManager.Mock;
        using var server = await AppServer.StartAsync(mock.ConnectionString(allowWrite: false));
        var driver = WebDriverManager.CreateChrome();
        try
        {
            driver.Url = server.BaseUrl;
            driver.AttachLoginForm().Login("admin", "admin");
            driver.WaitUntil(() => !driver.Url.Contains("login.html", StringComparison.OrdinalIgnoreCase));
            var before = mock.Rows(MockServer.ProjectsSheet).Select(e => string.Join("|", e)).ToList();

            WebDriverManager.Navigate(driver, server.BaseUrl, "/Main/Project");
            var page = driver.AttachProjectListPage();
            driver.WaitUntil(() => page.List.Items.Count == 3);
            page.List.Items.GetItem(0).NavigateToDetail.Click();
            var detail = driver.AttachProjectDetailPage().Detail;
            driver.WaitUntil(() => detail.Id.Input.Text == "000031");
            detail.Amount.Input.Edit("1");

            var message = driver.WaitErrorMessage(() => detail.SubmitButton.Submit.Click());
            message.Contains("read-only").IsTrue();
            mock.Rows(MockServer.ProjectsSheet).Select(e => string.Join("|", e)).Is(before);
        }
        catch
        {
            //このテストが立てたサーバーとブラウザは、この後に片付ける。その前に、失敗の記録を残す
            WebDriverManager.SaveFailure(driver, server);
            throw;
        }
        finally
        {
            driver.Quit();
            driver.Dispose();
        }
    }

    static ProjectDetailLayout OpenDetail(IWebDriver driver, string id)
    {
        WebDriverManager.Navigate("/Main/Project");
        var page = driver.AttachProjectListPage();
        driver.WaitUntil(() => page.List.Items.Count >= 3);
        var items = page.List.Items;
        Enumerable.Range(0, items.Count).Select(i => items.GetItem(i)).First(e => e.Id.Element.Text == id).NavigateToDetail.Click();
        var detail = driver.AttachProjectDetailPage().Detail;
        driver.WaitUntil(() => detail.Id.Input.Text == id);
        return detail;
    }
}
