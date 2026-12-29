using System.Net;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>Google Workspace (Google Sheets・Google Chat の API) との連携の失敗の種類。</summary>
    public enum GoogleWorkspaceErrorKind
    {
        /// <summary>設定の誤り・このコネクターが扱えない操作。メタ情報のファイルを読めない・書けないとき (中身の誤り・ほかのプログラムが開いている・読み取り専用) も、これ。</summary>
        NotSupported,
        /// <summary>認証に失敗した (サービス アカウントの鍵が違う / 無効。401・トークンの取得の失敗)。</summary>
        Authentication,
        /// <summary>
        /// 権限が無い (403)。スプレッドシートの共有・API の有効化・スコープ・Chat アプリの設定を確かめる。
        /// 保護された範囲への書き込み (Google は 400 で断る) も、これにする (保護の「編集できるユーザー」にサービス アカウントを足す)。
        /// </summary>
        Forbidden,
        /// <summary>
        /// 対象が無い (404・接続文字列の Sheets に無い表・スプレッドシートに無いタブ・メタ情報のファイルに無い表・見出しに無いキーの列)。
        /// 共有していないスプレッドシート・無いスペース・無い投稿は、Google が 404 でなく 403 で答えるので、<see cref="Forbidden"/> になる。
        /// Chat の通知は、例外でなく結果で返す (DM が無いときは、理由コード <see cref="GoogleChatReasonCodes.DirectMessageNotFound"/>)。
        /// </summary>
        NotFound,
        /// <summary>要求の誤り・データの誤り (400・見出しの不一致・キーの重複・型に合わない値など)。行の目印が溜まって付けられないときも、これ。</summary>
        InvalidRequest,
        /// <summary>ほかの更新と衝突した (409・412)。</summary>
        Conflict,
        /// <summary>Google 側・通信の障害 (429・5xx・つながらない)。</summary>
        ServiceUnavailable,
        /// <summary>書き込みを送ったあと結果を受け取れなかった。Google 側で処理されたかどうかは分からない。</summary>
        WriteResultUnknown,
        /// <summary>上のどれにも当たらない応答。</summary>
        Unknown,
    }

    /// <summary>Google Workspace との連携の失敗。メッセージに鍵・トークン・接続先のホスト名は入らない。</summary>
    public class GoogleWorkspaceException : Exception
    {
        public GoogleWorkspaceErrorKind Kind { get; }

        /// <summary>HTTP ステータス (応答を受け取っていれば)。</summary>
        public HttpStatusCode? StatusCode { get; }

        /// <summary>Google のエラーの状態 (応答の error.status。PERMISSION_DENIED など。トークンの取得の失敗では error の値)。読めたとき。</summary>
        public string? ErrorStatus { get; }

        public GoogleWorkspaceException(string message, GoogleWorkspaceErrorKind kind = GoogleWorkspaceErrorKind.NotSupported, Exception? innerException = null)
            : base(message, innerException)
        {
            Kind = kind;
        }

        public GoogleWorkspaceException(string message, GoogleWorkspaceErrorKind kind, HttpStatusCode? statusCode, string? errorStatus, Exception? innerException = null)
            : base(message, innerException)
        {
            Kind = kind;
            StatusCode = statusCode;
            ErrorStatus = errorStatus;
        }
    }
}
