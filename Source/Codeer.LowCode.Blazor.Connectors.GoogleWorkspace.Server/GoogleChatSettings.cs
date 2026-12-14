namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// Google Chat の通知の設定 (ホストの appsettings などから作る)。サービス アカウント (Chat アプリの設定と同じ Google Cloud のプロジェクト) で、Chat アプリとして投稿する。
    /// 鍵は ServiceAccountEmail + PrivateKey か、ServiceAccountKeyFile のどちらか。秘密なので、デザインのファイル・リポジトリに書かない。
    /// </summary>
    public class GoogleChatSettings
    {
        /// <summary>サービス アカウントのメールアドレス。</summary>
        public string ServiceAccountEmail { get; set; } = string.Empty;

        /// <summary>サービス アカウントの秘密鍵 (PEM。改行は \n と書いてよい)。</summary>
        public string PrivateKey { get; set; } = string.Empty;

        /// <summary>サービス アカウントの JSON の鍵のファイルのパス。</summary>
        public string ServiceAccountKeyFile { get; set; } = string.Empty;

        /// <summary>投稿してよいスペース ("spaces/…" の完全一致)。ここに無いスペースへは送らない。DM (<see cref="ChatDirect"/>) には要らない。</summary>
        public List<string> AllowedSpaces { get; set; } = new();

        /// <summary>本文に入れてよいリンクのオリジン ("https://app.example.com" の形。https だけ)。1 つ以上要る。</summary>
        public List<string> AllowedLinkOrigins { get; set; } = new();

        /// <summary>1 回の要求のタイムアウト (秒)。</summary>
        public int TimeoutSeconds { get; set; } = 30;

        /// <summary>Chat API の URL。既定は https://chat.googleapis.com/ 。モックにつなぐときだけ変える (https のみ。http は localhost だけ)。</summary>
        public string ApiUrl { get; set; } = GoogleEndpoints.ChatApi;

        /// <summary>トークンのエンドポイントの URL。既定は https://oauth2.googleapis.com/token 。モックにつなぐときだけ変える。</summary>
        public string TokenUrl { get; set; } = GoogleEndpoints.Token;

        /// <summary>Chat アプリとして投稿するスコープ。</summary>
        internal const string Scope = "https://www.googleapis.com/auth/chat.bot";
    }
}
