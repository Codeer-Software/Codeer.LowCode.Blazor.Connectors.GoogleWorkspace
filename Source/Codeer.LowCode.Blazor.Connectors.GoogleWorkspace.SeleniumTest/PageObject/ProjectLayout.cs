using Codeer.LowCode.Blazor.SeleniumDrivers;
using OpenQA.Selenium;
using Selenium.StandardControls;
using Selenium.StandardControls.PageObjectUtility;
using Selenium.StandardControls.TestAssistant.GeneratorToolKit;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.PageObject
{
    //案件 (Example/Design/Modules/Project.mod.json)。Id は案件番号 (タブのキーの列 ProjectId。利用者が入れる)
    public class ProjectDetailLayout : ComponentBase
    {
        public IdFieldDriver Id => this.GetField("Id").Wait();
        public TextFieldDriver ProjectName => this.GetField("Name").Wait();
        public TextFieldDriver Owner => this.GetField("Owner").Wait();
        public TextFieldDriver Status => this.GetField("Status").Wait();
        public NumberFieldDriver Amount => this.GetField("Amount").Wait();
        public DateFieldDriver DueDate => this.GetField("DueDate").Wait();
        public ListFieldDriver<RequestListLayout> Requests => this.GetField("Requests").Wait();
        public SubmitButtonFieldDriver SubmitButton => this.GetField("SubmitButton").Wait();

        public ProjectDetailLayout(IWebElement element) : base(element) { }

        public static implicit operator ProjectDetailLayout(ElementFinder finder) => finder.Find<ProjectDetailLayout>();
    }

    public class ProjectListLayout : ListLayoutBase
    {
        public IdFieldDriver Id => this.GetField("Id").Wait();
        public TextFieldDriver ProjectName => this.GetField("Name").Wait();
        public TextFieldDriver Owner => this.GetField("Owner").Wait();
        public TextFieldDriver Status => this.GetField("Status").Wait();
        public NumberFieldDriver Amount => this.GetField("Amount").Wait();
        public DateFieldDriver DueDate => this.GetField("DueDate").Wait();

        public ProjectListLayout(IWebElement element) : base(element) { }

        public static implicit operator ProjectListLayout(ElementFinder finder) => finder.Find<ProjectListLayout>();
    }

    public class ProjectSearchLayout : ComponentBase
    {
        public TextFieldSearchDriver ProjectName => this.GetField("Name").Wait();
        public TextFieldSearchDriver Owner => this.GetField("Owner").Wait();
        public TextFieldSearchDriver Status => this.GetField("Status").Wait();

        public ProjectSearchLayout(IWebElement element) : base(element) { }

        public static implicit operator ProjectSearchLayout(ElementFinder finder) => finder.Find<ProjectSearchLayout>();
    }

    public class ProjectDetailPage : DetailPage<ProjectDetailLayout>
    {
        public ProjectDetailPage(IWebDriver driver) : base(driver) { }
    }

    public class ProjectListPage : ListPage<ProjectListLayout, ProjectSearchLayout>
    {
        public ProjectListPage(IWebDriver driver) : base(driver) { }
    }

    public static class ProjectPageExtensions
    {
        [PageObjectIdentify(UrlCompareType.Contains, "/Project/")]
        public static ProjectDetailPage AttachProjectDetailPage(this IWebDriver driver)
        {
            driver.WaitForUrl(UrlCompareType.Contains, "/Project/");
            return new ProjectDetailPage(driver);
        }

        [PageObjectIdentify(UrlCompareType.IgnoreQueryEndsWith, "/Project")]
        public static ProjectListPage AttachProjectListPage(this IWebDriver driver)
        {
            driver.WaitForUrl(UrlCompareType.IgnoreQueryEndsWith, "/Project");
            return new ProjectListPage(driver);
        }
    }
}
