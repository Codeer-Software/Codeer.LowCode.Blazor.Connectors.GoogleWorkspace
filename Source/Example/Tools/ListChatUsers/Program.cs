using System.Text;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;

// Google Chat の通知の宛先に使う、利用者のリソース名 (users/数字) を一覧にする。
// Chat アプリの鍵で、Chat アプリの入っている DM とスペースのメンバーを読む (読むだけ。投稿はしない)。
// 出るのは、Chat アプリをインストールして DM を開いた人と、Chat アプリの入っているスペースのメンバーだけ。メールアドレスは出ない (Google が返さない)。
// 使い方: ListChatUsers [サービス アカウントの JSON の鍵のファイル]
// 鍵のファイルを書かなければ、環境変数 GoogleChat__ServiceAccountKeyFile (Example のアプリと同じ) を使う。
// 環境変数 GoogleChat__ApiUrl・GoogleChat__TokenUrl があれば、その URL につなぐ (モックで試すとき)。
// 出力はタブ区切り (利用者・表示名・DM・スペース)。スプレッドシートに貼り付けられる。
if (1 < args.Length || args is ["-h" or "--help" or "/?"])
{
    Console.Error.WriteLine("使い方: ListChatUsers [サービス アカウントの JSON の鍵のファイル]");
    return 2;
}

var keyFile = args.Length == 1 ? args[0] : Environment.GetEnvironmentVariable("GoogleChat__ServiceAccountKeyFile");
if (string.IsNullOrWhiteSpace(keyFile))
{
    Console.Error.WriteLine("鍵のファイルがありません (引数か、環境変数 GoogleChat__ServiceAccountKeyFile)。");
    return 1;
}

var settings = new GoogleChatSettings { ServiceAccountKeyFile = keyFile };
if (Environment.GetEnvironmentVariable("GoogleChat__ApiUrl") is { Length: > 0 } apiUrl) settings.ApiUrl = apiUrl;
if (Environment.GetEnvironmentVariable("GoogleChat__TokenUrl") is { Length: > 0 } tokenUrl) settings.TokenUrl = tokenUrl;

List<GoogleChatMember> members;
try
{
    members = await new GoogleChatMembers(settings).ListAsync();
}
catch (GoogleWorkspaceException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

Console.OutputEncoding = Encoding.UTF8;
//タブ区切りの 1 項目 (表示名に入ったタブ・改行は空白にする)
static string Cell(string text) => string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c));

Console.WriteLine("利用者\t表示名\tDM\tスペース");
var users = members.GroupBy(e => e.UserResourceName, StringComparer.Ordinal)
    .Select(g => new
    {
        User = g.Key,
        DisplayName = g.Select(e => e.DisplayName).FirstOrDefault(e => e.Length != 0) ?? string.Empty,
        HasDirectMessage = g.Any(e => e.IsDirectMessage),
        Spaces = g.Where(e => !e.IsDirectMessage).Select(e => e.SpaceDisplayName.Length != 0 ? $"{e.SpaceDisplayName} ({e.SpaceName})" : e.SpaceName).Distinct(StringComparer.Ordinal).ToList(),
    })
    .OrderBy(e => e.DisplayName, StringComparer.Ordinal).ThenBy(e => e.User, StringComparer.Ordinal)
    .ToList();
foreach (var user in users)
    Console.WriteLine($"{user.User}\t{Cell(user.DisplayName)}\t{(user.HasDirectMessage ? "あり" : "なし")}\t{Cell(string.Join("、", user.Spaces))}");

Console.Error.WriteLine();
Console.Error.WriteLine($"{users.Count} 人 (DM あり {users.Count(e => e.HasDirectMessage)} 人)。");
if (users.Any(e => !e.HasDirectMessage))
    Console.Error.WriteLine("DM が「なし」の人には、DM の通知 (メンションの通知) を送れません。本人が Chat アプリをインストールして DM を開くと「あり」になります。");
if (users.Count == 0)
    Console.Error.WriteLine("Chat アプリをインストールした人も、Chat アプリの入っているスペースもありません。");
return 0;
