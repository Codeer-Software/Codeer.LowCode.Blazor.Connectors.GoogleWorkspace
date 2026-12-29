using Codeer.LowCode.Blazor.SeleniumDrivers;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Harness;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.PageObject;
using OpenQA.Selenium;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Scenario;

/// <summary>
/// 案件 (Projects のタブ) の一覧・検索・並び・詳細・作成・更新・削除。保存の結果はモックのタブで確かめる。
/// 一覧と検索はモックの初期データ (mock-data.json) を前提にする。テストで足した行は、そのテストの中で消す。
/// </summary>
public class ProjectTest
{
    IWebDriver _driver = default!;

    [SetUp]
    public void SetUp()
    {
        _driver = WebDriverManager.Driver;
        WebDriverManager.Navigate("/Main/Project");
    }

    [TearDown]
    public void TearDown()
    {
        //テストが足した行を戻す (途中で失敗しても、後のテストに残さない)
        WebDriverManager.Mock.RemoveRows(MockServer.ProjectsSheet, key => key.StartsWith(CreatedKeyPrefix, StringComparison.Ordinal));
        WebDriverManager.FailedCleanup();
    }

    //このテストが足す案件の番号の頭
    const string CreatedKeyPrefix = "SEL-";

    [Test]
    public void 一覧にタブの行が先頭ゼロと0円と日本語のまま出る()
    {
        var page = _driver.AttachProjectListPage();
        _driver.WaitUntil(() => page.List.Items.Count == 3);

        Ids(page).Is("000031", "000032", "000033");
        var rows = Enumerable.Range(0, 3).Select(i => page.List.Items.GetItem(i)).ToList();
        rows.Select(e => e.ProjectName.Element.Text).Is("本社ビル空調点検", "倉庫照明交換", "支店防火設備点検");
        rows.Select(e => e.Amount.Element.Text).Is("15,000", "0", "8,000");
        rows[0].DueDate.Element.Text.Contains("2026").IsTrue();
    }

    [Test]
    public void 案件名の部分一致で検索できる()
    {
        var page = _driver.AttachProjectListPage();
        _driver.WaitUntil(() => page.List.Items.Count == 3);

        page.Search.Fields.ProjectName.Text.Edit("点検");
        page.Search.Search.Click();
        _driver.WaitUntil(() => page.List.Items.Count == 2);
        Ids(page).Is("000031", "000033");
    }

    [Test]
    public void 見出しで金額の順に並べ替えられる()
    {
        var page = _driver.AttachProjectListPage();
        _driver.WaitUntil(() => page.List.Items.Count == 3);

        SortHeader("金額").Click();
        WebDriverManager.WaitLoading();
        _driver.WaitUntil(() => Ids(page).SequenceEqual(new[] { "000032", "000033", "000031" }));

        SortHeader("金額").Click();
        WebDriverManager.WaitLoading();
        _driver.WaitUntil(() => Ids(page).SequenceEqual(new[] { "000031", "000033", "000032" }));
    }

    [Test]
    public void 詳細を開くと案件と依頼が出る()
    {
        var detail = OpenDetail("000031");

        detail.ProjectName.Input.Text.Is("本社ビル空調点検");
        detail.Owner.Input.Text.Is("U01");
        detail.Amount.Input.Text.Is("15000");
        _driver.WaitUntil(() => detail.Requests.Items.Count == 1);
        detail.Requests.Items.GetItem(0).Title.Element.Text.Is("見積依頼");
    }

    [Test]
    public void 作成_更新_削除がタブに反映される()
    {
        var mock = WebDriverManager.Mock;
        var id = CreatedKeyPrefix + Guid.NewGuid().ToString("N")[..6];

        //作成 (案件番号は利用者が入れる。先頭ゼロの番号もそのまま書く)
        _driver.AttachProjectListPage().Create.Click();
        var create = _driver.AttachProjectDetailPage().Detail;
        create.Id.Input.Edit(id);
        create.ProjectName.Input.Edit("Selenium 点検");
        create.Owner.Input.Edit("U09");
        create.Status.Input.Edit("新規");
        create.Amount.Input.Edit("0");
        create.SubmitButton.Submit.Click();

        var created = _driver.WaitUntil(() => mock.FindRow(MockServer.ProjectsSheet, id))!;
        created.Take(5).Is(id, "Selenium 点検", "U09", "新規", 0m);

        //更新 (書いた列だけが変わり、ほかの行は変わらない)
        var others = mock.Rows(MockServer.ProjectsSheet).Where(e => !Equals(e.FirstOrDefault(), id)).Select(e => string.Join("|", e)).ToList();
        var update = OpenDetail(id);
        update.Amount.Input.Edit("2500");
        update.SubmitButton.Submit.Click();
        _driver.WaitUntil(() => Equals(mock.FindRow(MockServer.ProjectsSheet, id)?[4], 2500m));
        mock.FindRow(MockServer.ProjectsSheet, id)!.Take(4).Is(id, "Selenium 点検", "U09", "新規");
        mock.Rows(MockServer.ProjectsSheet).Where(e => !Equals(e.FirstOrDefault(), id)).Select(e => string.Join("|", e)).Is(others);
        mock.Mock.DeveloperMetadataCount(MockServer.SpreadsheetId).Is(0);

        //削除
        WebDriverManager.Navigate("/Main/Project");
        var page = _driver.AttachProjectListPage();
        _driver.WaitUntil(() => Ids(page).Contains(id));
        FindRow(page, id).Delete.Click();
        _driver.ClickMessageBoxButton(0);
        _driver.WaitUntil(() => mock.FindRow(MockServer.ProjectsSheet, id) == null);
        mock.Rows(MockServer.ProjectsSheet).Select(e => string.Join("|", e)).Is(others);
    }

    IWebElement SortHeader(string label)
        => _driver.WaitUntil(() => _driver.FindElements(By.CssSelector("table > thead th.sortable")).FirstOrDefault(e => e.Text.Trim().StartsWith(label, StringComparison.Ordinal)))!;

    static List<string> Ids(ProjectListPage page)
        => Enumerable.Range(0, page.List.Items.Count).Select(i => page.List.Items.GetItem(i).Id.Element.Text).ToList();

    static ProjectListLayout FindRow(ProjectListPage page, string id)
    {
        var items = page.List.Items;
        for (var i = 0; i < items.Count; i++)
        {
            var row = items.GetItem(i);
            if (row.Id.Element.Text == id) return row;
        }
        throw new AssertionException($"No row '{id}'.");
    }

    ProjectDetailLayout OpenDetail(string id)
    {
        WebDriverManager.Navigate("/Main/Project");
        var page = _driver.AttachProjectListPage();
        _driver.WaitUntil(() => Ids(page).Contains(id));
        FindRow(page, id).NavigateToDetail.Click();
        var detail = _driver.AttachProjectDetailPage().Detail;
        _driver.WaitUntil(() => detail.Id.Input.Text == id);
        return detail;
    }
}
