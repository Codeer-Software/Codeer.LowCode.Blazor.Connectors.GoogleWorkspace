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
        internal Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = Task.Delay;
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

        //トークンの口が失敗すると、ここで待つ (やり直しの間・Retry-After・通信の時間切れ)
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

        //位置で書く要求 (SendPositionalWriteAsync) が使うトークン。null は、持っているトークンが使えない (本当の期限が切れた・401 で捨てられた)。
        //トークンの口へは、取りに行かない: 口が失敗するとそこで待ち、待った後に、確かめ直さずに書くことになる (取り直すのは、呼ぶ側の確かめ直しの読み出し)。
        //持ち回りの期限 (本当の期限の TokenMargin 前) を過ぎていても、本当の期限までは使う: 直前の確かめは、このトークンで通っている。
        //持ち回りの期限で見ると、寿命が TokenMargin 以下のトークンは、取ったばかりでも使えず、書き込みがいつも通らない
        string? GetHeldToken()
        {
            var held = _token;
            return held != null && Now() < _tokenExpires + TokenMargin ? held : null;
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
                        await Delay(GetBackoff(attempt), cancellationToken);
                        continue;
                    }
                    throw new GoogleWorkspaceException($"{_service}: could not reach the token endpoint of Google to sign in (network error or timeout), so nothing was sent to Google.", GoogleWorkspaceErrorKind.ServiceUnavailable, e);
                }

                using (response)
                {
                    var status = (int)response.StatusCode;
                    //Retry-After が長すぎるときは、API の要求と同じに、待たずに失敗にする (言われた時間より早く送り直さない)
                    if ((status == 429 || 500 <= status) && attempt < MaxAttempts && (GetRetryAfter(response) ?? GetBackoff(attempt)) is var wait && wait <= MaxRetryAfter)
                    {
                        await Delay(wait, cancellationToken);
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
                        //429・5xx は、鍵の誤りではない (待てば直る)。鍵を確かめる案内は、Google が断ったとき (応答に error がある) だけ。
                        //error の無い応答 (TokenUrl の誤りの 404・途中のプロキシの 403 や 302 や 200 のページ) は、ふつうは、Google のトークンの口の答えではない。
                        //Google が、error なしで access_token を返さない形は 1 つだけ: スコープの綴りを誤った JWT に、200 で id_token だけを返す (実測)。スコープは、コードの定数なので、設定からは起きない
                        (kind != GoogleWorkspaceErrorKind.Authentication
                            ? "Google is throttling the sign-in or is temporarily unavailable. Try again later."
                            : !string.IsNullOrEmpty(error)
                                ? "Check the service account e-mail address and private key, and that the key is not disabled."
                                : "The response has neither an access token nor an error code of Google. Check TokenUrl of the settings (if it is set) and any proxy between the application and Google."),
                        kind, response.StatusCode, error);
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
        /// 書き込みは 429 (絞られた = 処理されていない) だけやり直す。
        /// 1 分ごとの割り当ての 429 (Sheets API は Retry-After を付けない。実測) は、間隔を長くして待つ (<see cref="GetQuotaBackoff"/>)。送ったあと応答を受け取れなかった・5xx・3xx は「結果不明」。
        /// つながる前の失敗 (名前の解決・接続・TLS) とトークンの取得の失敗は何も送られていないので、書き込みでも「結果不明」にしない。
        /// 401 はトークンを取り直して 1 回だけ送り直す (位置で書く要求は、送り直さない。<see cref="SendPositionalWriteAsync"/>)。
        /// 本文の無い POST は作らない (空の JSON を付ける。.NET が切断の後に黙って送り直すのを止める)。
        /// </summary>
        internal async Task<JsonDocument?> SendAsync(HttpMethod method, string url, JsonNode? body, bool isRead, CancellationToken cancellationToken = default)
            => (await SendAsync(method, url, body, isRead, 1, true, cancellationToken)).Json;

        /// <summary>書き込みを 1 回だけ送る (429 で断られても、待ってやり直さない)。割り当てを使い切った後の後始末用。</summary>
        internal async Task<JsonDocument?> SendWriteOnceAsync(HttpMethod method, string url, JsonNode? body, CancellationToken cancellationToken = default)
            => (await SendAsync(method, url, body, false, MaxAttempts, true, cancellationToken)).Json;

        /// <summary>
        /// 書く先が、先に読んだ位置 (行番号・列の並び・タブの名前) で決まる書き込みを、1 回送る。
        /// 確かめてから時間が経った後に、確かめ直さずに送らない: 待っている間にほかの人がタブを編集すると、同じ要求が別の所に書くため。
        /// 次の 3 つのときは、MustRecheck = true で戻る (何も書かれていない)。呼ぶ側は、書く先を確かめ直して、attempt を 1 つ増やして呼び直す。
        /// - 429 (絞られた = 処理されていない): ふつうの送信と同じ時間を待ってから戻る。同じ要求を送り直さない
        /// - 送る前に、持っているトークンが使えなくなっていた (期限が切れた・ほかの要求が 401 で捨てた): トークンの口へ取りに行かずに (口が失敗すると、そこで待つ)、送らずに戻る
        /// - 401 (トークンが期限切れ・取り消し = 処理されていない): トークンを捨てて戻る。取り直して同じ要求を送り直すことは、しない (取り直すのは、確かめ直しの読み出し)
        /// 回数 (attempt) を使い切ったら、429 と 401 は、ふつうの送信と同じ例外。トークンが使えないときは、送らずに「何も書いていない」の例外。ほかの失敗の扱いは、ふつうの書き込みと同じ。
        /// まだ一度もトークンを取っていない接続では、ふつうに取って送る (この接続で先に読んだ位置が無いので、確かめ直すものが無い。コネクターは、いつも読んでから書く)。
        /// </summary>
        /// <param name="attempt">何回目か (1 始まり)。待つ時間と、やり直しの上限を決める。</param>
        internal Task<(bool MustRecheck, JsonDocument? Json)> SendPositionalWriteAsync(HttpMethod method, string url, JsonNode body, int attempt, CancellationToken cancellationToken = default)
            => SendAsync(method, url, body, false, attempt, false, cancellationToken);

        //resend が false なら、位置で書く要求 (SendPositionalWriteAsync)
        async Task<(bool MustRecheck, JsonDocument? Json)> SendAsync(HttpMethod method, string url, JsonNode? body, bool isRead, int firstAttempt, bool resend, CancellationToken cancellationToken)
        {
            if (url.Contains("://", StringComparison.Ordinal)) throw new InvalidOperationException("The URL must be relative to the API URL.");
            var absolute = _apiBase + url;
            if (body == null && method != HttpMethod.Get && method != HttpMethod.Delete) body = new JsonObject();
            var bytes = body == null ? null : Encoding.UTF8.GetBytes(body.ToJsonString());
            var tokenRefreshed = false;
            for (var attempt = firstAttempt; ; attempt++)
            {
                string token;
                if (resend || _tokenExpires == default) token = await GetTokenAsync(cancellationToken);
                //位置で書く要求は、持っているトークンで送る。使えなくなっていたら、送らずに戻る (GetHeldToken)
                else if (GetHeldToken() is { } held) token = held;
                else if (attempt < MaxAttempts) return (true, null);
                else
                    throw new GoogleWorkspaceException($"{_service}: the access token expired just before the write and the retries were used up, so the write was not sent. Nothing was written. Try again.",
                        GoogleWorkspaceErrorKind.ServiceUnavailable);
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
                            await Delay(GetBackoff(attempt), cancellationToken);
                            continue;
                        }
                        throw new GoogleWorkspaceException($"{_service}: could not reach Google (network error or timeout).", GoogleWorkspaceErrorKind.ServiceUnavailable, e);
                    }
                }

                using (response)
                {
                    var status = (int)response.StatusCode;
                    //トークンが期限切れ・取り消し (処理されていない)。
                    //位置で書く要求は、取り直した後に同じ要求を送り直さない (取り直しの間に、タブが変わっていることがある)。回数を使い切っていれば、下で 401 の例外にする
                    if (status == 401 && !resend)
                    {
                        InvalidateToken(token);
                        if (attempt < MaxAttempts) return (true, null);
                    }
                    //ほかの要求は、取り直して 1 回だけ送り直す
                    else if (status == 401 && !tokenRefreshed)
                    {
                        tokenRefreshed = true;
                        InvalidateToken(token);
                        attempt--;
                        continue;
                    }
                    var isThrottled = status == 429;
                    var isTemporary = response.StatusCode is HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;
                    //429 は、待つ時間を決めるのに本文 (どの割り当てか) が要るので、先に読む
                    string? text = null;
                    var isPerMinuteQuota = false;
                    if (isThrottled)
                    {
                        text = await ReadTextAsync(response, cancellationToken);
                        using var throttled = text == null ? null : TryParseObject(text);
                        isPerMinuteQuota = IsPerMinuteQuota(throttled);
                    }
                    if ((isThrottled || (isRead && isTemporary)) && attempt < MaxAttempts)
                    {
                        var wait = GetRetryAfter(response) ?? (isPerMinuteQuota ? GetQuotaBackoff(attempt) : GetBackoff(attempt));
                        if (wait <= MaxRetryAfter)
                        {
                            await Delay(wait, cancellationToken);
                            //位置で書く要求は、待った後に同じ要求を送らない (呼ぶ側が、確かめ直してから送り直す)
                            if (isThrottled && !resend) return (true, null);
                            continue;
                        }
                    }

                    if (!isThrottled) text = await ReadTextAsync(response, cancellationToken);
                    if (text == null)
                    {
                        if (isRead) throw new GoogleWorkspaceException($"{_service}: the response of Google could not be read.", GoogleWorkspaceErrorKind.ServiceUnavailable, response.StatusCode, null);
                        throw new GoogleWorkspaceException($"{_service}: the response of Google could not be read. Whether the write was processed is unknown. Check the data in Google before retrying.",
                            GoogleWorkspaceErrorKind.WriteResultUnknown, response.StatusCode, null);
                    }
                    var json = TryParseObject(text);
                    if (response.IsSuccessStatusCode) return (false, json);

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
                        //Google の文言だけでは、待てば直ることが分からないので、案内を足す
                        if (isPerMinuteQuota)
                        {
                            detail.Append(" A per-minute quota of the Google API was exceeded, and it did not recover while retrying.");
                            if (!isRead) detail.Append(" This request was not processed.");
                            detail.Append(" Wait about a minute and try again. If this happens often, reduce the requests, or request a higher quota in the Google Cloud console.");
                        }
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
            catch (InvalidOperationException)
            {
                //Content-Type の charset を .NET が知らない (手前のプロキシのエラーのページの Shift_JIS など。Google の応答は UTF-8)。
                //本文は受け取り終えているので、UTF-8 として読む (文字が化けても、JSON として読めないだけで、HTTP の状態で分類できる)
                try
                {
                    return Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(cancellationToken));
                }
                catch (Exception e) when (IsTransport(e, cancellationToken))
                {
                    return null;
                }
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

        //1 分ごとの割り当てを超えた 429 か。実物の Sheets API の形 (実測): error.details に、reason が RATE_LIMIT_EXCEEDED の ErrorInfo があり、
        //その metadata.quota_unit が "1/min/{project}/{user}" (サービス アカウントごとに 1 分 60 回)。1 分ごとでない割り当て (1 日ごとなど) は、待っても戻らないので入れない
        internal static bool IsPerMinuteQuota(JsonDocument? json)
        {
            if (json == null || !json.RootElement.TryGetProperty("error", out var error) || error.ValueKind != JsonValueKind.Object) return false;
            if (!error.TryGetProperty("details", out var details) || details.ValueKind != JsonValueKind.Array) return false;
            foreach (var detail in details.EnumerateArray())
            {
                if (detail.ValueKind != JsonValueKind.Object) continue;
                if (!detail.TryGetProperty("reason", out var reason) || reason.ValueKind != JsonValueKind.String || reason.GetString() != "RATE_LIMIT_EXCEEDED") continue;
                if (detail.TryGetProperty("metadata", out var metadata) && metadata.ValueKind == JsonValueKind.Object &&
                    metadata.TryGetProperty("quota_unit", out var unit) && unit.ValueKind == JsonValueKind.String &&
                    unit.GetString()!.StartsWith("1/min", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        //1 分ごとの割り当ての 429 を待つ間隔: 4・8・16 秒 (+ ゆらぎ。合わせて 30 秒ほど)。
        //実測 (2026-12-22): 断られ始めてから通るまでは、見た範囲で 15〜30 秒ほど。応答からは明ける時刻が分からない (Retry-After は無い。details の window_start_time の 60 秒後を過ぎても断られた)。
        //ふつうの間隔 (1・2・4 秒) では、ほぼ明けない。
        //1 分を待ち切る長さにはしない (画面の要求が、手前のプロキシの時間切れ (60 秒が多い) に掛かるため)。明けなければ、案内つきの ServiceUnavailable
        static TimeSpan GetQuotaBackoff(int attempt)
            => TimeSpan.FromSeconds(4 * Math.Pow(2, attempt - 1)) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 1000));

        static TimeSpan GetBackoff(int attempt)
            => TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
    }
}
