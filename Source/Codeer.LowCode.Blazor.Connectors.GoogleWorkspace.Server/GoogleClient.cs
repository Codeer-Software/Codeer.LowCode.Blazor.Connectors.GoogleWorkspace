using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// Google の API (Sheets v4・Chat v1) への送信。トークンの取得と持ち回り・やり直し・エラーの分類を受け持つ (Sheets のコネクターと Chat の通知が共用する)。
    /// トークンはサービス アカウントの JWT (RS256) を OAuth 2.0 のトークンのエンドポイントに送って取る (grant_type = jwt-bearer)。
    /// 宛先は設定の API の URL だけ (トークンをほかの宛先へ送らない)。リダイレクトには従わない。
    /// </summary>
    sealed class GoogleClient
    {
        const int MaxAttempts = 4;
        //待てと言われた時間がこれより長ければ待たずにエラーにする
        static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(60);
        //トークンは期限のこの時間前に取り直す
        static readonly TimeSpan TokenMargin = TimeSpan.FromMinutes(5);

        readonly HttpClient _http;
        readonly GoogleServiceAccount _account;
        readonly string _scope;
        readonly string _apiBase;
        readonly string _tokenUrl;
        readonly string _service;
        readonly SemaphoreSlim _tokenLock = new(1, 1);
        volatile string? _token;
        DateTimeOffset _tokenExpires;

        //テストで待ち時間・時刻を差し替える口
        internal Func<TimeSpan, Task> Delay { get; set; } = Task.Delay;
        internal Func<DateTimeOffset> Now { get; set; } = () => DateTimeOffset.UtcNow;

        /// <summary>取ったトークンの数 (持ち回りを確かめるテスト用)。</summary>
        internal int TokenRequestCount => Volatile.Read(ref _tokenRequestCount);
        int _tokenRequestCount;

        /// <param name="scope">求める権限 (スコープの URL。空白区切りで複数)。</param>
        /// <param name="apiBase">API の URL (末尾は /)。</param>
        /// <param name="service">エラーの文言の先頭に入れる呼び名 (Google Sheets / Google Chat)。</param>
        /// <param name="handler">HTTP の送信を差し替えるとき (テスト)。null なら既定。</param>
        internal GoogleClient(GoogleServiceAccount account, string scope, string apiBase, string tokenUrl, int timeoutSeconds, string service, HttpMessageHandler? handler)
        {
            _account = account;
            _scope = scope;
            _apiBase = apiBase;
            _tokenUrl = tokenUrl;
            _service = service;
            _http = handler == null ? new HttpClient(CreateDefaultHandler()) : new HttpClient(handler, false);
            _http.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
        }

        /// <summary>
        /// 既定の送信。リダイレクトに従わない・Cookie を使わない。応答は gzip で受け取って展開する (Accept-Encoding: gzip を付ける)。
        /// タブを丸ごと読むグリッドの応答は大きい (実測: 5,000 行 × 20 列で 14.3 MB)。gzip なら約 1/49 になる。
        /// </summary>
        internal static SocketsHttpHandler CreateDefaultHandler() => new()
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = System.Net.DecompressionMethods.GZip,
        };

        // ---------------------------------------------------------------- トークン

        async Task<string> GetTokenAsync(CancellationToken cancellationToken)
        {
            //401 の後の取り消し (InvalidateToken) が別のスレッドから入るので、1 回だけ読んで判定する
            var cached = _token;
            if (cached != null && Now() < _tokenExpires) return cached;
            await _tokenLock.WaitAsync(cancellationToken);
            try
            {
                cached = _token;
                if (cached != null && Now() < _tokenExpires) return cached;
                var (token, expiresIn) = await RequestTokenAsync(cancellationToken);
                _token = token;
                _tokenExpires = Now() + TimeSpan.FromSeconds(expiresIn) - TokenMargin;
                return token;
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        void InvalidateToken(string token)
        {
            if (_token == token) _token = null;
        }

        //トークンの要求は何度送っても同じなので、通信の失敗・429・5xx はやり直す
        async Task<(string Token, int ExpiresIn)> RequestTokenAsync(CancellationToken cancellationToken)
        {
            for (var attempt = 1; ; attempt++)
            {
                Interlocked.Increment(ref _tokenRequestCount);
                var form = new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                    ["assertion"] = _account.CreateAssertion(_scope, _tokenUrl, Now()),
                };
                HttpResponseMessage response;
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, _tokenUrl) { Content = new FormUrlEncodedContent(form) };
                    response = await _http.SendAsync(request, cancellationToken);
                }
                catch (Exception e) when (IsTransport(e, cancellationToken))
                {
                    if (attempt < MaxAttempts)
                    {
                        await Delay(GetBackoff(attempt));
                        continue;
                    }
                    throw new GoogleWorkspaceException($"{_service}: could not reach the token endpoint of Google to sign in (network error or timeout), so nothing was sent to Google.", GoogleWorkspaceErrorKind.ServiceUnavailable, e);
                }

                using (response)
                {
                    var status = (int)response.StatusCode;
                    if ((status == 429 || 500 <= status) && attempt < MaxAttempts)
                    {
                        await Delay(GetRetryAfter(response) is { } wait && wait <= MaxRetryAfter ? wait : GetBackoff(attempt));
                        continue;
                    }
                    var text = await ReadTextAsync(response, cancellationToken) ?? string.Empty;
                    using var json = TryParseObject(text);
                    if (response.IsSuccessStatusCode && json != null &&
                        json.RootElement.TryGetProperty("access_token", out var token) && token.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(token.GetString()))
                    {
                        var expiresIn = json.RootElement.TryGetProperty("expires_in", out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var seconds) && 0 < seconds ? seconds : 600;
                        return (token.GetString()!, expiresIn);
                    }
                    var error = json != null && json.RootElement.TryGetProperty("error", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
                    var description = json != null && json.RootElement.TryGetProperty("error_description", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
                    var detail = Shorten((description ?? string.Empty).Split('\r', '\n')[0]);
                    var kind = status == 429 || 500 <= status ? GoogleWorkspaceErrorKind.ServiceUnavailable : GoogleWorkspaceErrorKind.Authentication;
                    throw new GoogleWorkspaceException($"{_service}: could not sign in to Google with the service account, so nothing was sent to Google" +
                        $"{(string.IsNullOrEmpty(detail) ? string.Empty : ": " + detail)} (HTTP {status.ToString(CultureInfo.InvariantCulture)}{(string.IsNullOrEmpty(error) ? string.Empty : ", " + error)}). " +
                        "Check the service account e-mail address and private key, and that the key is not disabled.", kind, response.StatusCode, error);
                }
            }
        }

        // ---------------------------------------------------------------- 送信

        //接続が出来る前の失敗 (名前の解決・接続・TLS・プロキシ)。要求は送られていない。分類の無い例外 (HTTP の送信を差し替えたときなど) は「送られたかもしれない」として扱う
        static bool IsNotSent(Exception e)
            => e is HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError or HttpRequestError.SecureConnectionError or HttpRequestError.ProxyTunnelError };

        //通信の失敗・タイムアウト (呼び出し側が取り消したものは含めない)。
        //InvalidDataException は、gzip の応答を展開できなかったとき (本文が途中で切れた・壊れた)。応答は返り始めているので、つながる前の失敗 (IsNotSent) にはならない
        static bool IsTransport(Exception e, CancellationToken cancellationToken)
            => e is HttpRequestException || e is IOException || e is InvalidDataException || (e is TaskCanceledException && !cancellationToken.IsCancellationRequested);

        /// <summary>
        /// Google の API に送る。url は API の URL からの相対パス (クエリを含めてよい)。
        /// 成功 (2xx) は応答の JSON (本文が無い・JSON のオブジェクトでなければ null)。失敗は GoogleWorkspaceException。
        /// 読み出し (isRead) は 429・500 / 502 / 503 / 504・通信の失敗を 3 回までやり直す (待ち時間は Retry-After があればそれ)。
        /// 書き込みは 429 (絞られた = 処理されていない) だけやり直す。送ったあと応答を受け取れなかった・5xx・3xx は「結果不明」。
        /// つながる前の失敗 (名前の解決・接続・TLS) とトークンの取得の失敗は何も送られていないので、書き込みでも「結果不明」にしない。
        /// 401 はトークンを取り直して 1 回だけ送り直す。本文の無い POST は作らない (空の JSON を付ける。.NET が切断の後に黙って送り直すのを止める)。
        /// </summary>
        internal async Task<JsonDocument?> SendAsync(HttpMethod method, string url, JsonNode? body, bool isRead, CancellationToken cancellationToken = default)
        {
            if (url.Contains("://", StringComparison.Ordinal)) throw new InvalidOperationException("The URL must be relative to the API URL.");
            var absolute = _apiBase + url;
            if (body == null && method != HttpMethod.Get && method != HttpMethod.Delete) body = new JsonObject();
            var bytes = body == null ? null : Encoding.UTF8.GetBytes(body.ToJsonString());
            var tokenRefreshed = false;
            for (var attempt = 1; ; attempt++)
            {
                var token = await GetTokenAsync(cancellationToken);
                HttpResponseMessage response;
                using (var request = new HttpRequestMessage(method, absolute))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    request.Headers.Accept.ParseAdd("application/json");
                    if (bytes != null)
                    {
                        request.Content = new ByteArrayContent(bytes);
                        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
                    }
                    try
                    {
                        response = await _http.SendAsync(request, cancellationToken);
                    }
                    catch (Exception e) when (IsTransport(e, cancellationToken))
                    {
                        //書き込みでも、つながる前の失敗なら「結果不明」にしない (送られていない)
                        if (!isRead && IsNotSent(e))
                            throw new GoogleWorkspaceException($"{_service}: could not connect to Google, so nothing was sent.", GoogleWorkspaceErrorKind.ServiceUnavailable, e);
                        if (!isRead)
                            throw new GoogleWorkspaceException($"{_service}: the request was sent to Google but no response was received. Whether it was processed is unknown. Check the data in Google before retrying.",
                                GoogleWorkspaceErrorKind.WriteResultUnknown, e);
                        if (attempt < MaxAttempts)
                        {
                            await Delay(GetBackoff(attempt));
                            continue;
                        }
                        throw new GoogleWorkspaceException($"{_service}: could not reach Google (network error or timeout).", GoogleWorkspaceErrorKind.ServiceUnavailable, e);
                    }
                }

                using (response)
                {
                    var status = (int)response.StatusCode;
                    //トークンが期限切れ・取り消し (処理されていない)。取り直して 1 回だけ送り直す
                    if (status == 401 && !tokenRefreshed)
                    {
                        tokenRefreshed = true;
                        InvalidateToken(token);
                        attempt--;
                        continue;
                    }
                    var isThrottled = status == 429;
                    var isTemporary = response.StatusCode is HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;
                    if ((isThrottled || (isRead && isTemporary)) && attempt < MaxAttempts)
                    {
                        var wait = GetRetryAfter(response) ?? GetBackoff(attempt);
                        if (wait <= MaxRetryAfter)
                        {
                            await Delay(wait);
                            continue;
                        }
                    }

                    var text = await ReadTextAsync(response, cancellationToken);
                    if (text == null)
                    {
                        if (isRead) throw new GoogleWorkspaceException($"{_service}: the response of Google could not be read.", GoogleWorkspaceErrorKind.ServiceUnavailable, response.StatusCode, null);
                        throw new GoogleWorkspaceException($"{_service}: the response of Google could not be read. Whether the write was processed is unknown. Check the data in Google before retrying.",
                            GoogleWorkspaceErrorKind.WriteResultUnknown, response.StatusCode, null);
                    }
                    var json = TryParseObject(text);
                    if (response.IsSuccessStatusCode) return json;

                    using (json)
                    {
                        string? errorStatus = null, message = null;
                        if (json != null && json.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                        {
                            errorStatus = error.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
                            message = error.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
                        }
                        var kind = status switch
                        {
                            401 => GoogleWorkspaceErrorKind.Authentication,
                            403 => GoogleWorkspaceErrorKind.Forbidden,
                            404 => GoogleWorkspaceErrorKind.NotFound,
                            409 or 412 => GoogleWorkspaceErrorKind.Conflict,
                            429 => GoogleWorkspaceErrorKind.ServiceUnavailable,
                            _ when 500 <= status => isRead ? GoogleWorkspaceErrorKind.ServiceUnavailable : GoogleWorkspaceErrorKind.WriteResultUnknown,
                            400 when IsProtectedRangeMessage(message) => GoogleWorkspaceErrorKind.Forbidden,
                            _ when 400 <= status => GoogleWorkspaceErrorKind.InvalidRequest,
                            //リダイレクトには従わない。書き込みへの 3xx は、受け取った側が処理したかどうか分からない
                            _ when 300 <= status => isRead ? GoogleWorkspaceErrorKind.Unknown : GoogleWorkspaceErrorKind.WriteResultUnknown,
                            _ => GoogleWorkspaceErrorKind.Unknown,
                        };
                        var detail = new StringBuilder(_service).Append(": ");
                        detail.Append(string.IsNullOrEmpty(message) ? "Google returned an error" : Shorten(message!));
                        detail.Append(" (HTTP ").Append(status.ToString(CultureInfo.InvariantCulture));
                        if (!string.IsNullOrEmpty(errorStatus)) detail.Append(", ").Append(errorStatus);
                        detail.Append(").");
                        if (status == 400 && kind == GoogleWorkspaceErrorKind.Forbidden)
                            detail.Append(" Nothing was written. Add the service account to the editors of the protected range, or remove the protection.");
                        if (kind == GoogleWorkspaceErrorKind.WriteResultUnknown) detail.Append(" Whether the write was processed is unknown. Check the data in Google before retrying.");
                        if (300 <= status && status < 400) detail.Append(" Redirects are not followed.");
                        throw new GoogleWorkspaceException(detail.ToString(), kind, response.StatusCode, errorStatus);
                    }
                }
            }
        }

        //保護された範囲への書き込みを、Sheets API は 403 でなく 400 INVALID_ARGUMENT で断る (実測。REQ-01 の 38)。権限の問題なので Forbidden に分ける。
        //見分ける手がかりは文言しか無い (error.status は、ほかの 400 と同じ)。要求の形によって前置きが付く (Invalid requests[0].deleteDimension: You are trying to …)。
        //Google が文言を変えたら、InvalidRequest (ほかの 400 と同じ扱い) に戻るだけ
        const string ProtectedRangeMessage = "You are trying to edit a protected cell or object";

        internal static bool IsProtectedRangeMessage(string? message) => message != null && message.Contains(ProtectedRangeMessage, StringComparison.Ordinal);

        static async Task<string?> ReadTextAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            try
            {
                return await response.Content.ReadAsStringAsync(cancellationToken);
            }
            catch (Exception e) when (IsTransport(e, cancellationToken))
            {
                return null;
            }
        }

        static JsonDocument? TryParseObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            try
            {
                var json = JsonDocument.Parse(text);
                if (json.RootElement.ValueKind == JsonValueKind.Object) return json;
                json.Dispose();
            }
            catch (JsonException)
            {
            }
            return null;
        }

        static TimeSpan? GetRetryAfter(HttpResponseMessage response)
        {
            var retryAfter = response.Headers.RetryAfter;
            if (retryAfter?.Delta is { } delta) return delta < TimeSpan.Zero ? TimeSpan.Zero : delta;
            if (retryAfter?.Date is { } date)
            {
                var wait = date - DateTimeOffset.UtcNow;
                return wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
            }
            return null;
        }

        static string Shorten(string text) => text.Length <= 500 ? text : text[..500] + "...";

        static TimeSpan GetBackoff(int attempt)
            => TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
    }
}
