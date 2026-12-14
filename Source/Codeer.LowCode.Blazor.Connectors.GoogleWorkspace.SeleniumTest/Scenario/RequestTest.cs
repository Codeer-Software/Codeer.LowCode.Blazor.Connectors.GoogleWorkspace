using Codeer.LowCode.Blazor.SeleniumDrivers;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Harness;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.PageObject;
using OpenQA.Selenium;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Scenario;

/// <summary>依頼 (Requests のタブ) の一覧 (リンク越しの案件名) と追加 (キーはコネクターが採番する)・案件ごとの集計。</summary>
public class RequestTest
{
    IWebDriver _driver = default!;

    [SetUp]
    public void SetUp() => _driver = WebDriverManager.Driver;

    [TearDown]
    public void TearDown() => WebDriverManager.FailedCleanup();

    [Test]
    public void 一覧に案件名が出て案件名で検索できる()
    {
        WebDriverManager.Navigate("/Main/Request");
        var page = _driver.AttachRequestListPage();
        _driver.WaitUntil(() => page.List.Items.Count >= 2);
        var names = Rows(page).ToDictionary(e => e.Title.Element.Text, e => e.ProjectName.Text);
        names["見積依頼"].Is("本社ビル空調点検");
        names["報告書提出"].Is("支店防火設備点検");

        page.Search.Fields.ProjectName.Text.Edit("支店");
        page.Search.Search.Click();
        _driver.WaitUntil(() => page.List.Items.Count == 1);
        page.List.Items.GetItem(0).Title.Element.Text.Is("報告書提出");
    }

    [Test]
    public void 依頼を追加するとキーが採番されてタブに行が足される()
    {
        var mock = WebDriverManager.Mock;
        var title = "Selenium 依頼 " + Guid.NewGuid().ToString("N")[..6];

        WebDriverManager.Navigate("/Main/Request");
        _driver.AttachRequestListPage().Create.Click();
        var create = _driver.AttachRequestDetailPage().Detail;
        create.Project.Search.Click();
        _driver.WaitUntil(() => create.Project.LinkList.Items.Count >= 3);
        var list = create.Project.LinkList.Items;
        Enumerable.Range(0, list.Count).Select(i => list.GetItem(i)).First(e => e.Id.Element.Text == "000032").ProjectName.Element.DoubleClick();
        _driver.WaitUntil(() => create.Project.Input.Text == "倉庫照明交換");
        create.Title.Input.Edit(title);
        create.Status.Input.Edit("新規");
        create.Amount.Input.Edit("1200");
        create.SubmitButton.Submit.Click();

        var row = _driver.WaitUntil(() => mock.Rows(MockServer.RequestsSheet).FirstOrDefault(e => e.Count > 2 && Equals(e[2], title)))!;
        Guid.TryParse((string)row[0]!, out _).IsTrue();
        row.Skip(1).Take(4).Is("000032", title, "新規", 1200m);

        //後始末 (一覧から消す)
        WebDriverManager.Navigate("/Main/Request");
        var page = _driver.AttachRequestListPage();
        page.Search.Fields.Title.Text.Edit(title);
        page.Search.Search.Click();
        _driver.WaitUntil(() => page.List.Items.Count == 1);
        page.List.Items.GetItem(0).Delete.Click();
        _driver.ClickMessageBoxButton(0);
        _driver.WaitUntil(() => mock.Rows(MockServer.RequestsSheet).All(e => e.Count <= 2 || !Equals(e[2], title)));
    }

    [Test]
    public void 案件ごとの依頼の金額が集計される()
    {
        WebDriverManager.Navigate("/Main/RequestSummary");
        _driver.WaitUntil(() => _driver.FindElements(By.CssSelector("[data-name='Amounts'] table")).Count == 1);
        var text = _driver.WaitUntil(() =>
        {
            var t = _driver.FindElement(By.CssSelector("[data-name='Amounts']")).Text;
            return t.Contains("本社ビル空調点検") && t.Contains("支店防火設備点検") ? t : null;
        })!;
        text.Contains("5,000").IsTrue();
        text.Contains("3,000").IsTrue();
    }

    static List<RequestListLayout> Rows(RequestListPage page)
        => Enumerable.Range(0, page.List.Items.Count).Select(i => page.List.Items.GetItem(i)).ToList();
}
