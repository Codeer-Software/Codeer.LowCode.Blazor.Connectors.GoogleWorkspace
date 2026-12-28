using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Extras.Server.Notification;
using LowCodeApp.Server.Infrastructure;

namespace LowCodeApp.Server.Extras
{
    /// <summary>
    /// 「届け方の名前」→ メンションの通知の、メール以外の届け方 (<see cref="IPersonalNotifier"/>) の対応表。
    /// 名前は、RichTextField の「メンションの届け方 (メール以外)」(MentionNotifiers) の Name で指定する。
    /// </summary>
    /// <remarks>
    /// 届け方はトークンを持ち回るので、名前ごとに 1 つを作って使い回す (呼ばれるたびに作らない)。
    /// 作るのに失敗したとき (鍵のファイルが読めないなど) は、失敗を持ち続けずに、次に呼ばれたときに作り直す (PublicationOnly)。
    /// 届け方を足すときは <see cref="IPersonalNotifier"/> の実装を用意して、この switch に 1 行足す。
    /// </remarks>
    public static class MentionNotifierTable
    {
        static readonly Lazy<IPersonalNotifier?> _googleChat = new(CreateGoogleChat, LazyThreadSafetyMode.PublicationOnly);

        public static IPersonalNotifier? Create(string name) => name switch
        {
            "GoogleChat" => _googleChat.Value,
            _ => null,
        };

        //メンションされた人と Chat アプリのダイレクト メッセージに投稿する (Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras)。
        //Chat アプリのサービス アカウントは appsettings の GoogleChat、通知の作り方は GoogleChatMention。
        //鍵を設定していないアプリでは届け方なし (null。デザインに届け方の設定があれば、Extras がサーバーのログに出して送らない)
        static IPersonalNotifier? CreateGoogleChat()
        {
            var config = SystemConfig.Instance;
            if (string.IsNullOrEmpty(config.GoogleChat.ServiceAccountKeyFile) && string.IsNullOrEmpty(config.GoogleChat.ServiceAccountEmail)) return null;
            return new GoogleChatMentionNotifier(new GoogleChatNotifier(config.GoogleChat), config.GoogleChatMention);
        }
    }
}
