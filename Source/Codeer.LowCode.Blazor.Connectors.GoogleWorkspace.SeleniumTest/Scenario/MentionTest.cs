using Codeer.LowCode.Blazor.SeleniumDrivers;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Harness;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.PageObject;
using OpenQA.Selenium;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest.Scenario;

/// <summary>
/// メンションの通知を Google Chat に出す所の通し: 連絡 (Notes のタブ) の本文 (Extras の RichTextField) で人をメンションして保存すると、
/// Extras の MentionApi → 届け方 (GoogleChatMentionNotifier) → モックの Chat API に、その人と Chat アプリの DM への投稿が入る。
/// 足したユーザーと連絡の行は、そのテストで消す。
/// </summary>
public class MentionTest
{
    IWebDriver _driver = default!;
    readonly List<long> _users = new();
    readonly List<string> _notes = new();

    [SetUp]
    public void SetUp() => _driver = WebDriverManager.Driver;

    [TearDown]
    public void TearDown()
    {
        WebDriverManager.FailedCleanup();
        foreach (var id in _users) WebDriverManager.Server.Sql("DELETE FROM app_users WHERE id = $id", ("$id", id));
        _users.Clear();
        var mock = WebDriverManager.Mock;
        mock.Mock.EditSheet(MockServer.SpreadsheetId, MockServer.NotesSheet, s => s.Rows.RemoveAll(r => r.Count != 0 && r[0]?.Value is string key && _notes.Contains(key)));
        _notes.Clear();
    }

    [Test]
    public void 連絡でメンションして保存するとその人のChatのDMに通知が届く()
    {
        var mock = WebDriverManager.Mock;
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var name = "佐藤" + suffix;

        //メンションされる人を、ユーザーの管理の画面で作る (宛先は、Chat の利用者のリソース名)
        WebDriverManager.Navigate("/Main/UserAdmin");
        _driver.AttachUserAdminListPage().Create.Click();
        var user = _driver.AttachUserAdminDetailPage().Detail;
        user.UserName.Input.Edit("sato-" + suffix);
        user.DisplayName.Input.Edit(name);
        user.ChatUser.Input.Edit(MockServer.ChatUserWithDirectMessage);
        user.Password.Password.Edit("Pass-" + suffix);
        user.Password.PasswordConfirm.Edit("Pass-" + suffix);
        user.SubmitButton.Submit.Click();
        var userId = _driver.WaitUntil(() => WebDriverManager.Server.Sql("SELECT id FROM app_users WHERE user_name = $name", ("$name", "sato-" + suffix)))!;
        _users.Add((long)userId);
        WebDriverManager.Server.Sql("SELECT chat_user FROM app_users WHERE id = $id", ("$id", userId)).Is(MockServer.ChatUserWithDirectMessage);

        var title = "Selenium 連絡 " + suffix;
        var noteId = CreateNote(title, body => body.PickMention("佐藤", name));

        //投稿は、その人と Chat アプリの DM に 1 つ。本文は、送った人の名前の入った題と、連絡の画面のリンク (Example の appsettings.json の GoogleChatMention のまま)
        var message = _driver.WaitUntil(() => mock.Mock.Messages.FirstOrDefault(e => e.Text.Contains(noteId, StringComparison.Ordinal)))!;
        message.Space.Is(MockServer.DirectMessageSpace);
        message.Text.Is($"管理者 さんが、連絡であなたをメンションしました\nhttps://localhost:7137/Main/Note/{noteId}");
        message.MarkupSyntax.Is("MARKUP_SYNTAX_CHAT");
        //本文 (HTML) は、スプレッドシートのセルに文字のまま入る。メンションは、ユーザーの Id の印
        var saved = (string)mock.FindRow(MockServer.NotesSheet, noteId)![3]!;
        saved.Contains($"data-mention-id=\"{userId}\"").IsTrue();
        saved.Contains("確認をお願いします").IsTrue();
        mock.Mock.Messages.Count(e => e.Text.Contains(noteId, StringComparison.Ordinal)).Is(1);
    }

