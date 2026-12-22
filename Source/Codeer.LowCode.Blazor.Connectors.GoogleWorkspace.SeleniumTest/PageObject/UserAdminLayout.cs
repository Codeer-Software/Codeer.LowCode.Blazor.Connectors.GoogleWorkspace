using Codeer.LowCode.Blazor.SeleniumDrivers;
using OpenQA.Selenium;
using Selenium.StandardControls;
using Selenium.StandardControls.PageObjectUtility;
using Selenium.StandardControls.TestAssistant.GeneratorToolKit;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.PageObject
{
    //ユーザーの管理 (Example/Design/Modules/UserAdmin.mod.json)。ChatUser は、メンションの通知の宛先 (Google Chat の利用者のリソース名)
    public class UserAdminDetailLayout : ComponentBase
    {
        public TextFieldDriver UserName => this.GetField("ユーザー識別名").Wait();
        public TextFieldDriver DisplayName => this.GetField("表示名").Wait();
        public TextFieldDriver ChatUser => this.GetField("ChatUser").Wait();
        public PasswordFieldDriver Password => this.GetField("パスワード").Wait();
        public SubmitButtonFieldDriver SubmitButton => this.GetField("サブミットボタン").Wait();

        public UserAdminDetailLayout(IWebElement element) : base(element) { }

        public static implicit operator UserAdminDetailLayout(ElementFinder finder) => finder.Find<UserAdminDetailLayout>();
    }

    public class UserAdminListLayout : ListLayoutBase
    {
        public UserAdminListLayout(IWebElement element) : base(element) { }

        public static implicit operator UserAdminListLayout(ElementFinder finder) => finder.Find<UserAdminListLayout>();
    }

    //検索のレイアウトは無い (一覧のページの作成のボタンだけを使う)
    public class UserAdminSearchLayout : ComponentBase
    {
        public UserAdminSearchLayout(IWebElement element) : base(element) { }

        public static implicit operator UserAdminSearchLayout(ElementFinder finder) => finder.Find<UserAdminSearchLayout>();
    }

    public class UserAdminDetailPage : DetailPage<UserAdminDetailLayout>
    {
        public UserAdminDetailPage(IWebDriver driver) : base(driver) { }
    }

    public class UserAdminListPage : ListPage<UserAdminListLayout, UserAdminSearchLayout>
    {
        public UserAdminListPage(IWebDriver driver) : base(driver) { }
    }

    public static class UserAdminPageExtensions
    {
        [PageObjectIdentify(UrlCompareType.Contains, "/UserAdmin/")]
        public static UserAdminDetailPage AttachUserAdminDetailPage(this IWebDriver driver)
        {
            driver.WaitForUrl(UrlCompareType.Contains, "/UserAdmin/");
            return new UserAdminDetailPage(driver);
        }

        [PageObjectIdentify(UrlCompareType.IgnoreQueryEndsWith, "/UserAdmin")]
        public static UserAdminListPage AttachUserAdminListPage(this IWebDriver driver)
        {
            driver.WaitForUrl(UrlCompareType.IgnoreQueryEndsWith, "/UserAdmin");
            return new UserAdminListPage(driver);
        }
    }
}
