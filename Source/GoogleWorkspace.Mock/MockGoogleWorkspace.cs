using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace GoogleWorkspace.Mock
{
    /// <summary>モックの応答 (状態・本文・Retry-After)。</summary>
    public sealed record MockResponse(int Status, JsonNode? Body, int? RetryAfterSeconds = null);

    /// <summary>
    /// Google Workspace (OAuth 2.0 のトークン・Sheets API v4・Chat API v1) の偽物の状態と処理。応答の形は公開資料から作り、
    /// Sheets API のうち実物で見たもの (2026-12-17・18。Docs/Details/TestResults.md) は、実物の形に合わせてある。
    /// Chat API は、投稿・DM の検索・書式の種類を 2026-12-18 の実測に合わせた。エラーの応答 (400 / 401 / 403 / 404) とトークンの口は、実物の応答を見た (2026-12-18) が、モックはそれに合わせて直していない
    /// (同じ所は MockShapeTest が見張る。違う所と、実物で見ていない 5xx・Chat の 429 は Docs/GoogleWorkspaceMock.md の「実物との違い」)。
    /// データはこのプロセスの中だけにあり、<see cref="Reset"/> で初期データに戻る。スレッド安全 (全部の処理を 1 つのロックで行う)。
    /// </summary>
    public sealed class MockGoogleWorkspace
    {
        public const string ReadOnlyScope = "https://www.googleapis.com/auth/spreadsheets.readonly";
        public const string ReadWriteScope = "https://www.googleapis.com/auth/spreadsheets";
        public const string ChatBotScope = "https://www.googleapis.com/auth/chat.bot";

        readonly object _sync = new();
        readonly JsonObject _initial;
        List<MockSpreadsheet> _spreadsheets = new();
        Dictionary<string, string> _directMessages = new(StringComparer.Ordinal);
        HashSet<string> _spaces = new(StringComparer.Ordinal);
        //Chat の利用者の表示名 (users/… → 名前)・スペースの表示名・スペースの人のメンバー (DM のメンバーは _directMessages から引く)
        Dictionary<string, string> _userNames = new(StringComparer.Ordinal);
        Dictionary<string, string> _spaceDisplayNames = new(StringComparer.Ordinal);
        Dictionary<string, List<string>> _spaceMembers = new(StringComparer.Ordinal);
        readonly List<MockChatMessage> _messages = new();
        readonly Dictionary<string, HashSet<string>> _tokens = new(StringComparer.Ordinal);
        readonly List<MockRequest> _requests = new();
        readonly List<(MockFault Fault, int Seen)> _faults = new();
        int _tokenNumber;
        int _messageNumber;
        long _metadataNumber;

        /// <summary>
        /// サービス アカウントの公開鍵 (メールアドレス → 鍵)。登録したアカウントは JWT の署名を確かめる (登録の無いアカウントは署名を見ずに受け付ける)。
        /// </summary>
        public Dictionary<string, RSA> ServiceAccountKeys { get; } = new(StringComparer.Ordinal);

        /// <summary>
        /// 要求を処理する前に呼ぶ (ロックの中。タブを直接変えてよい)。読んでから書くまでの間のほかの人の変更を作るテスト用。
        /// </summary>
        public Action<MockRequest, MockGoogleWorkspace>? BeforeHandle { get; set; }

        /// <summary>
        /// true の間、values:batchUpdateByDataFilter の応答に updatedData を入れない (includeValuesInResponse を付けた要求にも)。
        /// 実物では見ていない形。応答から書いた行が分からないときの、コネクターの動きを確かめるために使う。
        /// </summary>
        public bool OmitUpdatedData { get; set; }

        /// <summary>
        /// Chat の一覧 (spaces.list・spaces.members.list) の 1 ページの枠の上限。小さくすると、続きのページ (nextPageToken) を作れる。
        /// </summary>
        public int ChatMaxPageSize { get; set; } = 1000;

        /// <summary>
        /// spaces.list で、スペース 1 つの後ろに置く「返さない枠」の数。実物は、返さないものもページの枠を使うので、
        /// 中身が空で nextPageToken だけのページを返すことがある (実測)。その形を作るテスト用。
        /// </summary>
        public int ChatHiddenSlotsAfterEachSpace { get; set; }

        /// <summary>トークンの有効期限 (秒)。</summary>
        public int TokenLifetimeSeconds { get; set; } = 3599;

        public MockGoogleWorkspace(JsonObject data)
        {
            _initial = (JsonObject)data.DeepClone();
            Reset();
        }

        public static MockGoogleWorkspace FromFile(string path)
        {
            var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? throw new InvalidDataException("The mock data is not a JSON object.");
            return new MockGoogleWorkspace(node);
        }

        /// <summary>初期データに戻す (投稿・トークン・要求の記録・失敗の仕込みも消す)。</summary>
        public void Reset()
        {
            lock (_sync)
            {
                _spreadsheets = new();
                foreach (var s in _initial["spreadsheets"] as JsonArray ?? new())
                {
                    var spreadsheet = new MockSpreadsheet { SpreadsheetId = s!["spreadsheetId"]!.GetValue<string>() };
                    foreach (var t in s["sheets"] as JsonArray ?? new())
                    {
                        var sheet = new MockSheet
                        {
                            SheetId = t!["sheetId"]?.GetValue<int>() ?? 0,
                            Title = t["title"]!.GetValue<string>(),
                            RowCount = t["rowCount"]?.GetValue<int>() ?? 1000,
                            FrozenRowCount = t["frozenRowCount"]?.GetValue<int>() ?? 0,
                            ProtectedColumns = (t["protectedColumns"] as JsonArray ?? new()).Select(e => e!.GetValue<int>()).ToList(),
                        };
                        foreach (var row in t["rows"] as JsonArray ?? new())
                            sheet.Rows.Add((row as JsonArray ?? new()).Select(MockCell.FromJson).ToList());
                        if (sheet.RowCount < sheet.Rows.Count) sheet.RowCount = sheet.Rows.Count;
                        spreadsheet.Sheets.Add(sheet);
                    }
                    _spreadsheets.Add(spreadsheet);
                }
                var chat = _initial["chat"] as JsonObject;
                _directMessages = new(StringComparer.Ordinal);
                foreach (var (user, space) in chat?["directMessages"] as JsonObject ?? new()) _directMessages[user] = space!.GetValue<string>();
                _spaces = new HashSet<string>((chat?["spaces"] as JsonArray ?? new()).Select(e => e!.GetValue<string>()), StringComparer.Ordinal);
                foreach (var dm in _directMessages.Values) _spaces.Add(dm);
                _userNames = new(StringComparer.Ordinal);
                foreach (var (user, name) in chat?["users"] as JsonObject ?? new()) _userNames[user] = name!.GetValue<string>();
                _spaceDisplayNames = new(StringComparer.Ordinal);
                _spaceMembers = new(StringComparer.Ordinal);
                foreach (var (space, detail) in chat?["spaceDetails"] as JsonObject ?? new())
                {
                    if (detail?["displayName"] is JsonNode displayName) _spaceDisplayNames[space] = displayName.GetValue<string>();
                    _spaceMembers[space] = (detail?["members"] as JsonArray ?? new()).Select(e => e!.GetValue<string>()).ToList();
                }
                _messages.Clear();
                _tokens.Clear();
                _requests.Clear();
                _faults.Clear();
            }
        }

        // ---------------------------------------------------------------- 確かめる道具

        /// <summary>受けた要求 (古い順)。</summary>
        public List<MockRequest> Requests
        {
            get { lock (_sync) return _requests.ToList(); }
        }

        public void ClearRequests()
        {
            lock (_sync) _requests.Clear();
        }

        /// <summary>Chat の投稿 (古い順)。</summary>
        public List<MockChatMessage> Messages
        {
            get { lock (_sync) return _messages.ToList(); }
        }

        public void AddFault(MockFault fault)
        {
            lock (_sync) _faults.Add((fault, 0));
        }

        public void ClearFaults()
        {
            lock (_sync) _faults.Clear();
        }

        /// <summary>出したトークンを全部無効にする (次の API の要求は 401。トークンの期限切れ・取り消しの代わり)。</summary>
        public void RevokeTokens()
        {
            lock (_sync) _tokens.Clear();
        }

        /// <summary>タブを変える (テストの準備)。変えたあとのタブの写しではなく、モックが持つタブそのものを渡す。</summary>
        public void EditSheet(string spreadsheetId, int sheetId, Action<MockSheet> edit)
        {
            lock (_sync) edit(FindSpreadsheet(spreadsheetId)!.Sheets.First(e => e.SheetId == sheetId));
        }

        /// <summary>行に目印を直接付ける (テストの準備。row は 1 始まり。外しそこねた目印が溜まった形を作る。上限は見ない)。</summary>
        public void AddDeveloperMetadata(string spreadsheetId, int sheetId, int row, string key, string value)
        {
            lock (_sync)
            {
                var spreadsheet = FindSpreadsheet(spreadsheetId)!;
                var sheet = spreadsheet.Sheets.First(e => e.SheetId == sheetId);
                while (sheet.Rows.Count < row) sheet.Rows.Add(new());
                spreadsheet.DeveloperMetadata.Add(new MockDeveloperMetadata { MetadataId = ++_metadataNumber + 1000, Key = key, Value = value, Visibility = "PROJECT", Sheet = sheet, Row = sheet.Rows[row - 1] });
            }
        }

        /// <summary>タブの写し。</summary>
        public MockSheet GetSheet(string spreadsheetId, int sheetId)
        {
            lock (_sync) return FindSpreadsheet(spreadsheetId)!.Sheets.First(e => e.SheetId == sheetId).Clone();
        }

        /// <summary>タブを足す (テストの準備)。</summary>
        public void AddSheet(string spreadsheetId, MockSheet sheet)
        {
            lock (_sync) FindSpreadsheet(spreadsheetId)!.Sheets.Add(sheet);
        }

        /// <summary>ブックに残っている Developer Metadata の数 (消えた行の Metadata は数えない)。</summary>
        public int DeveloperMetadataCount(string spreadsheetId)
        {
            lock (_sync)
            {
                var spreadsheet = FindSpreadsheet(spreadsheetId)!;
                PruneMetadata(spreadsheet);
                return spreadsheet.DeveloperMetadata.Count;
            }
        }

        /// <summary>ブックの Developer Metadata を全部消す (キーで指す deleteDeveloperMetadata での掃除を、ほかの人がした形)。行は変えない。</summary>
        public void ClearDeveloperMetadata(string spreadsheetId)
        {
            lock (_sync) FindSpreadsheet(spreadsheetId)!.DeveloperMetadata.Clear();
        }

        //行が消えた Metadata を消す
        static void PruneMetadata(MockSpreadsheet spreadsheet) => spreadsheet.DeveloperMetadata.RemoveAll(e => e.RowNumber == null || !spreadsheet.Sheets.Contains(e.Sheet));

        MockSpreadsheet? FindSpreadsheet(string id) => _spreadsheets.FirstOrDefault(e => e.SpreadsheetId == id);

        // ---------------------------------------------------------------- 入口

        /// <summary>要求 1 つを処理する。fault は仕込んだ失敗のうち、この要求に当たったもの (処理の前に決まる。DropAfter のときは処理した結果も返す)。</summary>
        public (MockResponse Response, MockFault? Fault) Handle(string method, string rawPath, string path, Dictionary<string, string> query, List<string> ranges, string body, string? authorization)
        {
            lock (_sync)
            {
                var request = new MockRequest(method, path, query, body);
                _requests.Add(request);
                BeforeHandle?.Invoke(request, this);
                MockFault? fault = null;
                for (var i = 0; i < _faults.Count; i++)
                {
                    var (f, seen) = _faults[i];
                    if (f.Method != null && !string.Equals(f.Method, method, StringComparison.OrdinalIgnoreCase)) continue;
                    if (f.PathContains != null && !path.Contains(f.PathContains, StringComparison.Ordinal)) continue;
                    _faults[i] = (f, seen + 1);
                    if (seen < f.Skip) continue;
                    if (f.Skip + f.Count <= seen) continue;
                    fault = f;
                    break;
                }
                //実測 (2026-12-22): Sheets API の 429 は、1 分ごとの割り当ての形で、Retry-After が無い。文言も Retry-After も仕込まない 429 は、その形にする
                if (fault is { Mode: "Status", Status: 429, Message: null, RetryAfterSeconds: null } && path.StartsWith("/v4/spreadsheets/", StringComparison.Ordinal))
                    return (SheetsQuotaError(method == "GET" || path.EndsWith(":batchGetByDataFilter", StringComparison.Ordinal)), fault);
                if (fault is { Mode: "Status" }) return (Error(fault.Status, fault.Message ?? "Injected fault", StatusName(fault.Status), fault.RetryAfterSeconds), fault);
                if (fault is { Mode: "DropBefore" }) return (Error(500, "dropped", "INTERNAL"), fault);
                try
                {
                    return (Dispatch(method, rawPath, path, query, ranges, body, authorization), fault);
                }
                catch (MockError e)
                {
                    return (Error(e.Status, e.Message, StatusName(e.Status)), fault);
                }
            }
        }

        sealed class MockError(int status, string message) : Exception(message)
        {
            public int Status { get; } = status;
        }

        static string StatusName(int status) => status switch
        {
            400 => "INVALID_ARGUMENT",
            401 => "UNAUTHENTICATED",
            403 => "PERMISSION_DENIED",
            404 => "NOT_FOUND",
            409 => "ALREADY_EXISTS",
            429 => "RESOURCE_EXHAUSTED",
            503 => "UNAVAILABLE",
            _ => "INTERNAL",
        };

        //保護された範囲への書き込みを断る文言 (実測。REQ-01 の 38)。403 でなく 400 INVALID_ARGUMENT。要求の形によって前置きが付く
        const string ProtectedMessage = "You are trying to edit a protected cell or object. Please contact the spreadsheet owner to remove protection if you need to edit.";

        //タブごとの目印の入れ物の大きさ (キーと値の文字数の合計。実測。REQ-01 の 33: 50 文字の目印が 600 個・54 文字の目印が 555 個まで入る)
        const int MetadataStorageLimit = 30000;

        static MockResponse Error(int status, string message, string statusName, int? retryAfter = null)
            => new(status, new JsonObject { ["error"] = new JsonObject { ["code"] = status, ["message"] = message, ["status"] = statusName } }, retryAfter);

        //Sheets API の割り当ての 429 (実測の形。プロジェクトの番号と窓の始まりの時刻は作り物)。読み出しと書き込みで、割り当ての名前が違う。
        //POST の読み出し (values:batchGetByDataFilter) がどちらの割り当てに数えられるかは、実物で見ていない (モックは読み出しにしている)
        static MockResponse SheetsQuotaError(bool isRead)
        {
            var (metric, limit, name, id) = isRead
                ? ("Read requests", "Read requests per minute per user", "ReadRequestsPerMinutePerUser", "read_requests")
                : ("Write requests", "Write requests per minute per user", "WriteRequestsPerMinutePerUser", "write_requests");
            return new(429, new JsonObject
            {
                ["error"] = new JsonObject
                {
                    ["code"] = 429,
                    ["message"] = $"Quota exceeded for quota metric '{metric}' and limit '{limit}' of service 'sheets.googleapis.com' for consumer 'project_number:100000000001'.",
                    ["status"] = "RESOURCE_EXHAUSTED",
                    ["details"] = new JsonArray(
                        new JsonObject
                        {
                            ["@type"] = "type.googleapis.com/google.rpc.ErrorInfo",
                            ["reason"] = "RATE_LIMIT_EXCEEDED",
                            ["domain"] = "googleapis.com",
                            ["metadata"] = new JsonObject
                            {
                                ["quota_metric"] = "sheets.googleapis.com/" + id,
                                ["quota_unit"] = "1/min/{project}/{user}",
                                ["quota_location"] = "global",
                                ["consumer"] = "projects/100000000001",
                                ["quota_limit"] = name,
                                ["window_start_time"] = "1797900000",
                                ["quota_limit_value"] = "60",
                                ["service"] = "sheets.googleapis.com",
                            },
                        },
                        new JsonObject
                        {
                            ["@type"] = "type.googleapis.com/google.rpc.Help",
                            ["links"] = new JsonArray(new JsonObject
                            {
                                ["description"] = "Request a higher quota limit.",
                                ["url"] = "https://cloud.google.com/docs/quotas/help/request_increase",
                            }),
                        }),
                },
            });
        }

        MockResponse Dispatch(string method, string rawPath, string path, Dictionary<string, string> query, List<string> ranges, string body, string? authorization)
        {
            if (path == "/token")
            {
                if (method != "POST") throw new MockError(405, "Method not allowed.");
                return Token(body);
            }
            if (path.StartsWith("/v4/spreadsheets/", StringComparison.Ordinal))
            {
                var scopes = Authorize(authorization);
                return Sheets(method, rawPath, query, ranges, body, scopes);
            }
            if (path.StartsWith("/v1/spaces", StringComparison.Ordinal))
            {
                var scopes = Authorize(authorization);
                if (!scopes.Contains(ChatBotScope)) throw new MockError(403, "Request had insufficient authentication scopes.");
                return Chat(method, path, query, body);
            }
            throw new MockError(404, "Not found.");
        }

        HashSet<string> Authorize(string? authorization)
        {
            if (authorization == null || !authorization.StartsWith("Bearer ", StringComparison.Ordinal) || !_tokens.TryGetValue(authorization[7..], out var scopes))
                throw new MockError(401, "Request had invalid authentication credentials.");
            return scopes;
        }

        // ---------------------------------------------------------------- トークン

        static byte[] FromBase64Url(string text)
        {
            var s = text.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4));
        }

        //サービス アカウントの JWT (RS256) を確かめてトークンを出す
        MockResponse Token(string body)
        {
            var form = body.Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(e => e.Split('=', 2))
                .ToDictionary(e => Uri.UnescapeDataString(e[0].Replace('+', ' ')), e => e.Length == 2 ? Uri.UnescapeDataString(e[1].Replace('+', ' ')) : string.Empty);
            MockResponse Fail(string error, string description) => new(400, new JsonObject { ["error"] = error, ["error_description"] = description });
            if (form.GetValueOrDefault("grant_type") != "urn:ietf:params:oauth:grant-type:jwt-bearer") return Fail("unsupported_grant_type", "Invalid grant_type.");
            var parts = form.GetValueOrDefault("assertion", string.Empty).Split('.');
            if (parts.Length != 3) return Fail("invalid_grant", "Invalid JWT.");
            JsonObject header, payload;
            try
            {
                header = JsonNode.Parse(FromBase64Url(parts[0])) as JsonObject ?? throw new FormatException();
                payload = JsonNode.Parse(FromBase64Url(parts[1])) as JsonObject ?? throw new FormatException();
            }
            catch (Exception e) when (e is FormatException or JsonException)
            {
                return Fail("invalid_grant", "Invalid JWT.");
            }
            if (header["alg"]?.GetValue<string>() != "RS256") return Fail("invalid_grant", "Invalid JWT signature algorithm.");
            var iss = payload["iss"]?.GetValue<string>() ?? string.Empty;
            var scope = payload["scope"]?.GetValue<string>() ?? string.Empty;
            var aud = payload["aud"]?.GetValue<string>() ?? string.Empty;
            var iat = payload["iat"]?.GetValue<long>() ?? 0;
            var exp = payload["exp"]?.GetValue<long>() ?? 0;
            if (iss.Length == 0 || scope.Length == 0 || !aud.EndsWith("/token", StringComparison.Ordinal) || exp <= iat || 3600 < exp - iat)
                return Fail("invalid_grant", "Invalid JWT claims.");
            if (ServiceAccountKeys.TryGetValue(iss, out var key))
            {
                var signature = FromBase64Url(parts[2]);
                if (!key.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    return Fail("invalid_grant", "Invalid JWT Signature.");
            }
            else if (ServiceAccountKeys.Count != 0)
            {
                return Fail("invalid_grant", "Invalid JWT Signature.");
            }
            var token = "mock-access-token-" + (++_tokenNumber).ToString(CultureInfo.InvariantCulture);
            _tokens[token] = new HashSet<string>(scope.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
            return new MockResponse(200, new JsonObject { ["access_token"] = token, ["expires_in"] = TokenLifetimeSeconds, ["token_type"] = "Bearer" });
        }

        // ---------------------------------------------------------------- Sheets

        static readonly Regex CellPattern = new("^([A-Z]+)([0-9]+)$", RegexOptions.CultureInvariant);
        static readonly Regex RowsPattern = new("^([0-9]+)$", RegexOptions.CultureInvariant);

        //A1 記法 → タブと範囲 (行・列は 1 始まり。列の最後は null なら右端まで)
        (MockSheet Sheet, int FirstRow, int LastRow, int FirstColumn, int? LastColumn) ParseRange(MockSpreadsheet spreadsheet, string range)
        {
            var separator = range.LastIndexOf('!');
            var title = separator < 0 ? range : range[..separator];
            var cells = separator < 0 ? string.Empty : range[(separator + 1)..];
            if (2 <= title.Length && title[0] == '\'' && title[^1] == '\'') title = title[1..^1].Replace("''", "'");
            var sheet = spreadsheet.Sheets.FirstOrDefault(e => e.Title == title) ?? throw new MockError(400, "Unable to parse range: " + range);
            if (cells.Length == 0) return (sheet, 1, sheet.RowCount, 1, null);
            var ends = cells.Split(':');
            if (ends.Length != 2) throw new MockError(400, "Unable to parse range: " + range);
            if (RowsPattern.IsMatch(ends[0]) && RowsPattern.IsMatch(ends[1]))
                return (sheet, int.Parse(ends[0], CultureInfo.InvariantCulture), int.Parse(ends[1], CultureInfo.InvariantCulture), 1, null);
            var a = CellPattern.Match(ends[0]);
            var b = CellPattern.Match(ends[1]);
            if (!a.Success || !b.Success) throw new MockError(400, "Unable to parse range: " + range);
            return (sheet, int.Parse(a.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(b.Groups[2].Value, CultureInfo.InvariantCulture), ColumnNumber(a.Groups[1].Value), ColumnNumber(b.Groups[1].Value));
        }

        static int ColumnNumber(string letters) => letters.Aggregate(0, (n, c) => n * 26 + (c - 'A' + 1));

        static string ColumnLetter(int number)
        {
            var text = string.Empty;
            for (var n = number; 0 < n; n = (n - 1) / 26) text = (char)('A' + (n - 1) % 26) + text;
            return text;
        }

        //Sheets API と同じく、英数字と _ だけのタイトルは引用符を付けない
        static string RangeTitle(string title) => Regex.IsMatch(title, "^[A-Za-z0-9_]+$") ? title : "'" + title.Replace("'", "''") + "'";

        static int LastColumn(MockSheet sheet) => Math.Max(1, sheet.Rows.Select(r => r.Count).DefaultIfEmpty(0).Max());

        //行の、値のある最後の列 (1 始まり。無ければ 0)
        static int LastValueColumn(List<MockCell?> cells)
        {
            for (var c = cells.Count; 0 < c; c--) if (cells[c - 1] is { IsEmpty: false }) return c;
            return 0;
        }

        //応答の A1 記法 (行・列は 1 始まり)
        static string A1Range(MockSheet sheet, int firstColumn, int firstRow, int lastColumn, int lastRow)
            => RangeTitle(sheet.Title) + "!" + ColumnLetter(firstColumn) + firstRow.ToString(CultureInfo.InvariantCulture) + ":" +
                ColumnLetter(lastColumn) + lastRow.ToString(CultureInfo.InvariantCulture);

        MockResponse Sheets(string method, string rawPath, Dictionary<string, string> query, List<string> ranges, string body, HashSet<string> scopes)
        {
            //rawPath = /v4/spreadsheets/{id}[...]。範囲は %エンコードのまま来るので、区切り (/・:append など) は復号の前に見る
            var rest = rawPath["/v4/spreadsheets/".Length..];
            var slash = rest.IndexOf('/');
            var idPart = slash < 0 ? rest : rest[..slash];
            var after = slash < 0 ? string.Empty : rest[(slash + 1)..];
            var isBatchUpdate = idPart.EndsWith(":batchUpdate", StringComparison.Ordinal);
            if (isBatchUpdate) idPart = idPart[..^":batchUpdate".Length];
            var spreadsheet = FindSpreadsheet(Uri.UnescapeDataString(idPart)) ?? throw new MockError(404, "Requested entity was not found.");
            var canRead = scopes.Contains(ReadOnlyScope) || scopes.Contains(ReadWriteScope);
            var canWrite = scopes.Contains(ReadWriteScope);
            if (!canRead) throw new MockError(403, "Request had insufficient authentication scopes.");

            if (isBatchUpdate && after.Length == 0 && method == "POST")
            {
                if (!canWrite) throw new MockError(403, "Request had insufficient authentication scopes.");
                return BatchUpdate(spreadsheet, body);
            }
            if (after.Length == 0 && method == "GET") return GetSpreadsheet(spreadsheet, query, ranges);
            PruneMetadata(spreadsheet);
            //目印の GET と、目印で指す読み出しは、読むだけのスコープでは通らない (実測。REQ-01 の 35。グリッドの読み出しは通る)
            if (after.StartsWith("developerMetadata/", StringComparison.Ordinal) && method == "GET")
            {
                if (!canWrite) throw new MockError(403, "Request had insufficient authentication scopes.");
                var id = long.TryParse(Uri.UnescapeDataString(after["developerMetadata/".Length..]), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1;
                var metadata = spreadsheet.DeveloperMetadata.FirstOrDefault(e => e.MetadataId == id) ?? throw new MockError(404, "No developer metadata with ID " + id.ToString(CultureInfo.InvariantCulture) + ".");
                return new MockResponse(200, MetadataJson(metadata));
            }
            if (after == "values:batchGetByDataFilter" && method == "POST")
            {
                if (!canWrite) throw new MockError(403, "Request had insufficient authentication scopes.");
                return BatchGetByDataFilter(spreadsheet, body);
            }
            if (after == "values:batchUpdateByDataFilter" && method == "POST")
            {
                if (!canWrite) throw new MockError(403, "Request had insufficient authentication scopes.");
                return BatchUpdateByDataFilter(spreadsheet, body);
            }
            if (after == "values:batchUpdate" && method == "POST")
            {
                if (!canWrite) throw new MockError(403, "Request had insufficient authentication scopes.");
                return ValuesBatchUpdate(spreadsheet, body);
            }
            if (after.StartsWith("values/", StringComparison.Ordinal))
            {
                var rangePart = after["values/".Length..];
                if (rangePart.EndsWith(":append", StringComparison.Ordinal) && method == "POST")
                {
                    if (!canWrite) throw new MockError(403, "Request had insufficient authentication scopes.");
                    return Append(spreadsheet, Uri.UnescapeDataString(rangePart[..^":append".Length]), query, body);
                }
                if (method == "GET") return GetValues(spreadsheet, Uri.UnescapeDataString(rangePart), query);
            }
            throw new MockError(404, "Not found.");
        }

        MockResponse GetSpreadsheet(MockSpreadsheet spreadsheet, Dictionary<string, string> query, List<string> ranges)
        {
            var fields = query.GetValueOrDefault("fields") ?? string.Empty;
            var withData = fields.Contains("data", StringComparison.Ordinal) || query.GetValueOrDefault("includeGridData") == "true";
            var sheets = new JsonArray();
            if (!withData)
            {
                for (var i = 0; i < spreadsheet.Sheets.Count; i++)
                {
                    var sheet = spreadsheet.Sheets[i];
                    var grid = new JsonObject { ["rowCount"] = sheet.RowCount, ["columnCount"] = Math.Max(26, LastColumn(sheet)) };
                    //実測: 固定した行が無ければ、項目ごと無い
                    if (sheet.FrozenRowCount != 0) grid["frozenRowCount"] = sheet.FrozenRowCount;
                    //実測 (REQ-01 の 2): タブの ID・並びの番号は 0 でも入る
                    var properties = new JsonObject
                    {
                        ["sheetId"] = sheet.SheetId,
                        ["title"] = sheet.Title,
                        ["index"] = i,
                        ["sheetType"] = "GRID",
                        ["gridProperties"] = grid,
                    };
                    sheets.Add(new JsonObject { ["properties"] = properties });
                }
                return new MockResponse(200, new JsonObject { ["spreadsheetId"] = spreadsheet.SpreadsheetId, ["sheets"] = sheets });
            }

            var cellFields = CellFields.Parse(fields);
            foreach (var range in ranges)
            {
                var (sheet, firstRow, lastRow, firstColumn, lastColumn) = ParseRange(spreadsheet, range);
                var rowData = new JsonArray();
                var last = Math.Min(lastRow, sheet.Rows.Count);
                for (var r = firstRow; r <= last; r++)
                {
                    var values = new JsonArray();
                    var cells = sheet.Rows[r - 1];
                    var end = Math.Min(lastColumn ?? cells.Count, cells.Count);
                    for (var c = firstColumn; c <= end; c++) values.Add(GridCell(cells[c - 1], cellFields));
                    //実測 (REQ-01 の 61): 行の末尾の空のセルは無い・途中の空のセルと全部が空の行は {}
                    while (values.Count != 0 && values[^1] is JsonObject o && o.Count == 0) values.RemoveAt(values.Count - 1);
                    rowData.Add(values.Count == 0 ? new JsonObject() : new JsonObject { ["values"] = values });
                }
                //実測 (REQ-01 の 61): タブの末尾の空の行は無い
                while (rowData.Count != 0 && rowData[^1] is JsonObject o && o.Count == 0) rowData.RemoveAt(rowData.Count - 1);
                //実測 (REQ-01 の 2・61): タブの ID は 0 でも入る。読んだ範囲の始まり (startRow・startColumn) は 0 のとき無く、1 以上のとき入る
                var data = new JsonObject();
                if (firstRow != 1) data["startRow"] = firstRow - 1;
                if (firstColumn != 1) data["startColumn"] = firstColumn - 1;
                data["rowData"] = rowData;
                var properties = new JsonObject { ["sheetId"] = sheet.SheetId, ["title"] = sheet.Title };
                //実測: 範囲つきの読み出しでも、gridProperties はタブの全体の行数 (範囲の行数ではない)。固定した行が無ければ、項目ごと無い
                if (fields.Contains("gridProperties", StringComparison.Ordinal))
                {
                    var grid = new JsonObject { ["rowCount"] = sheet.RowCount };
                    if (sheet.FrozenRowCount != 0) grid["frozenRowCount"] = sheet.FrozenRowCount;
                    properties["gridProperties"] = grid;
                }
                sheets.Add(new JsonObject
                {
                    ["properties"] = properties,
                    ["data"] = new JsonArray(data),
                });
            }
            return new MockResponse(200, new JsonObject { ["spreadsheetId"] = spreadsheet.SpreadsheetId, ["sheets"] = sheets });
        }

        //画面のエラーの文字 → ErrorValue.type
        static string ErrorType(string text) => text switch
        {
            "#NULL!" => "NULL_VALUE",
            "#DIV/0!" => "DIVIDE_BY_ZERO",
            "#VALUE!" => "VALUE",
            "#REF!" => "REF",
            "#NAME?" => "NAME",
            "#NUM!" => "NUM",
            "#N/A" => "N_A",
            _ => "ERROR",
        };

        /// <summary>
        /// グリッドのセル (CellData) のうち、fields で求められた項目。実物は fields に無い項目を返さない。
        /// モックが見分けるのは effectiveValue・effectiveFormat・userEnteredValue (全体か formulaValue だけか) だけで、fields にセルの指定が無ければ全部を返す。
        /// </summary>
        readonly record struct CellFields(bool EffectiveValue, bool Format, bool UserEntered, bool FormulaOnly)
        {
            public static CellFields Parse(string fields)
            {
                if (!fields.Contains("values", StringComparison.Ordinal)) return new(true, true, true, false);
                var formulaOnly = fields.Contains("userEnteredValue/formulaValue", StringComparison.Ordinal) || fields.Contains("userEnteredValue(formulaValue)", StringComparison.Ordinal);
                return new(fields.Contains("effectiveValue", StringComparison.Ordinal), fields.Contains("effectiveFormat", StringComparison.Ordinal),
                    fields.Contains("userEnteredValue", StringComparison.Ordinal), formulaOnly);
            }
        }

        //CellData (userEnteredValue・effectiveValue・effectiveFormat.numberFormat.type)。実測 (REQ-01 の 61〜63) の形:
        //numberValue の 0 と boolValue の false は入る。計算の結果が空の数式 (="") は effectiveValue が無い。エラーの N_A は message が無い (ほかの種類の message の文言は実物と違う)。
        //数式でないエラーのセル (書式が自動のセルに打った・USER_ENTERED で書いたエラーの文字) は、userEnteredValue も effectiveValue も errorValue で、type だけ (message は無い)。
        //fields に書式があれば、値が無く書式だけのセルも返る。fields が userEnteredValue/formulaValue のとき、数式でないセルは userEnteredValue: {}
        static JsonObject GridCell(MockCell? cell, CellFields fields)
        {
            var o = new JsonObject();
            if (cell == null) return o;
            JsonObject Extended(object value) => value switch
            {
                string s => new JsonObject { ["stringValue"] = s },
                bool b => new JsonObject { ["boolValue"] = b },
                decimal d => new JsonObject { ["numberValue"] = d },
                _ => new JsonObject(),
            };
            if (!cell.IsEmpty)
            {
                //配列数式が流し込んだ値のセルは、入力が無い (実測: fields が userEnteredValue でも userEnteredValue/formulaValue でも、userEnteredValue は無い)
                if (fields.UserEntered && !cell.Spill)
                {
                    if (cell.Formula != null) o["userEnteredValue"] = new JsonObject { ["formulaValue"] = cell.Formula };
                    else if (fields.FormulaOnly) o["userEnteredValue"] = new JsonObject();
                    else if (cell.Error != null) o["userEnteredValue"] = new JsonObject { ["errorValue"] = new JsonObject { ["type"] = ErrorType(cell.Error) } };
                    else if (cell.Value != null) o["userEnteredValue"] = Extended(cell.Value);
                }
                if (fields.EffectiveValue)
                {
                    if (cell.Error != null)
                    {
                        var error = new JsonObject { ["type"] = ErrorType(cell.Error) };
                        //打ったエラーの文字 (数式でも流し込み先でもない) には、message が無い
                        if (cell.Error != "#N/A" && (cell.Formula != null || cell.Spill)) error["message"] = "error";
                        o["effectiveValue"] = new JsonObject { ["errorValue"] = error };
                    }
                    else if (cell.Value != null)
                    {
                        o["effectiveValue"] = Extended(cell.Value);
                    }
                }
            }
            if (fields.Format && cell.Format != null) o["effectiveFormat"] = new JsonObject { ["numberFormat"] = new JsonObject { ["type"] = cell.Format } };
            return o;
        }

        //values.get。UNFORMATTED_VALUE は値 (エラーはエラーの文字)・FORMULA は数式の文字。末尾の空のセルと空の行は省く
        MockResponse GetValues(MockSpreadsheet spreadsheet, string range, Dictionary<string, string> query)
        {
            var render = query.GetValueOrDefault("valueRenderOption") ?? "FORMATTED_VALUE";
            if (render is not ("UNFORMATTED_VALUE" or "FORMULA")) throw new MockError(400, "The mock supports only UNFORMATTED_VALUE and FORMULA.");
            if (render == "UNFORMATTED_VALUE" && query.GetValueOrDefault("dateTimeRenderOption") != "SERIAL_NUMBER")
                throw new MockError(400, "The mock supports only dateTimeRenderOption=SERIAL_NUMBER.");
            var (sheet, firstRow, lastRow, firstColumn, lastColumn) = ParseRange(spreadsheet, range);
            var lastColumnNumber = lastColumn ?? Math.Max(26, LastColumn(sheet));
            var rows = new JsonArray();
            var pending = 0;
            for (var r = firstRow; r <= Math.Min(lastRow, sheet.Rows.Count); r++)
            {
                var cells = sheet.Rows[r - 1];
                var values = new List<JsonNode?>();
                for (var c = firstColumn; c <= Math.Min(lastColumnNumber, cells.Count); c++)
                {
                    var cell = cells[c - 1];
                    JsonNode? value = cell == null || cell.IsEmpty ? JsonValue.Create(string.Empty)
                        : render == "FORMULA" && cell.Formula != null ? JsonValue.Create(cell.Formula)
                        : cell.Error != null ? JsonValue.Create(cell.Error)
                        : cell.Value switch
                        {
                            string s => JsonValue.Create(s),
                            bool b => JsonValue.Create(b),
                            decimal d => JsonValue.Create(d),
                            _ => JsonValue.Create(string.Empty),
                        };
                    values.Add(value);
                }
                while (values.Count != 0 && values[^1] is JsonValue v && v.TryGetValue<string>(out var s) && s.Length == 0) values.RemoveAt(values.Count - 1);
                if (values.Count == 0)
                {
                    pending++;
                    continue;
                }
                for (; 0 < pending; pending--) rows.Add(new JsonArray());
                rows.Add(new JsonArray(values.ToArray()));
            }
            var result = new JsonObject
            {
                ["range"] = RangeTitle(sheet.Title) + "!" + ColumnLetter(firstColumn) + firstRow.ToString(CultureInfo.InvariantCulture) + ":" +
                    ColumnLetter(lastColumnNumber) + lastRow.ToString(CultureInfo.InvariantCulture),
                ["majorDimension"] = "ROWS",
            };
            if (rows.Count != 0) result["values"] = rows;
            return new MockResponse(200, result);
        }

        static MockCell? RawCell(JsonNode? node)
        {
            var value = MockCell.ToValue(node);
            return value == null ? null : new MockCell { Value = value };
        }

        //values.append (RAW・INSERT_ROWS)。実測 (REQ-01 の 19・20・22) の形:
        //表 (tableRange) は、範囲の始まりの行から下で最初の、値のある行のかたまり (全部が空の行の手前まで)。そのすぐ下に行を挿し込む。
        //途中に全部が空の行があれば、その上に入り、空の行とその下の行は下へずれる (既にある値を上書きしない)。
        //実測 (2026-12-28): 範囲のセル (範囲の行と列の中) に値が 1 つも無ければ、表は無い。すぐ下の行や、同じ行の範囲の外の列に値があっても、
        //範囲の始まりの行に行を挿し込み (そこにあった行は下へずれる)、tableRange を返さない。範囲の中のどれかの列に値があれば、その行から表になる
        //null のセルは書かず、数えない。"" のセルは値の無いセルになるが、数える。updatedRange は最後の null でない列まで
        MockResponse Append(MockSpreadsheet spreadsheet, string range, Dictionary<string, string> query, string body)
        {
            if (query.GetValueOrDefault("valueInputOption") != "RAW") throw new MockError(400, "The mock supports only valueInputOption=RAW.");
            if (query.GetValueOrDefault("insertDataOption") != "INSERT_ROWS") throw new MockError(400, "The mock supports only insertDataOption=INSERT_ROWS.");
            var (sheet, firstRow, lastRow, firstColumn, lastColumn) = ParseRange(spreadsheet, range);
            //実測: 列を保護しているタブは、その列に値を書かなくても (null でも)、行を挿し込めない。前置きは付かない
            if (sheet.ProtectedColumns.Count != 0) throw new MockError(400, ProtectedMessage);
            var values = (JsonNode.Parse(body)?["values"] as JsonArray) ?? throw new MockError(400, "values is required.");
            var tableFirst = Math.Max(firstRow, 1);
            while (tableFirst <= sheet.Rows.Count && sheet.IsEmptyRow(tableFirst)) tableFirst++;
            var rangeHasValue = Enumerable.Range(Math.Max(firstRow, 1), Math.Max(0, Math.Min(lastRow, sheet.Rows.Count) - Math.Max(firstRow, 1) + 1))
                .Any(r => sheet.Rows[r - 1].Skip(firstColumn - 1).Take(lastColumn is { } last ? last - firstColumn + 1 : int.MaxValue).Any(e => e is { IsEmpty: false }));
            var hasTable = rangeHasValue && tableFirst <= sheet.Rows.Count;
            var tableLast = tableFirst;
            while (hasTable && !sheet.IsEmptyRow(tableLast + 1)) tableLast++;
            //範囲のセルに値が無いとき (値のある行が 1 つも無いタブも) は、範囲の始まりの行に挿し込み、tableRange を返さない
            var at = hasTable ? tableLast + 1 : Math.Max(firstRow, 1);
            var result = new JsonObject { ["spreadsheetId"] = spreadsheet.SpreadsheetId };
            if (hasTable)
            {
                var tableLastColumn = Math.Max(firstColumn, Enumerable.Range(tableFirst, tableLast - tableFirst + 1).Max(r => LastValueColumn(sheet.Rows[r - 1])));
                //セル 1 つだけの表は、Title!A1 の形 (実測。A1:A1 にならない)
                result["tableRange"] = tableFirst == tableLast && tableLastColumn == firstColumn
                    ? RangeTitle(sheet.Title) + "!" + ColumnLetter(firstColumn) + tableFirst.ToString(CultureInfo.InvariantCulture)
                    : A1Range(sheet, firstColumn, tableFirst, tableLastColumn, tableLast);
            }
            var count = 0;
            var cellCount = 0;
            var columns = new HashSet<int>();
            foreach (var row in values)
            {
                var cells = (row as JsonArray ?? new()).ToList();
                var newRow = new List<MockCell?>();
                for (var c = 1; c < firstColumn; c++) newRow.Add(null);
                newRow.AddRange(cells.Select(RawCell));
                for (var c = 0; c < cells.Count; c++)
                {
                    if (cells[c] == null) continue;
                    columns.Add(c);
                    cellCount++;
                }
                while (sheet.Rows.Count < at - 1) sheet.Rows.Add(new());
                sheet.Rows.Insert(at - 1 + count, newRow);
                sheet.RowCount++;
                //"" も、配列数式の流し込みを邪魔する (実測)。null は邪魔しない
                for (var c = 0; c < cells.Count; c++)
                    if (cells[c] != null) sheet.BlockArrays(at + count, firstColumn - 1 + c);
                count++;
            }
            result["updates"] = new JsonObject
            {
                ["spreadsheetId"] = spreadsheet.SpreadsheetId,
                ["updatedRange"] = A1Range(sheet, firstColumn, at, firstColumn + columns.DefaultIfEmpty(0).Max(), at + count - 1),
                ["updatedRows"] = count,
                ["updatedColumns"] = columns.Count,
                ["updatedCells"] = cellCount,
            };
            return new MockResponse(200, result);
        }

        //values.batchUpdate (RAW)
        MockResponse ValuesBatchUpdate(MockSpreadsheet spreadsheet, string body)
        {
            var request = JsonNode.Parse(body) as JsonObject ?? throw new MockError(400, "Invalid body.");
            if (request["valueInputOption"]?.GetValue<string>() != "RAW") throw new MockError(400, "The mock supports only valueInputOption=RAW.");
            var cellsUpdated = 0;
            foreach (var data in request["data"] as JsonArray ?? new())
            {
                var (sheet, firstRow, _, firstColumn, _) = ParseRange(spreadsheet, data!["range"]!.GetValue<string>());
                var r = firstRow;
                foreach (var row in data["values"] as JsonArray ?? new())
                {
                    var c = firstColumn;
                    foreach (var value in row as JsonArray ?? new())
                    {
                        //null のセルは書かない (飛ばす。数えない)
                        if (value == null) { c++; continue; }
                        if (sheet.ProtectedColumns.Contains(c - 1)) throw new MockError(400, ProtectedMessage);
                        sheet.SetCell(r, c - 1, RawCell(value));
                        sheet.BlockArrays(r, c - 1);
                        c++;
                        cellsUpdated++;
                    }
                    r++;
                }
            }
            return new MockResponse(200, new JsonObject { ["spreadsheetId"] = spreadsheet.SpreadsheetId, ["totalUpdatedCells"] = cellsUpdated });
        }

        //spreadsheets.batchUpdate (deleteDimension と appendDimension の行・updateSheetProperties の title・createDeveloperMetadata・deleteDeveloperMetadata だけ)
        //実物は、どれかの要求が断られると全部を行わない (実測)。モックは順に行い、断られたら、要求の前の状態に戻す
        MockResponse BatchUpdate(MockSpreadsheet spreadsheet, string body)
        {
            //この口が変えるもの: タブの行の並び (行そのものは変えない)・行数・タイトルと、目印の一覧。行は同じ物を戻す (目印は、行そのものに結び付いている)
            var sheets = spreadsheet.Sheets.Select(e => (Sheet: e, Rows: e.Rows.ToList(), e.RowCount, e.Title)).ToList();
            var metadata = spreadsheet.DeveloperMetadata.ToList();
            try
            {
                return BatchUpdateInOrder(spreadsheet, body);
            }
            catch
            {
                foreach (var (sheet, rows, rowCount, title) in sheets)
                {
                    sheet.Rows.Clear();
                    sheet.Rows.AddRange(rows);
                    sheet.RowCount = rowCount;
                    sheet.Title = title;
                }
                spreadsheet.DeveloperMetadata.Clear();
                spreadsheet.DeveloperMetadata.AddRange(metadata);
                throw;
            }
        }

        MockResponse BatchUpdateInOrder(MockSpreadsheet spreadsheet, string body)
        {
            var request = JsonNode.Parse(body) as JsonObject ?? throw new MockError(400, "Invalid body.");
            var replies = new JsonArray();
            var requests = request["requests"] as JsonArray ?? new();
            for (var index = 0; index < requests.Count; index++)
            {
                var item = requests[index];
                if (item?["deleteDimension"]?["range"] is JsonObject range)
                {
                    var sheetId = range["sheetId"]?.GetValue<int>() ?? 0;
                    var sheet = spreadsheet.Sheets.FirstOrDefault(e => e.SheetId == sheetId) ?? throw new MockError(400, "No grid with id: " + sheetId.ToString(CultureInfo.InvariantCulture));
                    if (range["dimension"]?.GetValue<string>() != "ROWS") throw new MockError(400, "The mock supports only ROWS.");
                    var start = range["startIndex"]!.GetValue<int>();
                    var end = range["endIndex"]!.GetValue<int>();
                    if (start < 0 || end <= start || sheet.RowCount < end) throw new MockError(400, "Invalid range.");
                    //実測: 列を保護しているタブは、行を消せない
                    if (sheet.ProtectedColumns.Count != 0)
                        throw new MockError(400, "Invalid requests[" + index.ToString(CultureInfo.InvariantCulture) + "].deleteDimension: " + ProtectedMessage);
                    //実測: 固定していない行が 1 行も残らない削除は断られる
                    if (sheet.FrozenRowCount != 0 && start <= sheet.FrozenRowCount && end == sheet.RowCount)
                        throw new MockError(400, "Invalid requests[" + index.ToString(CultureInfo.InvariantCulture) + "].deleteDimension: Sorry, it is not possible to delete all non-frozen rows.");
                    for (var i = end - 1; start <= i; i--) if (i < sheet.Rows.Count) sheet.Rows.RemoveAt(i);
                    sheet.RowCount -= end - start;
                    replies.Add(new JsonObject());
                }
                else if (item?["createDeveloperMetadata"]?["developerMetadata"] is JsonObject create)
                {
                    var location = create["location"]?["dimensionRange"] as JsonObject ?? throw new MockError(400, "The mock supports only location.dimensionRange.");
                    var sheetId = location["sheetId"]?.GetValue<int>() ?? 0;
                    var sheet = spreadsheet.Sheets.FirstOrDefault(e => e.SheetId == sheetId) ?? throw new MockError(400, "No grid with id: " + sheetId.ToString(CultureInfo.InvariantCulture));
                    if (location["dimension"]?.GetValue<string>() != "ROWS") throw new MockError(400, "The mock supports only ROWS.");
                    var start = location["startIndex"]!.GetValue<int>();
                    var end = location["endIndex"]!.GetValue<int>();
                    //実測 (REQ-01 の 66): 2 行以上を指すと断られる
                    if (end != start + 1)
                        throw new MockError(400, "Invalid requests[" + index.ToString(CultureInfo.InvariantCulture) + "].createDeveloperMetadata: DimensionRange must represent a single row or column.");
                    if (start < 0 || sheet.RowCount <= start) throw new MockError(400, "Invalid range.");
                    while (sheet.Rows.Count <= start) sheet.Rows.Add(new());
                    var visibility = create["visibility"]?.GetValue<string>() ?? throw new MockError(400, "visibility is required.");
                    var metadata = new MockDeveloperMetadata
                    {
                        MetadataId = create["metadataId"]?.GetValue<long>() ?? ++_metadataNumber + 1000,
                        Key = create["metadataKey"]?.GetValue<string>() ?? string.Empty,
                        Value = create["metadataValue"]?.GetValue<string>() ?? string.Empty,
                        Visibility = visibility,
                        Sheet = sheet,
                        Row = sheet.Rows[start],
                    };
                    //実測 (2026-12-22): metadataId を書いて付けられる。同じ ID の目印が残っていれば断られる (行と一緒に消えた目印の ID は、また使える)
                    PruneMetadata(spreadsheet);
                    if (spreadsheet.DeveloperMetadata.Any(e => e.MetadataId == metadata.MetadataId))
                        throw new MockError(400, "Invalid requests[" + index.ToString(CultureInfo.InvariantCulture) + "].createDeveloperMetadata: Cannot add developer metadata with ID [" +
                            metadata.MetadataId.ToString(CultureInfo.InvariantCulture) + "] because developer metadata with that ID already exists.");
                    //実測 (REQ-01 の 33): タブの目印のキーと値が、合わせて 30,000 文字を超えると断られる (保護されたタブでも、目印は付く)
                    if (MetadataStorageLimit < spreadsheet.DeveloperMetadata.Where(e => e.Sheet == sheet).Sum(e => e.Key.Length + e.Value.Length) + metadata.Key.Length + metadata.Value.Length)
                        throw new MockError(400, "Invalid requests[" + index.ToString(CultureInfo.InvariantCulture) + "].createDeveloperMetadata: Adding the requested developer metadata would exceed the allowed storage limit.");
                    spreadsheet.DeveloperMetadata.Add(metadata);
                    replies.Add(new JsonObject { ["createDeveloperMetadata"] = new JsonObject { ["developerMetadata"] = MetadataJson(metadata) } });
                }
                else if (item?["deleteDeveloperMetadata"]?["dataFilter"] is JsonObject filter)
                {
                    PruneMetadata(spreadsheet);
                    var matched = MatchMetadata(spreadsheet, filter);
                    foreach (var m in matched) spreadsheet.DeveloperMetadata.Remove(m);
                    //実測 (REQ-01 の 67): 合う Metadata が無ければ、エラーにならず中身の無い応答
                    var deleted = new JsonObject();
                    if (matched.Count != 0) deleted["deletedDeveloperMetadata"] = new JsonArray(matched.Select(e => (JsonNode)MetadataJson(e)).ToArray());
                    replies.Add(new JsonObject { ["deleteDeveloperMetadata"] = deleted });
                }
                else if (item?["appendDimension"] is JsonObject append)
                {
                    var sheetId = append["sheetId"]?.GetValue<int>() ?? 0;
                    var sheet = spreadsheet.Sheets.FirstOrDefault(e => e.SheetId == sheetId) ?? throw new MockError(400, "No grid with id: " + sheetId.ToString(CultureInfo.InvariantCulture));
                    if (append["dimension"]?.GetValue<string>() != "ROWS") throw new MockError(400, "The mock supports only ROWS.");
                    sheet.RowCount += append["length"]!.GetValue<int>();
                    replies.Add(new JsonObject());
                }
                else if (item?["updateSheetProperties"]?["properties"] is JsonObject properties)
                {
                    var sheetId = properties["sheetId"]?.GetValue<int>() ?? 0;
                    var sheet = spreadsheet.Sheets.FirstOrDefault(e => e.SheetId == sheetId) ?? throw new MockError(400, "No grid with id.");
                    if (properties["title"]?.GetValue<string>() is { } title) sheet.Title = title;
                    replies.Add(new JsonObject());
                }
                else
                {
                    throw new MockError(400, "The mock does not support this request.");
                }
            }
            //実測: 応答の最上位に commentUpdateState が付く
            return new MockResponse(200, new JsonObject { ["spreadsheetId"] = spreadsheet.SpreadsheetId, ["replies"] = replies, ["commentUpdateState"] = "NO_UPDATES_REQUESTED" });
        }

        //実測 (REQ-01 の 2・66): 位置の sheetId は、タブの ID が 0 のとき無い (タブの一覧・グリッドの properties.sheetId と違う)。startIndex は 0 でも入る
        static JsonObject MetadataJson(MockDeveloperMetadata metadata)
        {
            var row = metadata.RowNumber ?? 0;
            var range = new JsonObject();
            if (metadata.Sheet.SheetId != 0) range["sheetId"] = metadata.Sheet.SheetId;
            range["dimension"] = "ROWS";
            range["startIndex"] = row - 1;
            range["endIndex"] = row;
            return new JsonObject
            {
                ["metadataId"] = metadata.MetadataId,
                ["metadataKey"] = metadata.Key,
                ["metadataValue"] = metadata.Value,
                ["location"] = new JsonObject { ["locationType"] = "ROW", ["dimensionRange"] = range },
                ["visibility"] = metadata.Visibility,
            };
        }

        //DataFilter の developerMetadataLookup (metadataId か metadataKey + metadataValue。metadataLocation の行を書けば、その行にあるものだけ) に合う Metadata
        static List<MockDeveloperMetadata> MatchMetadata(MockSpreadsheet spreadsheet, JsonObject filter)
        {
            var lookup = filter["developerMetadataLookup"] as JsonObject ?? throw new MockError(400, "The mock supports only developerMetadataLookup.");
            var id = lookup["metadataId"]?.GetValue<long>();
            var key = lookup["metadataKey"]?.GetValue<string>();
            var value = lookup["metadataValue"]?.GetValue<string>();
            if (id == null && key == null) throw new MockError(400, "metadataId or metadataKey is required.");
            //実測 (2026-12-22): metadataLocation (行) と EXACT_LOCATION を書くと、ID が合っても、その行に無い目印は合わない
            int? sheetId = null, row = null;
            if (lookup["metadataLocation"] is JsonObject place)
            {
                var range = place["dimensionRange"] as JsonObject ?? throw new MockError(400, "The mock supports only metadataLocation.dimensionRange.");
                if (lookup["locationMatchingStrategy"]?.GetValue<string>() != "EXACT_LOCATION") throw new MockError(400, "The mock supports only EXACT_LOCATION with metadataLocation.");
                if (range["dimension"]?.GetValue<string>() != "ROWS" || range["endIndex"]!.GetValue<int>() != range["startIndex"]!.GetValue<int>() + 1) throw new MockError(400, "The mock supports only a single row.");
                sheetId = range["sheetId"]?.GetValue<int>() ?? 0;
                row = range["startIndex"]!.GetValue<int>() + 1;
            }
            return spreadsheet.DeveloperMetadata
                .Where(e => (id == null || e.MetadataId == id) && (key == null || e.Key == key) && (value == null || e.Value == value) &&
                    (row == null || (e.Sheet.SheetId == sheetId && e.RowNumber == row))).ToList();
        }

        //行の A 列からのセルを、values API の形 (末尾の空のセルを省く) にする
        static JsonArray RowValues(List<MockCell?> cells, string render)
        {
            var values = new List<JsonNode?>();
            foreach (var cell in cells)
            {
                values.Add(cell == null || cell.IsEmpty ? JsonValue.Create(string.Empty)
                    : render == "FORMULA" && cell.Formula != null ? JsonValue.Create(cell.Formula)
                    : cell.Error != null ? JsonValue.Create(cell.Error)
                    : cell.Value switch
                    {
                        string s => JsonValue.Create(s),
                        bool b => JsonValue.Create(b),
                        decimal d => JsonValue.Create(d),
                        _ => JsonValue.Create(string.Empty),
                    });
            }
            while (values.Count != 0 && values[^1] is JsonValue v && v.TryGetValue<string>(out var s) && s.Length == 0) values.RemoveAt(values.Count - 1);
            return new JsonArray(values.ToArray());
        }

        //values:batchGetByDataFilter (Metadata の行だけ・ROWS)。合う Metadata ごとに valueRange を 1 つ返す。実測 (REQ-01 の 30・68) の形:
        //range は A 列からタブの幅の最後の列まで (タブの名前の引用符は、要る名前のときだけ)・values は行の末尾の空の列を省く。合う Metadata が無ければ spreadsheetId だけ
        MockResponse BatchGetByDataFilter(MockSpreadsheet spreadsheet, string body)
        {
            var request = JsonNode.Parse(body) as JsonObject ?? throw new MockError(400, "Invalid body.");
            var render = request["valueRenderOption"]?.GetValue<string>() ?? "FORMATTED_VALUE";
            if (render is not ("UNFORMATTED_VALUE" or "FORMULA")) throw new MockError(400, "The mock supports only UNFORMATTED_VALUE and FORMULA.");
            if ((request["majorDimension"]?.GetValue<string>() ?? "ROWS") != "ROWS") throw new MockError(400, "The mock supports only ROWS.");
            var ranges = new JsonArray();
            //範囲のフィルター (gridRange。モックは、1 行を丸ごと指す形だけ)。実測 (2026-12-23): 目印のフィルターと一緒に送れて、要素ごとに、合ったフィルターが dataFilters に写る。
            //要素の順は、要求の順と決まっていない (どちらの順も見た)。モックは、範囲の要素を先に返す (順に頼るコードがテストで落ちるように)
            foreach (var filter in request["dataFilters"] as JsonArray ?? new())
            {
                if ((filter as JsonObject)?["gridRange"] is not JsonObject grid) continue;
                var sheetId = grid["sheetId"]?.GetValue<int>() ?? 0;
                var sheet = spreadsheet.Sheets.FirstOrDefault(e => e.SheetId == sheetId) ?? throw new MockError(400, "No grid with id: " + sheetId.ToString(CultureInfo.InvariantCulture));
                var start = grid["startRowIndex"]?.GetValue<int>() ?? 0;
                if (grid["endRowIndex"]?.GetValue<int>() != start + 1 || grid["startColumnIndex"] != null || grid["endColumnIndex"] != null)
                    throw new MockError(400, "The mock supports only a gridRange of one whole row.");
                var valueRange = new JsonObject
                {
                    ["range"] = A1Range(sheet, 1, start + 1, Math.Max(26, LastColumn(sheet)), start + 1),
                    ["majorDimension"] = "ROWS",
                };
                var values = start < sheet.Rows.Count ? RowValues(sheet.Rows[start], render) : new JsonArray();
                if (values.Count != 0) valueRange["values"] = new JsonArray(values);
                ranges.Add(new JsonObject { ["valueRange"] = valueRange, ["dataFilters"] = new JsonArray(filter!.DeepClone()) });
            }
            foreach (var filter in request["dataFilters"] as JsonArray ?? new())
            {
                if ((filter as JsonObject)?["gridRange"] != null) continue;
                foreach (var metadata in MatchMetadata(spreadsheet, filter as JsonObject ?? new()))
                {
                    var row = metadata.RowNumber!.Value;
                    var valueRange = new JsonObject
                    {
                        ["range"] = A1Range(metadata.Sheet, 1, row, Math.Max(26, LastColumn(metadata.Sheet)), row),
                        ["majorDimension"] = "ROWS",
                    };
                    var values = RowValues(metadata.Row, render);
                    if (values.Count != 0) valueRange["values"] = new JsonArray(values);
                    ranges.Add(new JsonObject { ["valueRange"] = valueRange, ["dataFilters"] = new JsonArray(filter!.DeepClone()) });
                }
            }
            var result = new JsonObject { ["spreadsheetId"] = spreadsheet.SpreadsheetId };
            if (ranges.Count != 0) result["valueRanges"] = ranges;
            return new MockResponse(200, result);
        }

        //values:batchUpdateByDataFilter (RAW・ROWS・Metadata の行の A 列から)。実測 (REQ-01 の 29・30・71) の形:
        //null のセルは書かず、数えない。"" のセルは値と数式を消し、数える。セルの書式は残る。updatedRange は A 列から最後の null でない列まで。
        //合う Metadata が無ければ、何も書かず spreadsheetId だけを返す (totalUpdatedCells も responses も無い。エラーにならない)
        //includeValuesInResponse を付けると、応答の要素に updatedData が入る。実測 (2026-12-28) の形: 目印の行の全体 (range は A 列からタブの幅の最後の列まで) の、書いた後の値。
        //null を送って書かなかったセルの値も入る。行の末尾の空の列は省く。値の形は responseValueRenderOption (モックは UNFORMATTED_VALUE と FORMULA だけ)
        MockResponse BatchUpdateByDataFilter(MockSpreadsheet spreadsheet, string body)
        {
            var request = JsonNode.Parse(body) as JsonObject ?? throw new MockError(400, "Invalid body.");
            if (request["valueInputOption"]?.GetValue<string>() != "RAW") throw new MockError(400, "The mock supports only valueInputOption=RAW.");
            var includeValues = (request["includeValuesInResponse"]?.GetValue<bool>() ?? false) && !OmitUpdatedData;
            var render = request["responseValueRenderOption"]?.GetValue<string>() ?? "FORMATTED_VALUE";
            if (includeValues && render is not ("UNFORMATTED_VALUE" or "FORMULA")) throw new MockError(400, "The mock supports only UNFORMATTED_VALUE and FORMULA.");
            JsonObject UpdatedData(MockDeveloperMetadata metadata)
            {
                var row = metadata.RowNumber!.Value;
                var data = new JsonObject
                {
                    ["range"] = A1Range(metadata.Sheet, 1, row, Math.Max(26, LastColumn(metadata.Sheet)), row),
                    ["majorDimension"] = "ROWS",
                };
                var rowValues = RowValues(metadata.Row, render);
                if (rowValues.Count != 0) data["values"] = new JsonArray(rowValues);
                return data;
            }
            var responses = new JsonArray();
            var cellsUpdated = 0;
            var rowsUpdated = 0;
            var sheetsUpdated = new HashSet<MockSheet>();
            var columnsUpdated = new HashSet<(MockSheet, int)>();
            var dataIndex = -1;
            foreach (var data in request["data"] as JsonArray ?? new())
            {
                dataIndex++;
                if ((data?["majorDimension"]?.GetValue<string>() ?? "ROWS") != "ROWS") throw new MockError(400, "The mock supports only ROWS.");
                var filter = data!["dataFilter"] as JsonObject ?? throw new MockError(400, "dataFilter is required.");
                var matched = MatchMetadata(spreadsheet, filter);
                var values = data["values"] as JsonArray ?? new();
                if (1 < values.Count) throw new MockError(400, "The mock supports only one row.");
                var cells = values.Count == 0 ? new List<JsonNode?>() : (values[0] as JsonArray ?? new()).ToList();
                var written = Enumerable.Range(0, cells.Count).Where(c => cells[c] != null).ToList();
                //書くセルが 1 つも無い (全部 null) 要求。実測 (2026-12-28。includeValuesInResponse つき): 200 で、要素は updatedRange (目印の行の A 列のセル 1 つ)・dataFilter・updatedData だけ。
                //数 (updatedRows・updatedCells) は無く、外側は totalUpdatedSheets だけ (totalUpdatedCells は無い)。includeValuesInResponse を付けない形は見ていない (モックは、updatedData を外すだけ)
                if (written.Count == 0)
                {
                    foreach (var metadata in matched)
                    {
                        var row = metadata.RowNumber!.Value;
                        var response = new JsonObject { ["updatedRange"] = RangeTitle(metadata.Sheet.Title) + "!A" + row.ToString(CultureInfo.InvariantCulture), ["dataFilter"] = filter.DeepClone() };
                        if (includeValues) response["updatedData"] = UpdatedData(metadata);
                        responses.Add(response);
                        sheetsUpdated.Add(metadata.Sheet);
                    }
                    continue;
                }
                //実測: 保護した列のセルに書く要求は断られる (保護していない列だけなら通る)
                if (matched.Any(m => written.Any(m.Sheet.ProtectedColumns.Contains)))
                    throw new MockError(400, "Invalid dataFilterValueRange[" + dataIndex.ToString(CultureInfo.InvariantCulture) + "]: " + ProtectedMessage);
                foreach (var metadata in matched)
                {
                    var row = metadata.RowNumber!.Value;
                    foreach (var c in written)
                    {
                        var cell = RawCell(cells[c]);
                        if (metadata.Sheet.Cell(row, c)?.Format is { } format) (cell ??= new MockCell()).Format = format;
                        metadata.Sheet.SetCell(row, c, cell);
                        metadata.Sheet.BlockArrays(row, c);
                        columnsUpdated.Add((metadata.Sheet, c));
                    }
                    cellsUpdated += written.Count;
                    sheetsUpdated.Add(metadata.Sheet);
                    var response = new JsonObject
                    {
                        ["updatedRange"] = A1Range(metadata.Sheet, 1, row, written[^1] + 1, row),
                        ["updatedRows"] = 1,
                        ["updatedColumns"] = written.Count,
                        ["updatedCells"] = written.Count,
                        ["dataFilter"] = filter.DeepClone(),
                    };
                    if (includeValues) response["updatedData"] = UpdatedData(metadata);
                    responses.Add(response);
                    rowsUpdated++;
                }
            }
            var result = new JsonObject { ["spreadsheetId"] = spreadsheet.SpreadsheetId };
            if (responses.Count != 0)
            {
                if (0 < cellsUpdated)
                {
                    result["totalUpdatedRows"] = rowsUpdated;
                    result["totalUpdatedColumns"] = columnsUpdated.Count;
                    result["totalUpdatedCells"] = cellsUpdated;
                }
                result["totalUpdatedSheets"] = sheetsUpdated.Count;
                result["responses"] = responses;
            }
            return new MockResponse(200, result);
        }

        // ---------------------------------------------------------------- Chat

        static readonly Regex ClientIdPattern = new("^client-[a-z0-9-]{1,56}$", RegexOptions.CultureInvariant);
        //実物のスペースの ID の形 (見た ID は 11 文字の英数字・_・-)。実物の決まりは分からないので、無いスペースの応答を分けるためだけに使う
        static readonly Regex RealSpaceIdPattern = new("^[A-Za-z0-9_-]{11}$", RegexOptions.CultureInvariant);

        MockResponse Chat(string method, string path, Dictionary<string, string> query, string body)
        {
            if (path == "/v1/spaces:findDirectMessage" && method == "GET")
            {
                var user = query.GetValueOrDefault("name") ?? string.Empty;
                if (!_directMessages.TryGetValue(user, out var space)) throw new MockError(404, "The specified direct message doesn't exist.");
                return new MockResponse(200, new JsonObject { ["name"] = space, ["type"] = "DM", ["singleUserBotDm"] = true, ["spaceType"] = "DIRECT_MESSAGE" });
            }
            //Chat アプリの入っている DM とスペースの一覧
            if (path == "/v1/spaces" && method == "GET") return ChatPage("spaces", ChatSpaceSlots(), query);
            //spaces/{space}/messages[/{message}]・spaces/{space}/members
            var parts = path["/v1/".Length..].Split('/');
            if (parts.Length < 3 || parts[0] != "spaces" || (parts[2] != "messages" && parts[2] != "members")) throw new MockError(404, "Not found.");
            var spaceName = "spaces/" + parts[1];
            if (!_spaces.Contains(spaceName))
            {
                //実物は、無いスペースに 404 を返さない (実測): 形の合う ID は 403 (権限が無いときと同じ)、形の合わない ID は 400。投稿でも読み出しでも同じ
                if (RealSpaceIdPattern.IsMatch(parts[1])) throw new MockError(403, "Permission denied to perform the requested action on the specified resource, or the resource doesn't exist.");
                throw new MockError(400, "Missing or malformed space resource name in the request. Make sure the space resource name follows this format: spaces/{space}");
            }
            if (parts[2] == "members")
            {
                if (parts.Length != 3 || method != "GET") throw new MockError(404, "Not found.");
                return ChatPage("memberships", ChatMemberSlots(spaceName), query);
            }
            if (parts.Length == 3 && method == "POST")
            {
                var requestId = query.GetValueOrDefault("requestId");
                var clientId = query.GetValueOrDefault("messageId");
                var existing = requestId == null ? null : _messages.FirstOrDefault(e => e.Space == spaceName && e.RequestId == requestId);
                if (existing != null) return new MockResponse(200, existing.ToJson());
                if (clientId != null)
                {
                    if (!ClientIdPattern.IsMatch(clientId))
                        throw new MockError(400, "Client assigned message IDs must be less than 64 characters and start with \"client-\", containing only lower-case letters, numbers, and hyphens.");
                    //実物は、同じ messageId の投稿が既にあると (requestId が別)、409 でなく 400 を返す (実測。文言も実物のもの)
                    if (_messages.Any(e => e.Space == spaceName && e.ClientId == clientId))
                        throw new MockError(400, "Failed to create a message with the specified request id " + requestId + " and thread key . A message may have already been created with the same request id, but a different thread key.");
                }
                var json = JsonNode.Parse(body) as JsonObject;
                var text = json?["text"]?.GetValue<string>() ?? string.Empty;
                if (text.Length == 0) throw new MockError(400, "Message is empty.");
                if (32000 < Encoding.UTF8.GetByteCount(text)) throw new MockError(400, "After markup processing, the total message size (text and cards) is too large.");   //文言は実物のもの (実測。32,000 バイトまで通る)
                //書式の種類。指定が無ければ Chat アプリの構成の既定 (新しく作ったアプリは Markdown。実測)
                var markup = json?["markupSyntax"]?.GetValue<string>() ?? "MARKUP_SYNTAX_MARKDOWN";
                if (markup != "MARKUP_SYNTAX_MARKDOWN" && markup != "MARKUP_SYNTAX_CHAT") throw new MockError(400, "Invalid value at 'message.markup_syntax'.");
                var message = new MockChatMessage
                {
                    Name = spaceName + "/messages/mock-message-" + (++_messageNumber).ToString(CultureInfo.InvariantCulture),
                    Space = spaceName,
                    ClientId = clientId,
                    RequestId = requestId,
                    MarkupSyntax = markup,
                    //Markdown では、1 つだけの改行は空白になる (行末の空白 2 つ + 改行と、続けた 2 つの改行は残る。実測)。Markdown のほかの解釈は再現しない
                    Text = markup == "MARKUP_SYNTAX_MARKDOWN" ? MarkdownText(text) : text,
                };
                _messages.Add(message);
                return new MockResponse(200, message.ToJson());
            }
            if (parts.Length == 4 && method == "GET")
            {
                var id = parts[3];
                //実物は、無い投稿を読むと 404 でなく 403 を返す (実測)
                var message = _messages.FirstOrDefault(e => e.Space == spaceName && (e.Name == spaceName + "/messages/" + id || e.ClientId == id))
                    ?? throw new MockError(403, "Permission denied to perform the requested action on the specified resource, or the resource doesn't exist.");
                return new MockResponse(200, message.ToJson());
            }
            throw new MockError(404, "Not found.");
        }

        //spaces.list の枠 (DM が先、次にスペース)。null は「返さない枠」
        //応答の項目は、2026-12-22 に実物で見たもののうち、時刻・spaceUri・customer を除いたもの
        List<JsonObject?> ChatSpaceSlots()
        {
            var slots = new List<JsonObject?>();
            void Add(JsonObject space)
            {
                slots.Add(space);
                for (var i = 0; i < ChatHiddenSlotsAfterEachSpace; i++) slots.Add(null);
            }
            foreach (var dm in _directMessages.Values)
            {
                Add(new JsonObject
                {
                    ["name"] = dm, ["type"] = "DM", ["singleUserBotDm"] = true, ["spaceThreadingState"] = "THREADED_MESSAGES", ["spaceType"] = "DIRECT_MESSAGE", ["spaceHistoryState"] = "HISTORY_ON",
                    ["membershipCount"] = new JsonObject { ["joinedDirectHumanUserCount"] = 1 },
                });
            }
            foreach (var name in _spaces.Where(e => !_directMessages.ContainsValue(e)).OrderBy(e => e, StringComparer.Ordinal))
            {
                var space = new JsonObject { ["name"] = name, ["type"] = "ROOM" };
                if (_spaceDisplayNames.TryGetValue(name, out var displayName)) space["displayName"] = displayName;
                space["spaceThreadingState"] = "THREADED_MESSAGES";
                space["spaceType"] = "SPACE";
                space["spaceHistoryState"] = "HISTORY_ON";
                space["membershipCount"] = new JsonObject { ["joinedDirectHumanUserCount"] = _spaceMembers.GetValueOrDefault(name)?.Count ?? 0 };
                Add(space);
            }
            return slots;
        }

        //spaces.members.list の枠: 人のメンバーと、最後に Chat アプリ自身 (返さない枠。実物でも、アプリ自身は一覧に出ない)
        //応答の項目は、2026-12-22 に実物で見たもののうち、createTime・domainId・affiliation を除いたもの
        List<JsonObject?> ChatMemberSlots(string spaceName)
        {
            var users = _directMessages.Where(e => e.Value == spaceName).Select(e => e.Key).ToList();
            if (users.Count == 0) users = _spaceMembers.GetValueOrDefault(spaceName) ?? new();
            var slots = new List<JsonObject?>();
            foreach (var user in users)
            {
                var member = new JsonObject { ["name"] = user };
                if (_userNames.TryGetValue(user, out var displayName)) member["displayName"] = displayName;
                member["type"] = "HUMAN";
                slots.Add(new JsonObject { ["name"] = spaceName + "/members/" + user["users/".Length..], ["state"] = "JOINED", ["member"] = member, ["role"] = "ROLE_MEMBER" });
            }
            slots.Add(null);
            return slots;
        }

        //一覧の 1 ページ。返さない枠もページの枠を使うので、中身が少ない・空のページに nextPageToken が付くことがある (実測)。空のときは、配列の項目ごと無い
        MockResponse ChatPage(string property, List<JsonObject?> slots, Dictionary<string, string> query)
        {
            var size = Math.Min(100, Math.Max(1, ChatMaxPageSize));
            if (query.TryGetValue("pageSize", out var sizeText))
            {
                if (!int.TryParse(sizeText, NumberStyles.None, CultureInfo.InvariantCulture, out var requested)) throw new MockError(400, "Invalid value at 'page_size'.");
                if (0 < requested) size = Math.Min(requested, Math.Max(1, ChatMaxPageSize));
            }
            var offset = 0;
            if (query.TryGetValue("pageToken", out var token) && 0 < token.Length)
            {
                const string prefix = "mock-page-";
                if (!token.StartsWith(prefix, StringComparison.Ordinal) || !int.TryParse(token[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out offset) || slots.Count < offset)
                    throw new MockError(400, "Invalid page token.");
            }
            var items = new JsonArray();
            foreach (var slot in slots.Skip(offset).Take(size)) if (slot != null) items.Add(slot);
            var json = new JsonObject();
            if (0 < items.Count) json[property] = items;
            if (offset + size < slots.Count) json["nextPageToken"] = "mock-page-" + (offset + size).ToString(CultureInfo.InvariantCulture);
            return new MockResponse(200, json);
        }

        //Markdown として読んだ本文 (実測した改行の扱いだけ): 1 つだけの改行は空白、行末の空白 2 つ + 改行は改行、続けた改行はそのまま
        static string MarkdownText(string text)
        {
            var result = new StringBuilder();
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c != '\n') { result.Append(c); continue; }
                var doubled = (0 < i && text[i - 1] == '\n') || (i + 1 < text.Length && text[i + 1] == '\n');
                var hardBreak = 2 <= i && text[i - 1] == ' ' && text[i - 2] == ' ';
                if (hardBreak) result.Length -= 2;
                result.Append(doubled || hardBreak ? '\n' : ' ');
            }
            return result.ToString();
        }
    }
}
