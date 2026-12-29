using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// サービス アカウント (Google Cloud のプロジェクトの、アプリとしてつなぐための主体) の資格情報。メールアドレスと RSA の秘密鍵。
    /// 鍵は接続文字列・設定に直接書いた PEM か、Google Cloud のコンソールで作る JSON の鍵のファイルから読む。
    /// トークンの要求に付ける JWT (RS256) を作る。秘密鍵そのものは外に出さない (文言にも入れない)。
    /// 取り込んだ鍵 (RSA) を持つので、検証や見分けのためだけに作ったものは、使い終わったら破棄する (送信の <see cref="GoogleClient"/> に渡したものは、接続が生きている間使う)。
    /// </summary>
    sealed class GoogleServiceAccount : IDisposable
    {
        static readonly Regex EmailPattern = new(@"^[^\s@]{1,128}@[^\s@]{1,253}\z", RegexOptions.CultureInvariant);

        readonly RSA _key;
        readonly string _keyFingerprint;

        public string Email { get; }

        GoogleServiceAccount(string email, RSA key, string keyFingerprint)
        {
            Email = email;
            _key = key;
            _keyFingerprint = keyFingerprint;
        }

        /// <summary>
        /// 設定から作る。メールアドレス + PEM の秘密鍵 (改行は \n と書いてよい) か、JSON の鍵のファイルのどちらか 1 つ。
        /// 誤りは GoogleWorkspaceException (owner はメッセージの先頭に入れる呼び名)。鍵の中身とファイルの中身は文言に入れない。
        /// </summary>
        internal static GoogleServiceAccount Create(string owner, string email, string privateKey, string keyFile)
        {
            var hasInline = !string.IsNullOrWhiteSpace(email) || !string.IsNullOrWhiteSpace(privateKey);
            var hasFile = !string.IsNullOrWhiteSpace(keyFile);
            if (hasInline == hasFile)
                throw new GoogleWorkspaceException($"{owner}: write either ServiceAccountEmail and PrivateKey, or ServiceAccountKeyFile (one of them).");
            if (hasFile)
            {
                (email, privateKey) = ReadKeyFile(owner, keyFile.Trim());
            }
            else
            {
                if (string.IsNullOrWhiteSpace(email)) throw new GoogleWorkspaceException($"{owner}: ServiceAccountEmail is required with PrivateKey.");
                if (string.IsNullOrWhiteSpace(privateKey)) throw new GoogleWorkspaceException($"{owner}: PrivateKey is required with ServiceAccountEmail.");
            }
            email = email.Trim();
            if (!EmailPattern.IsMatch(email))
                throw new GoogleWorkspaceException($"{owner}: the e-mail address of the service account is invalid.");
            var pem = NormalizePem(privateKey);
            var rsa = RSA.Create();
            try
            {
                rsa.ImportFromPem(pem);
                //公開鍵の PEM も読めてしまうので、署名できること (秘密鍵であること) をここで確かめる。確かめないと、最初のトークンの取得まで気づかない
                rsa.SignData(Array.Empty<byte>(), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            }
            catch (Exception e) when (e is ArgumentException or CryptographicException)
            {
                rsa.Dispose();
                //鍵の中身は文言にも内側の例外にも入れない
                throw new GoogleWorkspaceException($"{owner}: the private key of the service account is not an RSA private key in PEM format (-----BEGIN PRIVATE KEY----- ...).");
            }
            var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pem)));
            return new GoogleServiceAccount(email, rsa, fingerprint);
        }

        //接続文字列には改行を書けないので、\n (2 文字) の改行も受け付ける
        static string NormalizePem(string text) => text.Trim().Replace("\\r", "").Replace("\\n", "\n");

        //パスとして扱う長さの上限 (これより長い値は、鍵の中身と見る。PEM の本体だけでも 1,600 文字ほどある)
        const int MaxKeyFilePathLength = 1000;

        //ServiceAccountKeyFile に、ファイルのパスでなく、鍵の中身 (JSON の鍵・PEM) を書いた取り違えか。
        //そのままファイルの API に渡すと、.NET の例外の文言 (内側の例外) に、「パス」として鍵が丸ごと入る。
        //JSON の鍵は、先頭の { か長さに、PEM は長さか見出しに当たる。項目の名前 (private_key) では見ない: ファイルの名前に使われる (/run/secrets/private_key)
        static bool IsKeyContent(string value)
            => MaxKeyFilePathLength < value.Length || value.StartsWith('{') || value.Any(char.IsControl) || value.Contains("-----BEGIN", StringComparison.Ordinal);

        static (string Email, string PrivateKey) ReadKeyFile(string owner, string path)
        {
            //鍵の中身は、文言にも内側の例外にも入れない (ファイルを読みに行かない)
            if (IsKeyContent(path))
                throw new GoogleWorkspaceException($"{owner}: ServiceAccountKeyFile must be the path of the JSON key file, but the value is not a usable path: " +
                    "it looks like the content of a key (it starts with '{', has -----BEGIN, or is very long), or it has a control character " +
                    "(in a JSON settings file, write a backslash of a path as \\\\ or use /). To write the key itself, use ServiceAccountEmail and PrivateKey.");
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                //内側の例外は、原因を調べる手がかりに残す (文言にファイルのパスが入る。鍵の中身らしい値は、上で断ってある)
                throw new GoogleWorkspaceException($"{owner}: the file of ServiceAccountKeyFile could not be read.", GoogleWorkspaceErrorKind.NotSupported, e);
            }
            try
            {
                using var json = JsonDocument.Parse(bytes);
                var root = json.RootElement;
                string Get(string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;
                var email = Get("client_email");
                var key = Get("private_key");
                if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(key))
                    throw new GoogleWorkspaceException($"{owner}: the file of ServiceAccountKeyFile is not a JSON key of a service account (client_email and private_key are required).");
                return (email, key);
            }
            catch (JsonException)
            {
                //JSON の解析のエラーの文言には中身の一部が入ることがあるので、内側の例外にも持たない
                throw new GoogleWorkspaceException($"{owner}: the file of ServiceAccountKeyFile is not a JSON key of a service account.");
            }
        }

        public void Dispose() => _key.Dispose();

        /// <summary>同じ主体・同じ鍵かを見分ける値 (鍵そのものではなく、鍵の SHA-256)。</summary>
        internal string IdentityKey => Email + "\n" + _keyFingerprint;

        /// <summary>
        /// トークンの要求に付ける JWT (RS256)。iss = サービス アカウント・scope = 求める権限 (空白区切り)・aud = トークンのエンドポイントの URL・有効期限 1 時間。
        /// </summary>
        internal string CreateAssertion(string scope, string audience, DateTimeOffset now)
        {
            var header = new JsonObject { ["alg"] = "RS256", ["typ"] = "JWT" };
            var payload = new JsonObject
            {
                ["iss"] = Email,
                ["scope"] = scope,
                ["aud"] = audience,
                ["iat"] = now.ToUnixTimeSeconds(),
                ["exp"] = now.AddHours(1).ToUnixTimeSeconds(),
            };
            var unsigned = Base64Url(Encoding.UTF8.GetBytes(header.ToJsonString())) + "." + Base64Url(Encoding.UTF8.GetBytes(payload.ToJsonString()));
            byte[] signature;
            lock (_key) signature = _key.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            return unsigned + "." + Base64Url(signature);
        }

        internal static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>接続先の URL の検証。</summary>
    static class GoogleEndpoints
    {
        /// <summary>Google Sheets API の既定の URL。</summary>
        internal const string SheetsApi = "https://sheets.googleapis.com/";
        /// <summary>Google Chat API の既定の URL。</summary>
        internal const string ChatApi = "https://chat.googleapis.com/";
        /// <summary>OAuth 2.0 のトークンのエンドポイントの既定の URL。</summary>
        internal const string Token = "https://oauth2.googleapis.com/token";

        /// <summary>
        /// URL を確かめる。https だけ。このマシン自身 (localhost / 127.0.0.1 / ::1) で動かすモックに限り http を許す (鍵の署名とトークンを平文で流さない)。
        /// 利用者の情報・クエリ・フラグメントは不可。値そのもの (ホスト名) は文言に入れない。isBase なら末尾を / にそろえて返す。
        /// </summary>
        internal static string Validate(string owner, string name, string value, bool isBase)
        {
            if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) ||
                !(uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
                throw new GoogleWorkspaceException($"{owner}: {name} must be an https URL (http is allowed only for localhost).");
            if (!string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                throw new GoogleWorkspaceException($"{owner}: {name} must not have a user name, a query or a fragment.");
            var text = uri.GetLeftPart(UriPartial.Path);
            if (isBase && !text.EndsWith('/')) text += "/";
            return text;
        }
    }
}
