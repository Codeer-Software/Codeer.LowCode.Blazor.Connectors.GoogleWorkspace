using Codeer.LowCode.Blazor.Extras.SeleniumDrivers;
using Codeer.LowCode.Blazor.SeleniumDrivers;
using OpenQA.Selenium;
using Selenium.StandardControls;
using Selenium.StandardControls.PageObjectUtility;
using Selenium.StandardControls.TestAssistant.GeneratorToolKit;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.PageObject
{
    //連絡 (Example/Design/Modules/Note.mod.json)。キーの列 NoteId はコネクターが採番する。本文は Extras の RichTextField (メンションの通知を Google Chat に出す)
    public class NoteDetailLayout : ComponentBase
    {
        public LinkFieldDriver<ProjectListLayout, ProjectSearchLayout> Project => this.GetField("Project").Wait();
        public TextFieldDriver Title => this.GetField("Title").Wait();
        public RichTextFieldDriver Body => this.GetField("Body").Wait();
        public SubmitButtonFieldDriver SubmitButton => this.GetField("SubmitButton").Wait();

        public NoteDetailLayout(IWebElement element) : base(element) { }

        public static implicit operator NoteDetailLayout(ElementFinder finder) => finder.Find<NoteDetailLayout>();
    }

    public class NoteListLayout : ListLayoutBase
    {
        public TextFieldDriver Title => this.GetField("Title").Wait();

        public NoteListLayout(IWebElement element) : base(element) { }

        public static implicit operator NoteListLayout(ElementFinder finder) => finder.Find<NoteListLayout>();
    }

    public class NoteSearchLayout : ComponentBase
    {
        public TextFieldSearchDriver Title => this.GetField("Title").Wait();

        public NoteSearchLayout(IWebElement element) : base(element) { }

        public static implicit operator NoteSearchLayout(ElementFinder finder) => finder.Find<NoteSearchLayout>();
    }

    public class NoteDetailPage : DetailPage<NoteDetailLayout>
    {
        public NoteDetailPage(IWebDriver driver) : base(driver) { }
    }

    public class NoteListPage : ListPage<NoteListLayout, NoteSearchLayout>
    {
        public NoteListPage(IWebDriver driver) : base(driver) { }
    }

    public static class NotePageExtensions
    {
        [PageObjectIdentify(UrlCompareType.Contains, "/Note/")]
        public static NoteDetailPage AttachNoteDetailPage(this IWebDriver driver)
        {
            driver.WaitForUrl(UrlCompareType.Contains, "/Note/");
            return new NoteDetailPage(driver);
        }

        [PageObjectIdentify(UrlCompareType.IgnoreQueryEndsWith, "/Note")]
        public static NoteListPage AttachNoteListPage(this IWebDriver driver)
        {
            driver.WaitForUrl(UrlCompareType.IgnoreQueryEndsWith, "/Note");
            return new NoteListPage(driver);
        }
    }
}
