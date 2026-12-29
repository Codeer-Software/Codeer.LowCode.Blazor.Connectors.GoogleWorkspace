namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>Google Chat の通知の宛先。<see cref="ChatDirect"/> (本人へのダイレクト メッセージ) か <see cref="ChatSpace"/> (設定で許可したスペース)。</summary>
    public abstract record ChatDestination
    {
        private protected ChatDestination() { }
    }

    /// <summary>
    /// 利用者 1 人へのダイレクト メッセージ (Chat アプリと本人の DM)。宛先は Chat の利用者のリソース名 "users/数字" だけ (メールアドレスは受け付けない)。
    /// 本人がまだ Chat アプリとの DM を開いていなければ送れない (共有のスペースへ回さない)。
    /// </summary>
    public sealed record ChatDirect(string UserResourceName) : ChatDestination;

    /// <summary>スペースへの投稿。スペースは設定 (<see cref="GoogleChatSettings.AllowedSpaces"/>) に書いたものだけ。MentionUserName ("users/数字") があれば先頭でメンションする。</summary>
    public sealed record ChatSpace(string SpaceName, string? MentionUserName = null) : ChatDestination;

    /// <summary>
    /// 送る通知 1 つ。本文は Topic (定型文) と DeepLink (設定で許可したオリジンの https のリンク) だけ。
    /// RequestId と MessageId は、送り直すときも同じ値を使う (同じ通知を重ねて投稿しない・届いたかを確かめる)。
    /// MessageId は "client-" で始まり、英小文字・数字・ハイフンだけの 63 文字まで (同じスペースの中で一意)。
    /// </summary>
    public sealed record GoogleChatNotification(ChatDestination Destination, string Topic, Uri DeepLink, Guid RequestId, string MessageId);

    /// <summary>送った結果。</summary>
    public enum GoogleChatNotificationStatus
    {
        /// <summary>Google Chat が投稿を受け付けた (既読かどうかではない)。</summary>
        Sent,
        /// <summary>送らなかった・断られた (理由は ReasonCode)。</summary>
        Failed,
        /// <summary>送ったが、受け付けられたかを確かめられなかった。同じ RequestId・MessageId で送り直せば重ならない。</summary>
        Unknown,
    }

    /// <summary>
    /// 送った結果。MessageName は投稿のリソース名 (spaces/…/messages/…。Sent のとき)。
    /// ReasonCode は Failed・Unknown の理由 (<see cref="GoogleChatReasonCodes"/>)。Retryable は、同じ通知を後で送り直すと通る見込みがあるか。
    /// </summary>
    public sealed record GoogleChatNotificationResult(GoogleChatNotificationStatus Status, string? MessageName, string? ReasonCode, bool Retryable);

    /// <summary>Google Chat に通知を送る。例外を投げず、結果で返す。</summary>
    public interface IGoogleChatNotifier
    {
        Task<GoogleChatNotificationResult> SendAsync(GoogleChatNotification notification, CancellationToken cancellationToken = default);
    }

    /// <summary><see cref="GoogleChatNotificationResult.ReasonCode"/> の値。</summary>
    public static class GoogleChatReasonCodes
    {
        /// <summary>宛先の形が違う ("users/数字"・"spaces/…" でない)。</summary>
        public const string InvalidDestination = "InvalidDestination";
        /// <summary>設定で許可していないスペース。</summary>
        public const string SpaceNotAllowed = "SpaceNotAllowed";
        /// <summary>リンクが https でない・許可していないオリジン。</summary>
        public const string LinkNotAllowed = "LinkNotAllowed";
        /// <summary>Topic が空・使えない文字 (改行以外の制御文字・&lt; &gt;) を含む。</summary>
        public const string InvalidTopic = "InvalidTopic";
        /// <summary>RequestId が空・MessageId の形が違う。</summary>
        public const string InvalidMessageId = "InvalidMessageId";
        /// <summary>本文が 32,000 バイトを超える。</summary>
        public const string MessageTooLarge = "MessageTooLarge";
        /// <summary>本人と Chat アプリの DM が無い (本人が Chat アプリを開いていない)。</summary>
        public const string DirectMessageNotFound = "DirectMessageNotFound";
        /// <summary>
        /// Google Chat が 404 で「スペースが無い」と答えた。実物の Google Chat では見ていない: 無いスペースにも、Chat アプリの入っていないスペースにも、
        /// 403 を返すので、どちらも <see cref="Forbidden"/> になる (実測)。
        /// </summary>
        public const string SpaceNotFound = "SpaceNotFound";
        /// <summary>サービス アカウントでサインインできない。</summary>
        public const string Authentication = "Authentication";
        /// <summary>
        /// Google Chat が 403 で断った: スペースが無い・Chat アプリがスペースに入っていない・権限が無い (Chat アプリの設定・組織の制限)。
        /// 理由のコードでは、この 3 つを見分けられない。
        /// </summary>
        public const string Forbidden = "Forbidden";
        /// <summary>Google Chat が要求を断った (400 など)。</summary>
        public const string Rejected = "Rejected";
        /// <summary>送る回数の制限 (429)。時間をおいて送り直す。</summary>
        public const string Throttled = "Throttled";
        /// <summary>Google Chat・通信の障害で送れなかった (送っていない)。</summary>
        public const string ServiceUnavailable = "ServiceUnavailable";
        /// <summary>
        /// 送ったが、投稿があるかを確かめられなかった (応答を受け取れなかった・Google の側の障害・成功の応答に投稿の名前が無かった・400 か 409 で断られた、の後に、投稿を読んでも分からなかった。
        /// 投稿を読んで、無いと分かったときも、これ。400 で断られた後だけは、無いと分かれば <see cref="Rejected"/>)。
        /// </summary>
        public const string NotConfirmed = "NotConfirmed";
        /// <summary>呼び出し側が取り消した。</summary>
        public const string Canceled = "Canceled";
    }
}
