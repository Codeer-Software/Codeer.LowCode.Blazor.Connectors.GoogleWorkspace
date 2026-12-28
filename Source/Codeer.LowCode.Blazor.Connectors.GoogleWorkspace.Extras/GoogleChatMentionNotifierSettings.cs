using Codeer.LowCode.Blazor.Extras.Server.Notification;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras
{
    /// <summary>
    /// メンションの通知を Google Chat に出すときの、通知の作り方 (<see cref="GoogleChatMentionNotifier"/>)。
    /// 通知に載るのは、送った人の名前と、元のレコードの場所だけ (本文・レコードのほかの項目の値は、届け方に渡されない)。
    /// </summary>
    public class GoogleChatMentionNotifierSettings
    {
        /// <summary>
        /// 通知の題 (投稿の 1 行目) のひな型。{SenderName}・{ModuleName}・{RecordId}・{FieldName} が、送った人の表示名・元のレコードのモジュール名・レコードの Id・フィールド名に置き換わる。
        /// 入れる値は文字として出す (値の中の &lt; &gt; は全角に、制御文字は空白に変える。Chat のメンション・リンクの記法にしないため)。
        /// ひな型の決まった文には、&lt; &gt; と、改行 (\n) 以外の制御文字 (\r も) を書けない (書くと、作るときに例外)。
        /// <see cref="CreateTopicText"/> があれば、そちらを使う。
        /// </summary>
        public string TopicTextFormat { get; set; } = "{SenderName} mentioned you in {ModuleName}.";

        /// <summary>送った人の表示名が空のときに、代わりに入れる名前。</summary>
        public string UnknownSenderName { get; set; } = "?";

        /// <summary>
        /// 投稿に付けるリンク (元のレコードの画面の URL) のひな型。例: https://app.example.com/Main/{ModuleName}/{RecordId}。
        /// {ModuleName}・{RecordId}・{FieldName} は、URL のパスの 1 区切りとしてエンコードした値に置き換わる。
        /// https で、オリジンが Google Chat の設定の AllowedLinkOrigins にあること (無ければ、送るときに断られる)。<see cref="CreateLink"/> が無ければ必須。
        /// </summary>
        public string LinkFormat { get; set; } = string.Empty;

        /// <summary>
        /// 通知の題を自分で作るとき (モジュールごとに言い方を変えるなど)。null なら <see cref="TopicTextFormat"/>。例外を投げると、その通知は送らずに失敗で返す。
        /// 返した文字はそのまま Chat の本文になる (&lt; &gt; と、改行以外の制御文字を含むと、送らずに失敗で返す)。
        /// </summary>
        public Func<PersonalNotification, string>? CreateTopicText { get; set; }

        /// <summary>
        /// リンクを自分で作るとき (モジュールごとに開くページが違うなど)。null なら <see cref="LinkFormat"/>。null を返すか例外を投げると、その通知は送らずに失敗で返す。
        /// </summary>
        public Func<PersonalNotification, Uri?>? CreateLink { get; set; }
    }
}
