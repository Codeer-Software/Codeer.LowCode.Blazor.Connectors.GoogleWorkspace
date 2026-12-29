using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// Google Chat に通知を送る (Chat アプリとして。サービス アカウント + chat.bot)。
    /// ダイレクト メッセージは spaces:findDirectMessage で本人と Chat アプリの既存の DM を引いて投稿する。スペースは設定で許可したものだけ。
    /// 投稿には requestId と messageId を付ける (送り直しても重ならない・応答を受け取れなかったときに投稿を確かめられる)。
    /// 本文の書式は Chat 構文 (markupSyntax = MARKUP_SYNTAX_CHAT) を指定する。指定しないと Chat アプリの構成の「マークアップ構文」に従い、
    /// 新しく作ったアプリの既定 (Markdown) では、題とリンクの間の改行が空白になり、題の中の [文字](URL) が宛先の見えないリンクになる (実測)。
    /// 設定の誤りは new で GoogleWorkspaceException。<see cref="SendAsync"/> は例外を投げず、結果 (Sent / Failed / Unknown) で返す。
    /// 同時に呼ばれてよい (トークンは持ち回る)。
    /// </summary>
    public sealed class GoogleChatNotifier : IGoogleChatNotifier
    {
        /// <summary>本文の上限 (バイト。Google Chat の上限)。</summary>
        internal const int MaxTextBytes = 32000;

        /// <summary>本文の書式 (Chat 構文)。Chat アプリの構成の既定に左右されないように、投稿ごとに指定する。</summary>
        internal const string MarkupSyntax = "MARKUP_SYNTAX_CHAT";

        static readonly Regex UserPattern = new("^users/[0-9]{1,30}\\z", RegexOptions.CultureInvariant);
        static readonly Regex SpacePattern = new("^spaces/[A-Za-z0-9_-]{1,100}\\z", RegexOptions.CultureInvariant);
        static readonly Regex MessageIdPattern = new("^client-[a-z0-9-]{1,56}\\z", RegexOptions.CultureInvariant);

        const string Owner = "Google Chat settings";

        readonly GoogleClient _client;
        readonly HashSet<string> _allowedSpaces;
        readonly HashSet<string> _allowedOrigins;

        //テストで待ち時間を差し替える口
        internal Func<TimeSpan, CancellationToken, Task> Delay
        {
            get => _client.Delay;
            set => _client.Delay = value;
        }

        public GoogleChatNotifier(GoogleChatSettings settings)
            : this(settings, null)
        {
        }

        /// <param name="handler">HTTP の送信を差し替えるとき (テスト)。null なら既定。</param>
        internal GoogleChatNotifier(GoogleChatSettings settings, HttpMessageHandler? handler)
        {
            ArgumentNullException.ThrowIfNull(settings);
            var account = GoogleServiceAccount.Create(Owner, settings.ServiceAccountEmail, settings.PrivateKey, settings.ServiceAccountKeyFile);
            //鍵を読んだ後の設定の誤りで、読んだ鍵を残さない
            try
            {
                if (settings.TimeoutSeconds <= 0 || int.MaxValue / 1000 < settings.TimeoutSeconds) throw new GoogleWorkspaceException($"{Owner}: TimeoutSeconds must be a positive integer.");
                _allowedSpaces = new HashSet<string>(StringComparer.Ordinal);
                var number = 0;
                foreach (var space in settings.AllowedSpaces ?? new())
                {
                    number++;
                    if (space == null || !SpacePattern.IsMatch(space))
                        throw new GoogleWorkspaceException($"{Owner}: the entry {number} of AllowedSpaces is not a space name (spaces/...).");
                    _allowedSpaces.Add(space);
                }
                _allowedOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                number = 0;
                foreach (var origin in settings.AllowedLinkOrigins ?? new())
                {
                    number++;
                    if (origin == null || !Uri.TryCreate(origin.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
                        !string.IsNullOrEmpty(uri.UserInfo) || uri.AbsolutePath != "/" || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                        throw new GoogleWorkspaceException($"{Owner}: the entry {number} of AllowedLinkOrigins is not an https origin (https://host[:port]).");
                    _allowedOrigins.Add(uri.GetLeftPart(UriPartial.Authority));
                }
                if (_allowedOrigins.Count == 0) throw new GoogleWorkspaceException($"{Owner}: AllowedLinkOrigins needs at least one https origin of the links in the notifications.");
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

        static GoogleChatNotificationResult Failed(string reason, bool retryable = false) => new(GoogleChatNotificationStatus.Failed, null, reason, retryable);

        /// <summary>送る前に断る理由 (送れるなら null)。本文も返す。</summary>
        (string? Reason, string Text) Validate(GoogleChatNotification notification)
        {
            if (notification.RequestId == Guid.Empty || notification.MessageId == null || !MessageIdPattern.IsMatch(notification.MessageId))
                return (GoogleChatReasonCodes.InvalidMessageId, string.Empty);
            string? mention = null;
            switch (notification.Destination)
            {
                case ChatDirect direct:
                    if (direct.UserResourceName == null || !UserPattern.IsMatch(direct.UserResourceName)) return (GoogleChatReasonCodes.InvalidDestination, string.Empty);
                    break;
                case ChatSpace space:
                    if (space.SpaceName == null || !SpacePattern.IsMatch(space.SpaceName)) return (GoogleChatReasonCodes.InvalidDestination, string.Empty);
                    if (!_allowedSpaces.Contains(space.SpaceName)) return (GoogleChatReasonCodes.SpaceNotAllowed, string.Empty);
                    if (space.MentionUserName != null)
                    {
                        if (!UserPattern.IsMatch(space.MentionUserName)) return (GoogleChatReasonCodes.InvalidDestination, string.Empty);
                        mention = "<" + space.MentionUserName + "> ";
                    }
                    break;
                default:
                    return (GoogleChatReasonCodes.InvalidDestination, string.Empty);
            }
            var link = notification.DeepLink;
            if (link == null || !link.IsAbsoluteUri || link.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(link.UserInfo) ||
                !_allowedOrigins.Contains(link.GetLeftPart(UriPartial.Authority)))
                return (GoogleChatReasonCodes.LinkNotAllowed, string.Empty);
            //Topic は定型文。メンション・リンクの書式 (< >) と、改行以外の制御文字は使わない
            //(Chat 構文では * _ ~ ` が太字などの書式になり、URL らしい文字はリンクになる。どちらも文字と宛先は見えるので、断らない)
            var topic = notification.Topic;
            if (string.IsNullOrWhiteSpace(topic) || topic.Any(c => (char.IsControl(c) && c != '\n') || c is '<' or '>'))
                return (GoogleChatReasonCodes.InvalidTopic, string.Empty);
            var text = mention + topic + "\n" + link.AbsoluteUri;
            if (MaxTextBytes < Encoding.UTF8.GetByteCount(text)) return (GoogleChatReasonCodes.MessageTooLarge, string.Empty);
            return (null, text);
        }

        /// <summary>
        /// 通知を 1 つ送る。例外を投げない。
        /// 送る前の確かめ (宛先の形・許可したスペース・リンク・本文の大きさ・ID の形) に合わなければ Failed。DM が無ければ Failed (DirectMessageNotFound。共有のスペースへ回さない)。
        /// 429 は待ってやり直す。投稿を送ったあと応答を受け取れなかった・5xx なら、messageId で投稿を読んで確かめ、あれば Sent、無い / 確かめられなければ Unknown。
        /// 400 で断られたときも投稿を読む (同じ MessageId の投稿が既にあると、実物は 400 を返す)。あれば Sent、無ければ Failed (Rejected)。
        /// 成功 (2xx) でも、応答に投稿の名前が無ければ (途中のプロキシが返した別の本文など)、送れたことにせずに、同じに投稿を読んで確かめる。
        /// DM を引く応答にスペースの名前が無ければ、Failed (ServiceUnavailable。後で送り直してよい)。
        /// 無いスペース・Chat アプリのいないスペースは、実物では 404 でなく 403 なので Failed (Forbidden)。スペースの ID の形が合わなければ Failed (Rejected)。
        /// </summary>
        public async Task<GoogleChatNotificationResult> SendAsync(GoogleChatNotification notification, CancellationToken cancellationToken = default)
        {
            if (notification == null) return Failed(GoogleChatReasonCodes.InvalidDestination);
            var (reason, text) = Validate(notification);
            if (reason != null) return Failed(reason);

            //宛先のスペース
            string space;
            try
            {
                space = notification.Destination is ChatDirect direct ? await FindDirectMessageAsync(direct.UserResourceName, cancellationToken) : ((ChatSpace)notification.Destination).SpaceName;
            }
            catch (OperationCanceledException)
            {
                return Failed(GoogleChatReasonCodes.Canceled, true);
            }
            catch (GoogleWorkspaceException e)
            {
                return e.Kind switch
                {
                    GoogleWorkspaceErrorKind.NotFound => Failed(GoogleChatReasonCodes.DirectMessageNotFound),
                    _ => NotSent(e),
                };
            }
            catch (Exception)
            {
                //想定していない失敗 (投稿はまだ送っていない)
                return Failed(GoogleChatReasonCodes.ServiceUnavailable, true);
            }
            if (space.Length == 0 || !SpacePattern.IsMatch(space)) return Failed(GoogleChatReasonCodes.DirectMessageNotFound);

            //投稿
            var url = "v1/" + space + "/messages?requestId=" + notification.RequestId.ToString("D") + "&messageId=" + notification.MessageId;
            try
            {
                using var json = await _client.SendAsync(HttpMethod.Post, url, new JsonObject { ["text"] = text, ["markupSyntax"] = MarkupSyntax }, false, cancellationToken);
                if (NameOf(json) is { } name) return new GoogleChatNotificationResult(GoogleChatNotificationStatus.Sent, name, null, false);
                //2xx でも、投稿の名前が無い応答 (手前のプロキシが 200 で返す別の本文など) は、送れたことにしない。投稿を読んで確かめる
                return await ConfirmAsync(space, notification.MessageId, null, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                //送ったかどうか分からない (同じ ID で送り直せば重ならない)
                return new GoogleChatNotificationResult(GoogleChatNotificationStatus.Unknown, null, GoogleChatReasonCodes.Canceled, true);
            }
            catch (GoogleWorkspaceException e) when (e.Kind is GoogleWorkspaceErrorKind.WriteResultUnknown or GoogleWorkspaceErrorKind.Conflict)
            {
                //応答を受け取れなかった・同じ messageId の投稿が既にある (409): 投稿を読んで確かめる
                return await ConfirmAsync(space, notification.MessageId, null, cancellationToken);
            }
            catch (GoogleWorkspaceException e) when (e.Kind == GoogleWorkspaceErrorKind.InvalidRequest && (int?)e.StatusCode == 400)
            {
                //実物は、同じ messageId の投稿が既にあるとき (requestId が別) に、409 でなく 400 を返す (実測)。ほかの 400 と見分けられないので、投稿を読む。
                //あれば Sent。無ければ、この要求は断られていて投稿もできていない
                return await ConfirmAsync(space, notification.MessageId, Failed(GoogleChatReasonCodes.Rejected), cancellationToken);
            }
            catch (GoogleWorkspaceException e)
            {
                return e.Kind == GoogleWorkspaceErrorKind.NotFound ? Failed(GoogleChatReasonCodes.SpaceNotFound) : NotSent(e);
            }
            catch (Exception)
            {
                //想定していない失敗。送ったかどうか分からない
                return new GoogleChatNotificationResult(GoogleChatNotificationStatus.Unknown, null, GoogleChatReasonCodes.NotConfirmed, true);
            }
        }

        //送っていない失敗の結果
        static GoogleChatNotificationResult NotSent(GoogleWorkspaceException e) => e.Kind switch
        {
            GoogleWorkspaceErrorKind.Authentication => Failed(GoogleChatReasonCodes.Authentication),
            GoogleWorkspaceErrorKind.Forbidden => Failed(GoogleChatReasonCodes.Forbidden),
            GoogleWorkspaceErrorKind.ServiceUnavailable when (int?)e.StatusCode == 429 => Failed(GoogleChatReasonCodes.Throttled, true),
            GoogleWorkspaceErrorKind.ServiceUnavailable => Failed(GoogleChatReasonCodes.ServiceUnavailable, true),
            GoogleWorkspaceErrorKind.NotFound => Failed(GoogleChatReasonCodes.SpaceNotFound),
            _ => Failed(GoogleChatReasonCodes.Rejected),
        };

        //本人と Chat アプリの DM (spaces:findDirectMessage)。無ければ NotFound の例外
        async Task<string> FindDirectMessageAsync(string user, CancellationToken cancellationToken)
        {
            using var json = await _client.SendAsync(HttpMethod.Get, "v1/spaces:findDirectMessage?name=" + Uri.EscapeDataString(user), null, true, cancellationToken);
            //2xx でも、スペースの名前が無い応答 (手前のプロキシが 200 で返す別の本文など) は、「DM が無い」にしない (無い DM は、Google が 404 で答える)
            return NameOf(json) ?? throw new GoogleWorkspaceException("Google Chat: the response of Google was not the expected JSON (no name of the space).", GoogleWorkspaceErrorKind.ServiceUnavailable);
        }

        //応答の name (スペース・投稿のリソース名)。JSON のオブジェクトでない応答・name の無い応答は null
        static string? NameOf(JsonDocument? json)
            => json != null && json.RootElement.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String && name.GetString() is { Length: > 0 } text ? text : null;

        //messageId で投稿を読む。あれば Sent、読めなければ Unknown。投稿が無いと分かったときは absent (null なら Unknown)。
        //実物は、無い投稿を読むと 404 でなく 403 を返す (実測。権限が無いときと同じ応答)。
        //スペースの ID の形が合わないときは、投稿も読み出しも 400 で断られる (実測)。断られた宛先に投稿はできていないので、これも「無い」
        async Task<GoogleChatNotificationResult> ConfirmAsync(string space, string messageId, GoogleChatNotificationResult? absent, CancellationToken cancellationToken)
        {
            try
            {
                using var json = await _client.SendAsync(HttpMethod.Get, "v1/" + space + "/messages/" + messageId, null, true, cancellationToken);
                //投稿の名前が無い応答は、投稿を読めたことにしない (あるかどうか分からない)
                return NameOf(json) is { } name
                    ? new GoogleChatNotificationResult(GoogleChatNotificationStatus.Sent, name, null, false)
                    : new GoogleChatNotificationResult(GoogleChatNotificationStatus.Unknown, null, GoogleChatReasonCodes.NotConfirmed, true);
            }
            catch (GoogleWorkspaceException e) when (absent != null &&
                (e.Kind is GoogleWorkspaceErrorKind.NotFound or GoogleWorkspaceErrorKind.Forbidden || (e.Kind == GoogleWorkspaceErrorKind.InvalidRequest && (int?)e.StatusCode == 400)))
            {
                return absent;
            }
            catch (Exception)
            {
                return new GoogleChatNotificationResult(GoogleChatNotificationStatus.Unknown, null, GoogleChatReasonCodes.NotConfirmed, true);
            }
        }
    }
}
