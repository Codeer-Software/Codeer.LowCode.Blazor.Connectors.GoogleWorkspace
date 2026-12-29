using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// Chat アプリの入っている DM・スペースの、人のメンバー 1 人 (スペース 1 つにつき 1 件。同じ人が DM とスペースの両方に居れば 2 件)。
    /// </summary>
    /// <param name="UserResourceName">利用者のリソース名 ("users/数字")。<see cref="ChatDirect"/> とメンションの通知の宛先に使う値。</param>
    /// <param name="DisplayName">利用者の表示名 (Google が返さなければ空)。メールアドレスは返らない。</param>
    /// <param name="SpaceName">スペースのリソース名 ("spaces/…")。</param>
    /// <param name="IsDirectMessage">その人と Chat アプリの DM なら true (true の人には <see cref="ChatDirect"/> で送れる)。</param>
    /// <param name="SpaceDisplayName">スペースの表示名 (DM には無いので空)。</param>
    public sealed record GoogleChatMember(string UserResourceName, string DisplayName, string SpaceName, bool IsDirectMessage, string SpaceDisplayName);

    /// <summary>
    /// Chat アプリの入っている DM・スペースと、その人のメンバーを一覧にする (Chat アプリとして。サービス アカウント + chat.bot)。
    /// 通知の宛先に使う利用者のリソース名 ("users/数字") を調べるためのもの。メールアドレスでは宛先を指定できず、管理コンソールの利用者の ID も使えない (実測)。
    /// 出るのは、Chat アプリをインストールして DM を開いた人と、Chat アプリの入っているスペースのメンバーだけ。
    /// 設定で使うのは鍵・TimeoutSeconds・ApiUrl・TokenUrl (AllowedSpaces と AllowedLinkOrigins は見ない)。失敗は <see cref="GoogleWorkspaceException"/>。
    /// </summary>
    public sealed class GoogleChatMembers
    {
        //1 回の要求で求める件数 (Chat API の上限)
        const int PageSize = 1000;
        //続きのページをたどる上限 (応答が続きを返し続けたときに止める)
        const int MaxPages = 1000;

        static readonly Regex UserPattern = new("^users/[0-9]{1,30}\\z", RegexOptions.CultureInvariant);
        static readonly Regex SpacePattern = new("^spaces/[A-Za-z0-9_-]{1,100}\\z", RegexOptions.CultureInvariant);

        const string Owner = "Google Chat settings";

        readonly GoogleClient _client;

        //テストで待ち時間を差し替える口
        internal Func<TimeSpan, CancellationToken, Task> Delay
        {
            get => _client.Delay;
            set => _client.Delay = value;
        }

        public GoogleChatMembers(GoogleChatSettings settings)
            : this(settings, null)
        {
        }

        /// <param name="handler">HTTP の送信を差し替えるとき (テスト)。null なら既定。</param>
        internal GoogleChatMembers(GoogleChatSettings settings, HttpMessageHandler? handler)
        {
            ArgumentNullException.ThrowIfNull(settings);
            var account = GoogleServiceAccount.Create(Owner, settings.ServiceAccountEmail, settings.PrivateKey, settings.ServiceAccountKeyFile);
            //鍵を読んだ後の設定の誤りで、読んだ鍵を残さない
            try
            {
                if (settings.TimeoutSeconds <= 0 || int.MaxValue / 1000 < settings.TimeoutSeconds) throw new GoogleWorkspaceException($"{Owner}: TimeoutSeconds must be a positive integer.");
                _client = new GoogleClient(account, GoogleChatSettings.Scope,
                    GoogleEndpoints.Validate(Owner, nameof(settings.ApiUrl), settings.ApiUrl ?? string.Empty, true),
                    GoogleEndpoints.Validate(Owner, nameof(settings.TokenUrl), settings.TokenUrl ?? string.Empty, false),
                    settings.TimeoutSeconds, "Google Chat", handler);
            }
            catch
            {
                account.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Chat アプリの入っている DM・スペース (spaces.list) を引き、それぞれの人のメンバー (spaces.members.list) を返す。
        /// 並びは、DM が先、次にスペースの表示名、同じスペースの中は利用者の表示名の順。Chat アプリ自身と、人でないメンバーは入らない。
        /// </summary>
        public async Task<List<GoogleChatMember>> ListAsync(CancellationToken cancellationToken = default)
        {
            var result = new List<GoogleChatMember>();
            foreach (var space in await ReadAllAsync("v1/spaces", "spaces", cancellationToken))
            {
                var spaceName = Text(space, "name");
                //応答の値を URL に入れるので、形を確かめる
                if (!SpacePattern.IsMatch(spaceName)) continue;
                var isDirectMessage = Text(space, "spaceType") == "DIRECT_MESSAGE";
                var spaceDisplayName = Text(space, "displayName");
                foreach (var membership in await ReadAllAsync("v1/" + spaceName + "/members", "memberships", cancellationToken))
                {
                    if (!membership.TryGetProperty("member", out var member) || member.ValueKind != JsonValueKind.Object) continue;
                    if (Text(member, "type") != "HUMAN") continue;
                    var user = Text(member, "name");
                    if (!UserPattern.IsMatch(user)) continue;
                    result.Add(new GoogleChatMember(user, Text(member, "displayName"), spaceName, isDirectMessage, spaceDisplayName));
                }
            }
            return result
                .OrderBy(e => e.IsDirectMessage ? 0 : 1)
                .ThenBy(e => e.SpaceDisplayName, StringComparer.Ordinal).ThenBy(e => e.SpaceName, StringComparer.Ordinal)
                .ThenBy(e => e.DisplayName, StringComparer.Ordinal).ThenBy(e => e.UserResourceName, StringComparer.Ordinal)
                .ToList();
        }

        //一覧の全部のページを読む。実物は、中身が空で nextPageToken だけのページを返すことがある (実測) ので、件数でなく nextPageToken が無くなるまでたどる
        async Task<List<JsonElement>> ReadAllAsync(string path, string property, CancellationToken cancellationToken)
        {
            var items = new List<JsonElement>();
            string? pageToken = null;
            for (var page = 0; page < MaxPages; page++)
            {
                var url = path + "?pageSize=" + PageSize.ToString(CultureInfo.InvariantCulture) + (pageToken == null ? string.Empty : "&pageToken=" + Uri.EscapeDataString(pageToken));
                using var json = await _client.SendAsync(HttpMethod.Get, url, null, true, cancellationToken);
                //2xx でも JSON のオブジェクトでない応答 (手前のプロキシが 200 で返す別の本文など) を、「0 件」にしない
                if (json == null || json.RootElement.ValueKind != JsonValueKind.Object)
                    throw new GoogleWorkspaceException($"Google Chat: the response of the list '{path}' was not the expected JSON.", GoogleWorkspaceErrorKind.Unknown);
                if (json.RootElement.TryGetProperty(property, out var array) && array.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in array.EnumerateArray())
                        if (item.ValueKind == JsonValueKind.Object) items.Add(item.Clone());
                }
                pageToken = Text(json.RootElement, "nextPageToken");
                if (pageToken.Length == 0) return items;
            }
            throw new GoogleWorkspaceException($"Google Chat: the list '{path}' did not end within {MaxPages.ToString(CultureInfo.InvariantCulture)} pages.", GoogleWorkspaceErrorKind.Unknown);
        }

        static string Text(JsonElement element, string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
    }
}
