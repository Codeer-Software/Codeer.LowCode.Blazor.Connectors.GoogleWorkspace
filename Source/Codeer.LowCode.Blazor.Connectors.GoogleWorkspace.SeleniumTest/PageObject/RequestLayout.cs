using Codeer.LowCode.Blazor.SeleniumDrivers;
using OpenQA.Selenium;
using Selenium.StandardControls;
using Selenium.StandardControls.PageObjectUtility;
using Selenium.StandardControls.TestAssistant.GeneratorToolKit;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.PageObject
{
    //依頼 (Example/Design/Modules/Request.mod.json)。キーの列 OperationId はコネクターが採番する
    public class RequestDetailLayout : ComponentBase
    {
        public LinkFieldDriver<ProjectListLayout, ProjectSearchLayout> Project => this.GetField("Project").Wait();
        public TextFieldDriver Title => this.GetField("Title").Wait();
        public TextFieldDriver Status => this.GetField("Status").Wait();
        public NumberFieldDriver Amount => this.GetField("Amount").Wait();
        public DateFieldDriver RequestDate => this.GetField("RequestDate").Wait();
        public SubmitButtonFieldDriver SubmitButton => this.GetField("SubmitButton").Wait();

        public RequestDetailLayout(IWebElement element) : base(element) { }

        public static implicit operator RequestDetailLayout(ElementFinder finder) => finder.Find<RequestDetailLayout>();
    }

    public class RequestListLayout : ListLayoutBase
    {
        public TextFieldDriver Title => this.GetField("Title").Wait();
        /// <summary>リンク越しの項目 (案件の案件名) のセル。</summary>
        public IWebElement ProjectName => this.GetField("Project.Name").Wait().Find();
        public TextFieldDriver Status => this.GetField("Status").Wait();
        public NumberFieldDriver Amount => this.GetField("Amount").Wait();

        public RequestListLayout(IWebElement element) : base(element) { }

        public static implicit operator RequestListLayout(ElementFinder finder) => finder.Find<RequestListLayout>();
    }

    public class RequestSearchLayout : ComponentBase
    {
        public TextFieldSearchDriver Title => this.GetField("Title").Wait();
        public TextFieldSearchDriver ProjectName => this.GetField("Project.Name").Wait();

        public RequestSearchLayout(IWebElement element) : base(element) { }

        public static implicit operator RequestSearchLayout(ElementFinder finder) => finder.Find<RequestSearchLayout>();
    }

    public class RequestDetailPage : DetailPage<RequestDetailLayout>
    {
        public RequestDetailPage(IWebDriver driver) : base(driver) { }
    }

    public class RequestListPage : ListPage<RequestListLayout, RequestSearchLayout>
    {
        public RequestListPage(IWebDriver driver) : base(driver) { }
    }

    public static class RequestPageExtensions
    {
        [PageObjectIdentify(UrlCompareType.Contains, "/Request/")]
        public static RequestDetailPage AttachRequestDetailPage(this IWebDriver driver)
        {
            driver.WaitForUrl(UrlCompareType.Contains, "/Request/");
            return new RequestDetailPage(driver);
        }

        [PageObjectIdentify(UrlCompareType.IgnoreQueryEndsWith, "/Request")]
        public static RequestListPage AttachRequestListPage(this IWebDriver driver)
        {
            driver.WaitForUrl(UrlCompareType.IgnoreQueryEndsWith, "/Request");
            return new RequestListPage(driver);
        }
    }
}