    [Test]
    public void DMを開いていない人がいても保存は成功してほかの人には届き理由はサーバーのログに出る()
    {
        var mock = WebDriverManager.Mock;
        var suffix = Guid.NewGuid().ToString("N")[..6];
        //Chat アプリとの DM がある人・無い人・宛先 (Chat の利用者) が空の人
        var reachable = AddUser("tanaka-" + suffix, "田中" + suffix, "users/100000000000000000002");
        var noDm = AddUser("suzuki-" + suffix, "鈴木" + suffix, MockServer.ChatUserWithoutDirectMessage);
        var noAddress = AddUser("kato-" + suffix, "加藤" + suffix, null);

        var noteId = CreateNote("Selenium 連絡 " + suffix, body =>
        {
            body.PickMention("鈴木", "鈴木" + suffix);
            body.PickMention("田中", "田中" + suffix);
            body.PickMention("加藤", "加藤" + suffix);
        });

        //DM のある人には届く
        var message = _driver.WaitUntil(() => mock.Mock.Messages.FirstOrDefault(e => e.Text.Contains(noteId, StringComparison.Ordinal)))!;
        message.Space.Is("spaces/mock-dm-0002");
        //DM の無い人は、送れなかった理由がサーバーのログに出る (画面には出ない)
        var expected = $"Mention notification by 'GoogleChat' to user '{noDm}' failed: Failed: Google Chat: DirectMessageNotFound";
        _driver.WaitUntil(() => WebDriverManager.Server.Log.Contains(expected, StringComparison.Ordinal)).IsTrue();
        //宛先が空の人は、届け方が呼ばれない
        WebDriverManager.Server.Log.Contains($"to user '{noAddress}'", StringComparison.Ordinal).IsFalse();
        WebDriverManager.Server.Log.Contains($"to user '{reachable}' failed", StringComparison.Ordinal).IsFalse();
        mock.Mock.Messages.Count(e => e.Text.Contains(noteId, StringComparison.Ordinal)).Is(1);
        mock.FindRow(MockServer.NotesSheet, noteId).IsNotNull();
    }

    [Test]
    public async Task 連絡のタブもChatの設定も無いアプリでもほかの画面は動く()
    {
        //連絡を足す前からの使い方: 接続文字列のタブは案件と依頼だけ・Google Chat の設定なし
        var mock = WebDriverManager.Mock;
        using var server = await AppServer.StartAsync(mock.ConnectionString(sheets: "Projects:101:ProjectId,Requests:102:OperationId"));
        var driver = WebDriverManager.CreateChrome();
        try
        {
            driver.Url = server.BaseUrl;
            driver.AttachLoginForm().Login("admin", "admin");
            driver.WaitUntil(() => !driver.Url.Contains("login.html", StringComparison.OrdinalIgnoreCase));

            WebDriverManager.Navigate(driver, server.BaseUrl, "/Main/Project");
            var projects = driver.AttachProjectListPage();
            driver.WaitUntil(() => projects.List.Items.Count == 3);
            WebDriverManager.Navigate(driver, server.BaseUrl, "/Main/Request");
            var requests = driver.AttachRequestListPage();
            driver.WaitUntil(() => requests.List.Items.Count >= 2);

            //連絡の画面だけが、表が無いことを伝える
            var message = driver.WaitErrorMessage(() => driver.Url = server.BaseUrl + "/Main/Note");
            message.Contains("table 'Notes' is not in Sheets of the connection string").IsTrue();
            //読み出しの失敗は、要求の Id (本番の設定で画面に出る Id) と例外の文言を結ぶ行がサーバーのログに出る
            driver.WaitUntil(() => System.Text.RegularExpressions.Regex.IsMatch(server.Log, @"Request failed\. TraceIdentifier=\S+ \S+: .*table 'Notes' is not in Sheets"));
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

    //連絡を新しく作って保存し、採番されたキー (タブの NoteId) を返す
    string CreateNote(string title, Action<Codeer.LowCode.Blazor.Extras.SeleniumDrivers.RichTextFieldDriver> mention)
    {
        var mock = WebDriverManager.Mock;
        WebDriverManager.Navigate("/Main/Note");
        _driver.AttachNoteListPage().Create.Click();
        var create = _driver.AttachNoteDetailPage().Detail;
        create.Project.Search.Click();
        _driver.WaitUntil(() => create.Project.LinkList.Items.Count >= 3);
        var list = create.Project.LinkList.Items;
        Enumerable.Range(0, list.Count).Select(i => list.GetItem(i)).First(e => e.Id.Element.Text == "000032").ProjectName.Element.DoubleClick();
        _driver.WaitUntil(() => create.Project.Input.Text == "倉庫照明交換");
        create.Title.Input.Edit(title);
        create.Body.TypeText("確認をお願いします");
        mention(create.Body);
        create.SubmitButton.Submit.Click();

        var row = _driver.WaitUntil(() => mock.Rows(MockServer.NotesSheet).FirstOrDefault(e => e.Count > 2 && Equals(e[2], title)))!;
        var noteId = (string)row[0]!;
        _notes.Add(noteId);
        Guid.TryParse(noteId, out _).IsTrue();
        row[1].Is("000032");
        return noteId;
    }

    //ログインしないユーザーを DB に足して、Id を返す
    long AddUser(string userName, string displayName, string? chatUser)
    {
        WebDriverManager.Server.Sql("INSERT INTO app_users (user_name, name, chat_user) VALUES ($user, $name, $chat)", ("$user", userName), ("$name", displayName), ("$chat", chatUser));
        var id = (long)WebDriverManager.Server.Sql("SELECT id FROM app_users WHERE user_name = $user", ("$user", userName))!;
        _users.Add(id);
        return id;
    }
}
