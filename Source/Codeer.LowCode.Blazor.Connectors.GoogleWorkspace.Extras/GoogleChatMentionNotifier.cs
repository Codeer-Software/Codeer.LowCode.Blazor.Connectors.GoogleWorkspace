using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Extras.Server.Notification;
using System.Text;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras
{
    /// <summary>
    /// メンションの通知 (Codeer.LowCode.Blazor.Extras の RichTextField) を、メンションされた人と Chat アプリのダイレクト メッセージに投稿する届け方。
    /// ホストが、Extras の MentionApi に渡す届け方の対応表に並べる (デザインの MentionNotifiers の Name と同じ名前で)。
    /// 宛先 (<see cref="PersonalNotification.RecipientAddress"/>) は、Google Chat の利用者のリソース名 ("users/数字")。メールアドレスは使えない
    /// (サービス アカウントの認証では、メールアドレスで DM を引けない)。デザインの宛先の項目に、その値を持つ項目を指定する。
    /// 送るのは <see cref="GoogleChatNotifier"/>。宛先の人が Chat アプリとの DM を開いていなければ送れない (共有のスペースへは回さない)。
    /// 状態を持たないので、別々の要求から同時に呼ばれてよい。対応表は、呼ばれるたびに同じものを返す (<see cref="GoogleChatNotifier"/> がトークンを持ち回る)。
    /// </summary>
    public sealed class GoogleChatMentionNotifier : IPersonalNotifier
    {
        const string Owner = "Google Chat mention notifier settings";

        //ひな型の中の {名前}
        static readonly Regex TopicPlaceholderPattern = new(@"\{(SenderName|ModuleName|RecordId|FieldName)\}", RegexOptions.CultureInvariant);
        static readonly Regex LinkPlaceholderPattern = new(@"\{(ModuleName|RecordId|FieldName)\}", RegexOptions.CultureInvariant);

        readonly IGoogleChatNotifier _notifier;
        readonly string _topicTextFormat;
        readonly string _unknownSenderName;
        readonly string _linkFormat;
        readonly Func<PersonalNotification, string>? _createTopicText;
        readonly Func<PersonalNotification, Uri?>? _createLink;

        /// <param name="notifier">Google Chat へ送る部品。アプリの中で 1 つを使い回す (ほかの通知と共用してよい)。</param>
        /// <param name="settings">通知の作り方 (リンクのひな型が要る)。値は作るときに写すので、後から変えても効かない。</param>
        public GoogleChatMentionNotifier(IGoogleChatNotifier notifier, GoogleChatMentionNotifierSettings settings)
        {
            ArgumentNullException.ThrowIfNull(notifier);
            ArgumentNullException.ThrowIfNull(settings);
            if (settings.CreateTopicText == null && string.IsNullOrWhiteSpace(settings.TopicTextFormat))
                throw new GoogleWorkspaceException($"{Owner}: {nameof(settings.TopicTextFormat)} is required.");
            //ひな型の決まった文に、GoogleChatNotifier が断る文字 (< > と、改行以外の制御文字) があると、どの通知も、送るたびに InvalidTopic で失敗する。作るときに断る
            //(ひな型に入る値の < > と制御文字は、AsPlainText が変える。CreateTopicText の返す文字は、送るときにしか分からない)
            if (settings.CreateTopicText == null && settings.TopicTextFormat!.Any(c => (char.IsControl(c) && c != '\n') || c is '<' or '>'))
                throw new GoogleWorkspaceException($"{Owner}: {nameof(settings.TopicTextFormat)} must not contain '<', '>' or a control character other than a line feed (\\n). " +
                    "Google Chat reads '<' and '>' as a mention or a link, so the notifier refuses a topic text that contains them.");
            if (settings.CreateLink == null)
            {
                //ひな型に値を入れた形が、https の URL になること (オリジンが許可されているかは、送るときに GoogleChatNotifier が確かめる)
                var sample = LinkPlaceholderPattern.Replace(settings.LinkFormat ?? string.Empty, "x");
                if (!Uri.TryCreate(sample, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                    throw new GoogleWorkspaceException($"{Owner}: {nameof(settings.LinkFormat)} must be an https URL of the screen of the record (for example https://app.example.com/Main/{{ModuleName}}/{{RecordId}}).");
            }

            _notifier = notifier;
            _topicTextFormat = settings.TopicTextFormat ?? string.Empty;
            _unknownSenderName = settings.UnknownSenderName ?? string.Empty;
            _linkFormat = settings.LinkFormat ?? string.Empty;
            _createTopicText = settings.CreateTopicText;
            _createLink = settings.CreateLink;
        }

        /// <summary>
        /// 通知を 1 つ送る。失敗しても例外を投げずに結果で返す (取り消したときも、結果で返す: 送る前なら失敗、投稿の要求の途中なら、届いたか分からない)。
        /// 絞られたとき (429) は <see cref="GoogleChatNotifier"/> が待って送り直すので、返るまでに分の単位で掛かることがある。
        /// 失敗の理由 (<see cref="PersonalNotifyResult.Message"/>) は、理由のコード (<see cref="GoogleChatReasonCodes"/>) と説明だけ (宛先・鍵・トークンは入らない)。
        /// 題とリンクを作る所が例外を投げたときだけは、その例外の文言が入る (ホストが渡した口なら、ホストのコードの文言。既定のリンクの組み立てなら、.NET の URL の誤りの文言)。
        /// </summary>
        public async Task<PersonalNotifyResult> SendAsync(PersonalNotification notification, CancellationToken cancellationToken)
        {
            if (notification == null) return Failed("The notification is required.");
            //文面はメンション用。ほかの種類の通知を、メンションの文面で出さない
            if (notification.Kind != PersonalNotificationKinds.Mention)
                return Failed($"The notification kind '{notification.Kind}' is not supported (only '{PersonalNotificationKinds.Mention}').");

            string topic;
            Uri? link;
            try
            {
                topic = _createTopicText != null ? _createTopicText(notification) : FillTopic(notification);
                link = _createLink != null ? _createLink(notification) : new Uri(FillLink(notification), UriKind.Absolute);
            }
            catch (Exception e)
            {
                return Failed("The topic text or the link could not be created: " + e.Message);
            }
            if (link == null) return Failed("The link could not be created.");

            //Extras は 1 人につき 1 回だけ呼ぶ (送り直さない) ので、ID は呼ばれるたびに作る。応答が届かなかったときの確かめは GoogleChatNotifier がこの ID で行う
            var id = Guid.NewGuid();
            var result = await _notifier.SendAsync(new GoogleChatNotification(
                new ChatDirect(notification.RecipientAddress ?? string.Empty), topic ?? string.Empty, link, id, "client-" + id.ToString("N")), cancellationToken);

            return new PersonalNotifyResult
            {
                Status = result.Status switch
                {
                    GoogleChatNotificationStatus.Sent => PersonalNotifyStatus.Sent,
                    GoogleChatNotificationStatus.Unknown => PersonalNotifyStatus.Unknown,
                    _ => PersonalNotifyStatus.Failed,
                },
                Message = result.Status == GoogleChatNotificationStatus.Sent ? string.Empty : "Google Chat: " + Describe(result.ReasonCode),
            };
        }

        static PersonalNotifyResult Failed(string message)
            => new() { Status = PersonalNotifyStatus.Failed, Message = "Google Chat: " + message };

        //理由のコードと、設定で直せるものの直し方
        static string Describe(string? reasonCode) => reasonCode switch
        {
            GoogleChatReasonCodes.InvalidDestination => $"{reasonCode} (the recipient address must be the resource name of the Google Chat user, users/<number>. An email address cannot be used.)",
            GoogleChatReasonCodes.DirectMessageNotFound => $"{reasonCode} (the recipient has no direct message with the Chat app. The recipient must open the Chat app in Google Chat first. If the recipient has done so, check that the address is the users/<number> of the recipient.)",
            GoogleChatReasonCodes.LinkNotAllowed => $"{reasonCode} (the link must be https and its origin must be in AllowedLinkOrigins of the Google Chat settings.)",
            GoogleChatReasonCodes.InvalidTopic => $"{reasonCode} (the topic text is empty, or contains '<', '>' or a control character other than a line feed (\\n).)",
            null or "" => "failed.",
            _ => reasonCode,
        };

        //ひな型の {名前} を置き換える (1 回だけ見る。入れた値の中の {名前} は置き換えない)
        string FillTopic(PersonalNotification notification)
            => TopicPlaceholderPattern.Replace(_topicTextFormat, match => AsPlainText(match.Groups[1].Value switch
            {
                "SenderName" => string.IsNullOrWhiteSpace(notification.SenderDisplayName) ? _unknownSenderName : notification.SenderDisplayName,
                "ModuleName" => notification.ModuleName,
                "RecordId" => notification.RecordId,
                _ => notification.FieldName,
            }));

        string FillLink(PersonalNotification notification)
            => LinkPlaceholderPattern.Replace(_linkFormat, match => Uri.EscapeDataString(match.Groups[1].Value switch
            {
                "ModuleName" => notification.ModuleName,
                "RecordId" => notification.RecordId,
                _ => notification.FieldName,
            } ?? string.Empty));

        //値を文字として出す: Chat 構文の <users/...> (メンション)・<URL|文字> (リンク) にならないように < > を全角に変え、制御文字 (改行も) は空白に変える
        static string AsPlainText(string? value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var text = new StringBuilder(value.Length);
            foreach (var c in value)
            {
                text.Append(c switch
                {
                    '<' => '＜',
                    '>' => '＞',
                    _ => char.IsControl(c) ? ' ' : c,
                });
            }
            return text.ToString();
        }
    }
}
