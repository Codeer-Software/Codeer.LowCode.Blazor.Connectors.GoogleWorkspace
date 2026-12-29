using Codeer.LowCode.Blazor.SystemSettings;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>タブの性質 (spreadsheets.get の sheets.properties)。</summary>
    sealed record SheetProperties(int SheetId, string Title, int RowCount, int FrozenRowCount);

    /// <summary>タブ 1 つを読んだ結果。行はシートの順 (空の行を除く)。</summary>
    sealed class SheetData
    {
        public string Title { get; init; } = string.Empty;
        /// <summary>タブの行数 (値の無い行も数える) と、そのうち固定した行の数。</summary>
        public int RowCount { get; init; }
        public int FrozenRowCount { get; init; }
        /// <summary>行 (列名 → .NET の値)。行番号の列のある表は、その値 (decimal) も入る。</summary>
        public List<Dictionary<string, object?>> Rows { get; } = new();
        /// <summary>行ごとのシートの行番号 (1 始まり。<see cref="Rows"/> と同じ順)。</summary>
        public List<int> RowNumbers { get; } = new();
    }

    /// <summary>
    /// Google スプレッドシート 1 つへの接続 (サービス アカウント 1 つ)。トークンを持つので、アプリの中で使い回す
    /// (<see cref="FromDataSources"/> は同じ設定に同じ接続を返す)。
    /// </summary>
    public sealed class GoogleSheetsConnection
    {
        //同じ設定 → 同じ接続。減らさない: 鍵のファイルの差し替え・接続文字列の書き直しのたびに 1 つ増える (人が設定を変えた回数まで。古い接続は、途中の要求が使っていることがある)
        static readonly ConcurrentDictionary<string, Lazy<GoogleSheetsConnection>> _shared = new();
        //データソースの名前と接続文字列 → 前に検証して返した接続と、そのときの鍵のファイルの日時と大きさ (FromDataSources)
        static readonly ConcurrentDictionary<(string Name, string ConnectionString), SeenDataSource> _seen = new();
        //_seen の上限。デザイナで接続文字列を何度も書き直すと、書き直すたびに増えるので、超えたら全部捨てる (捨てても、次に検証からやり直すだけ)
        const int MaxSeen = 256;
        //API の URL とスプレッドシートの ID → 書き込みの錠 (WriteLock)
        static readonly ConcurrentDictionary<string, SemaphoreSlim> _writeLocks = new(StringComparer.Ordinal);

        readonly GoogleClient _client;
        readonly SemaphoreSlim _definitionLock = new(1, 1);
        readonly Dictionary<string, SheetsTableDefinition> _definitions = new(StringComparer.Ordinal);
        //この接続がスプレッドシートから作った定義 (_definitions から捨てた後も、呼ぶ側が持っている間は覚えている)
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<SheetsTableDefinition, object> _inferred = new();

        public GoogleSheetsConnectionSettings Settings { get; }

        /// <summary>
        /// このプロセスの中の、同じスプレッドシートへの書き込みを 1 つずつにする (同じスプレッドシートを 2 つのデータソースにしていても、同じ錠を使う)。
        /// 追加の前のキーの重複の確認から書くまでの間と、削除で行番号を引いてから消すまでの間を、別の書き込みから守る。
        /// ほかのプロセス・スプレッドシートの画面からの変更は防げない (更新・削除は行の目印で行を指すので別の行には書かない。残る隙間は GoogleSheetsConnector.DeleteAsync)。
        /// </summary>
        internal SemaphoreSlim WriteLock { get; }

        //テストで待ち時間・時刻を差し替える口
        internal Func<TimeSpan, CancellationToken, Task> Delay
        {
            get => _client.Delay;
            set => _client.Delay = value;
        }

        internal Func<DateTimeOffset> Now
        {
            get => _client.Now;
            set => _client.Now = value;
        }

        /// <summary>取ったトークンの数 (テスト用)。</summary>
        internal int TokenRequestCount => _client.TokenRequestCount;

        public GoogleSheetsConnection(GoogleSheetsConnectionSettings settings)
            : this(settings, null)
        {
        }

        /// <param name="handler">HTTP の送信を差し替えるとき (テスト)。null なら既定。</param>
        internal GoogleSheetsConnection(GoogleSheetsConnectionSettings settings, HttpMessageHandler? handler)
            : this(settings, handler, null)
        {
        }

        /// <param name="account">検証を済ませた設定から作ったサービス アカウント (<see cref="FromDataSources"/>。鍵を読み直さない)。null なら、ここで検証して作る。接続が持ち続ける。</param>
        GoogleSheetsConnection(GoogleSheetsConnectionSettings settings, HttpMessageHandler? handler, GoogleServiceAccount? account)
        {
            if (account == null)
            {
                settings.ValidateWithoutKey();
                account = settings.CreateServiceAccount();
            }
            Settings = settings;
            var apiUrl = GoogleEndpoints.Validate(settings.Name, nameof(settings.ApiUrl), settings.ApiUrl, true);
            WriteLock = _writeLocks.GetOrAdd(apiUrl + "\n" + settings.SpreadsheetId, _ => new SemaphoreSlim(1, 1));
            _client = new GoogleClient(account, settings.Scope,
                apiUrl,
                GoogleEndpoints.Validate(settings.Name, nameof(settings.TokenUrl), settings.TokenUrl, false),
                settings.TimeoutSeconds, "Google Sheets", handler);
        }

        /// <summary>
        /// データソースの中から Google スプレッドシート用 (ConnectionString が Provider=GoogleSheets) のものを接続にする。同じ設定には同じ接続を返す。
        /// 書き方の誤りは GoogleWorkspaceException。
        /// リクエストごとに呼んでよい: 名前と接続文字列が前に呼ばれたときと同じで、鍵のファイル (ServiceAccountKeyFile) の更新日時と大きさも同じなら、
        /// 検証も鍵の読み込みもせずに、前の接続を返す。鍵のファイルを差し替えると、読み直して、鍵が違えば別の接続を返す。
        /// </summary>
        public static List<GoogleSheetsConnection> FromDataSources(IEnumerable<DataSource> dataSources)
        {
            var list = new List<GoogleSheetsConnection>();
            foreach (var dataSource in dataSources)
            {
                //前に検証して通った、同じ名前・同じ接続文字列のデータソース (誤った設定は入らないので、正しい設定で作った接続に相乗りしない)
                var seenKey = (dataSource.Name ?? string.Empty, dataSource.ConnectionString ?? string.Empty);
                if (_seen.TryGetValue(seenKey, out var seen) && seen.KeyFile == KeyFileStamp.Of(seen.KeyFile.Path))
                {
                    list.Add(seen.Connection);
                    continue;
                }

                var settings = GoogleSheetsConnectionSettings.FromDataSource(dataSource);
                if (settings == null) continue;
                settings.ValidateWithoutKey();
                //鍵を読む前の日時と大きさを覚える (読んだ後に差し替えられたら、次に呼ばれたときに違いに気づく)
                var keyFile = KeyFileStamp.Of(settings.ServiceAccountKeyFile);
                var account = settings.CreateServiceAccount();
                var isAccountUsed = false;
                GoogleSheetsConnection connection;
                try
                {
                    connection = _shared.GetOrAdd(settings.GetIdentityKey(account), _ => new Lazy<GoogleSheetsConnection>(() =>
                    {
                        isAccountUsed = true;
                        return new GoogleSheetsConnection(settings, null, account);
                    })).Value;
                }
                finally
                {
                    //同じ設定の接続が前からあれば、見分けるために読んだ鍵は使わない
                    if (!isAccountUsed) account.Dispose();
                }
                if (MaxSeen <= _seen.Count) _seen.Clear();
                _seen[seenKey] = new SeenDataSource(keyFile, connection);
                list.Add(connection);
            }
            return list;
        }

        sealed record SeenDataSource(KeyFileStamp KeyFile, GoogleSheetsConnection Connection);

        /// <summary>
        /// 鍵のファイルの更新日時と大きさ (中身を読まずに、差し替えを知る。メタ情報のファイルが App.zip の差し替えを知るのと同じ考え方)。ファイルを使わない設定では Path が空。
        /// シンボリック リンクなら、Target がリンクの先のパス (リンクを、日時と大きさの同じ別のファイルへ付け替えたことを知る)。
        /// </summary>
        readonly record struct KeyFileStamp(string Path, bool Exists, DateTime LastWriteTimeUtc, long Length, string Target = "")
        {
            internal static KeyFileStamp Of(string? path)
            {
                path = path?.Trim() ?? string.Empty;
                if (path.Length == 0) return new(string.Empty, false, default, 0);
                try
                {
                    var file = new FileInfo(path);
                    var targetPath = string.Empty;
                    //シンボリック リンク (Kubernetes の Secret のボリュームなど) は、リンクの先の日時と大きさで見る (リンク自身のものは、先を差し替えても変わらない)
                    if (file.Exists && file.LinkTarget != null && file.ResolveLinkTarget(true) is FileInfo target)
                    {
                        file = target;
                        targetPath = target.FullName;
                    }
                    return file.Exists ? new(path, true, file.LastWriteTimeUtc, file.Length, targetPath) : new(path, false, default, 0);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
                {
                    //見られないファイルは、無いものとして扱う (読むときに、読めないという文言の例外になる)
                    return new(path, false, default, 0);
                }
            }
        }

        string SpreadsheetUrl => "v4/spreadsheets/" + Settings.SpreadsheetId;

        string Owner => $"Google Sheets data source '{Settings.Name}'";

        internal GoogleWorkspaceException TableNotInSheets(string table)
            => new($"{Owner}: table '{table}' is not in Sheets of the connection string.", GoogleWorkspaceErrorKind.NotFound);

        // ---------------------------------------------------------------- タブ

        /// <summary>スプレッドシートの全部のタブの ID・タイトル・行数・固定した行の数。</summary>
        internal async Task<List<SheetProperties>> GetSheetsAsync()
        {
            using var json = await _client.SendAsync(HttpMethod.Get, SpreadsheetUrl + "?fields=" + Uri.EscapeDataString("sheets.properties(sheetId,title,sheetType,gridProperties(rowCount,frozenRowCount))"), null, true)
                ?? throw Unexpected("the properties of the spreadsheet");
            var list = new List<SheetProperties>();
            if (!json.RootElement.TryGetProperty("sheets", out var sheets) || sheets.ValueKind != JsonValueKind.Array) return list;
            foreach (var sheet in sheets.EnumerateArray())
            {
                if (sheet.ValueKind != JsonValueKind.Object || !sheet.TryGetProperty("properties", out var p) || p.ValueKind != JsonValueKind.Object) continue;
                //既定値 (0) の項目は応答の JSON に入らないことがある (タブの ID 0)
                var sheetId = p.TryGetProperty("sheetId", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out var i) ? i : 0;
                var title = p.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? string.Empty : string.Empty;
                var isGrid = !p.TryGetProperty("sheetType", out var type) || type.ValueKind != JsonValueKind.String || type.GetString() == "GRID";
                var rowCount = isGrid && p.TryGetProperty("gridProperties", out var grid) && grid.ValueKind == JsonValueKind.Object &&
                    grid.TryGetProperty("rowCount", out var r) && r.ValueKind == JsonValueKind.Number && r.TryGetInt32(out var rows) ? rows : isGrid ? 0 : -1;
                //固定した行が無ければ、項目ごと無い (実測)
                var frozenRowCount = isGrid && p.TryGetProperty("gridProperties", out var g) && g.ValueKind == JsonValueKind.Object &&
                    g.TryGetProperty("frozenRowCount", out var f) && f.ValueKind == JsonValueKind.Number && f.TryGetInt32(out var frozen) ? frozen : 0;
                list.Add(new SheetProperties(sheetId, title, rowCount, frozenRowCount));
            }
            return list;
        }

        /// <summary>表のタブ (今のタイトルと行数)。タイトルは持ち回らない (変えられた後に別のタブが同じ名前になっても、ID の違うタブを読まないように毎回引く)。</summary>
        internal async Task<SheetProperties> GetSheetAsync(string table, int sheetId)
            => FindSheet(await GetSheetsAsync(), table, sheetId);

        SheetProperties FindSheet(List<SheetProperties> sheets, string table, int sheetId)
        {
            var sheet = sheets.FirstOrDefault(e => e.SheetId == sheetId)
                ?? throw new GoogleWorkspaceException($"{Owner}: the spreadsheet has no tab with the sheet id {sheetId.ToString(CultureInfo.InvariantCulture)} (table '{table}'). " +
                    "Check Sheets of the connection string (the gid in the URL of the tab).", GoogleWorkspaceErrorKind.NotFound);
            if (sheet.RowCount < 0)
                throw new GoogleWorkspaceException($"{Owner}: the tab of table '{table}' is not a sheet of cells (it is a chart or a data source sheet).", GoogleWorkspaceErrorKind.NotSupported);
            return sheet;
        }

        static string RowsRange(string title, int firstRow, int lastRow)
            => SheetsTableDefinition.QuoteTitle(title) + "!" + firstRow.ToString(CultureInfo.InvariantCulture) + ":" + lastRow.ToString(CultureInfo.InvariantCulture);

        static string CellsRange(string title, int row, int firstColumn, int lastColumn)
        {
            var r = row.ToString(CultureInfo.InvariantCulture);
            return SheetsTableDefinition.QuoteTitle(title) + "!" + SheetsTableDefinition.ColumnLetter(firstColumn) + r + ":" + SheetsTableDefinition.ColumnLetter(lastColumn) + r;
        }

        GoogleWorkspaceException Unexpected(string what)
            => new($"{Owner}: the response of Google for {what} is not in the expected form.", GoogleWorkspaceErrorKind.Unknown);

        GoogleWorkspaceException TooManyRows(string table)
            => new($"{Owner}: table '{table}' has more than {Settings.MaxRows.ToString(CultureInfo.InvariantCulture)} rows (MaxRows of the connection string). " +
                "The rows are not cut off. Raise MaxRows, or move old rows to another tab.", GoogleWorkspaceErrorKind.InvalidRequest);

        // ---------------------------------------------------------------- 表の定義

        /// <summary>
        /// 表の定義をスプレッドシートから作る (メタ情報のファイルを使わないとき)。表ごとに最初の 1 回だけ作って、接続が生きている間持つ。
        /// 読み出しで、見出しの行がこの定義と違うと分かったら捨てて、次に呼ばれたときに作り直す (<see cref="HeaderChanged"/>)。
        /// 更新の前の確かめで、書ける列の見出しか、書くセルが数式だと分かったときも、捨てる (<see cref="HeaderFormulaInWritableColumn"/>・<see cref="FormulaInWritableCell"/>。作り直すと、その列は列ごと読み取り専用になる)。
        /// </summary>
        internal async Task<SheetsTableDefinition> GetTableDefinitionAsync(string table)
        {
            if (!Settings.Sheets.ContainsKey(table)) throw TableNotInSheets(table);
            lock (_definitions)
            {
                if (_definitions.TryGetValue(table, out var cached)) return cached;
            }
            await _definitionLock.WaitAsync();
            try
            {
                lock (_definitions)
                {
                    if (_definitions.TryGetValue(table, out var cached)) return cached;
                }
                var definition = (await InferTableDefinitionsAsync(new[] { table }, null))[0];
                lock (_definitions)
                {
                    _inferred.Add(definition, definition);
                    _definitions[table] = definition;
                }
                return definition;
            }
            finally
            {
                _definitionLock.Release();
            }
        }

        /// <summary>
        /// 表の列の定義を、見出しの行とデータの行のセルの値・書式から作る (メタ情報の更新)。
        /// 見出し = 見出しの行の A 列から最後の空でないセルまで (空・重複・列名に使えない見出しはエラー)。
        /// 型 = データの行のセル: 数値 (日付の書式 → Date・日時の書式 → DateTime・ほか → Number)・文字 → String・真偽 → Bool。型が混ざる・値が 1 つも無い列は String。
        /// 数式のある列と、配列数式が値を流し込んでいる列は読み取り専用。セルのエラーはエラー。
        /// キーの列のある表の、まだ使っていない行 (<see cref="IsUnusedRow"/>) は、数式の有無と、データの行に値の無い列の型だけに使う (エラーのセルも見ない)。previous (表名 → 前の列) の KeepType の列は、前の型をそのまま使う。
        /// notes を渡すと、型を決められずに String にした列 (型の混ざった列・値の無い列。KeepType の列は除く) を足す (型の決め方は変わらない。メタ情報の更新が、利用者に見せる)。
        /// </summary>
        internal async Task<List<SheetsTableDefinition>> InferTableDefinitionsAsync(IEnumerable<string>? tables, Func<string, IReadOnlyList<SheetsColumnDefinition>?>? previous, List<GoogleSheetsTypeNote>? notes = null)
        {
            var sheets = await GetSheetsAsync();
            var list = new List<SheetsTableDefinition>();
            foreach (var table in tables ?? Settings.Sheets.Keys)
            {
                if (!Settings.Sheets.TryGetValue(table, out var binding)) throw TableNotInSheets(table);
                var sheet = FindSheet(sheets, table, binding.SheetId);
                var columns = await InferColumnsAsync(table, sheet, binding.KeyColumn, previous?.Invoke(table), notes);
                list.Add(SheetsTableDefinition.Create(Settings.Name, table, binding, columns));
            }
            return list;
        }

        //Sheets API の書式の種類 → 列の型 (数値のセルだけ)
        static SheetsColumnType NumberType(string? format) => format switch
        {
            "DATE" => SheetsColumnType.Date,
            "DATE_TIME" => SheetsColumnType.DateTime,
            _ => SheetsColumnType.Number,
        };

        static bool IsDateLike(SheetsColumnType type) => type is SheetsColumnType.Date or SheetsColumnType.DateTime;

        async Task<List<SheetsColumnDefinition>> InferColumnsAsync(string table, SheetProperties sheet, string? keyColumn, IReadOnlyList<SheetsColumnDefinition>? previous, List<GoogleSheetsTypeNote>? notes)
        {
            using var grid = await ReadGridAsync(table, sheet, "values(effectiveValue,effectiveFormat/numberFormat/type,userEnteredValue)");
            var rows = grid.Rows;

            static JsonElement? Effective(JsonElement cell)
                => cell.ValueKind == JsonValueKind.Object && cell.TryGetProperty("effectiveValue", out var e) && e.ValueKind == JsonValueKind.Object ? e : null;
            static bool HasFormula(JsonElement cell)
                => cell.ValueKind == JsonValueKind.Object && cell.TryGetProperty("userEnteredValue", out var entered) && entered.ValueKind == JsonValueKind.Object && entered.TryGetProperty("formulaValue", out _);

            //見出し
            var headerCells = rows.Count == 0 ? new List<JsonElement>() : Cells(rows[0]);
            var headers = headerCells.Select(cell => Effective(cell) is { } e ? HeaderText(e) : string.Empty).ToList();
            while (headers.Count != 0 && headers[^1].Length == 0) headers.RemoveAt(headers.Count - 1);
            ThrowIfHeaderError(table, headerCells, headers.Count == 0 ? headerCells.Count : headers.Count, true);
            if (headers.Count == 0) throw HeaderMissing(table);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var c = 0; c < headers.Count; c++)
            {
                var problem = SheetsTableDefinition.GetHeaderProblem(headers[c]);
                if (problem != null)
                    throw new GoogleWorkspaceException($"{Owner}: the header of column {SheetsTableDefinition.ColumnLetter(c)} of table '{table}' {(problem == "empty" ? "is empty" : problem)}. " +
                        "Every column up to the last header must have a unique header that can be used as a column name.", GoogleWorkspaceErrorKind.InvalidRequest);
                if (!seen.Add(headers[c]))
                    throw new GoogleWorkspaceException($"{Owner}: the header '{headers[c]}' appears more than once in table '{table}'.", GoogleWorkspaceErrorKind.InvalidRequest);
            }

            //データの行
            var types = new ColumnTypes(headers.Count);
            var unusedTypes = new ColumnTypes(headers.Count);
            var readOnly = new bool[headers.Count];
            //見出しが数式の列 (見出しの行に起点を置いた配列数式 ={"見出し";ARRAYFORMULA(...)} など) は、データの行が無くても読み取り専用。
            //見出しだけが数式 (="名前") で下の行は手入力、という列も読み取り専用になる。わざと緩めていない: データの行で見分けて書けるようにすると、
            //見ていない形の配列数式を壊すおそれがある (流し込み先に入力が無いことを実物で見たのは、ARRAYFORMULA・QUERY・FILTER・SORT・UNIQUE・SEQUENCE・MAP・IMPORTRANGE・配列リテラル)
            for (var c = 0; c < headers.Count; c++) readOnly[c] = HasFormula(headerCells[c]);
            //読み取り専用の列を先に決める (まだ使っていない行を見分けるのに使う)
            var dataRows = rows.Skip(1).Select(Cells).ToList();
            foreach (var cells in dataRows)
            {
                for (var c = 0; c < headers.Count && c < cells.Count; c++)
                {
                    if (HasFormula(cells[c])) readOnly[c] = true;
                    //値があるのに入力が無いセルは、配列数式が流し込んだ値 (実測: 起点のセルだけに formulaValue があり、流し込み先には userEnteredValue が無い)。
                    //ここに書くと配列数式が #REF! になるので、読み取り専用
                    else if (Effective(cells[c]) != null && !cells[c].TryGetProperty("userEnteredValue", out _)) readOnly[c] = true;
                }
            }
            var keyIndex = keyColumn == null ? -1 : headers.IndexOf(keyColumn);
            var count = 0;
            for (var r = 1; r < rows.Count; r++)
            {
                var cells = dataRows[r - 1];
                var isUnused = 0 <= keyIndex && IsUnusedRow(cells, headers.Count, keyIndex, c => readOnly[c]);
                var hasValue = false;
                for (var c = 0; c < headers.Count && c < cells.Count; c++)
                {
                    var cell = cells[c];
                    if (Effective(cell) is not { } value) continue;
                    SheetsColumnType? type = null;
                    if (value.TryGetProperty("errorValue", out _))
                    {
                        //まだ使っていない行の数式のエラー (=B5/C5 の #DIV/0! など)
                        if (isUnused) continue;
                        throw new GoogleWorkspaceException($"{Owner}: the cell of row {(Settings.HeaderRow + r).ToString(CultureInfo.InvariantCulture)}, column '{headers[c]}' of table '{table}' is an error. Fix the cell in the spreadsheet.",
                            GoogleWorkspaceErrorKind.InvalidRequest);
                    }
                    if (value.TryGetProperty("numberValue", out _))
                    {
                        var format = cell.TryGetProperty("effectiveFormat", out var f) && f.ValueKind == JsonValueKind.Object && f.TryGetProperty("numberFormat", out var nf) && nf.ValueKind == JsonValueKind.Object && nf.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
                        type = NumberType(format);
                        //日付の書式でも、時刻のある値 (小数のあるシリアル値) は日時。日付の列にすると、その行が読めない
                        if (type == SheetsColumnType.Date && value.GetProperty("numberValue") is { ValueKind: JsonValueKind.Number } number && number.TryGetDecimal(out var serial) && serial != decimal.Truncate(serial)) type = SheetsColumnType.DateTime;
                    }
                    else if (value.TryGetProperty("boolValue", out _)) type = SheetsColumnType.Bool;
                    else if (value.TryGetProperty("stringValue", out var s) && SheetsValues.IsNotEmptyText(s)) type = SheetsColumnType.String;
                    if (type == null) continue;
                    hasValue = true;
                    (isUnused ? unusedTypes : types).Add(c, type.Value, Settings.HeaderRow + r);
                }
                if (hasValue && !isUnused && Settings.MaxRows < ++count) throw TooManyRows(table);
            }

            var columns = new List<SheetsColumnDefinition>();
            for (var c = 0; c < headers.Count; c++)
            {
                //データの行に値の無い列は、まだ使っていない行の値で決める (チェックボックスだけを先に並べた台帳でも、その列は真偽)
                var inferred = types.Get(c) ?? unusedTypes.Get(c) ?? SheetsColumnType.String;
                var old = previous?.FirstOrDefault(e => e.Name == headers[c]);
                var keep = old?.KeepType == true;
                columns.Add(new SheetsColumnDefinition { Name = headers[c], Type = keep ? old!.Type : inferred, IsReadOnly = readOnly[c], KeepType = keep, Index = c });
                if (notes == null || keep || inferred != SheetsColumnType.String) continue;
                //型を決めたのと同じ側 (データの行に値があれば、データの行) で見る
                var decided = types.Get(c) != null ? types : unusedTypes;
                if (decided.Get(c) == null) notes.Add(GoogleSheetsTypeNote.NoValues(table, headers[c]));
                else if (decided.FindOddCell(c) is { } odd) notes.Add(GoogleSheetsTypeNote.Mixed(table, headers[c], odd.Major, odd.Type, odd.Row));
            }
            return columns;
        }

        //列ごとに、見た値の型をまとめる
        sealed class ColumnTypes(int count)
        {
            readonly SheetsColumnType?[] _types = new SheetsColumnType?[count];
            //知らせ用: 列ごとの、型ごとのセルの数と最初の行 (型の決め方には使わない)
            readonly Dictionary<SheetsColumnType, (int Count, int FirstRow)>?[] _seen = new Dictionary<SheetsColumnType, (int Count, int FirstRow)>?[count];

            public void Add(int column, SheetsColumnType type, int row)
            {
                var seen = _seen[column] ??= new();
                seen[type] = seen.TryGetValue(type, out var s) ? (s.Count + 1, s.FirstRow) : (1, row);
                var current = _types[column];
                if (current == null) _types[column] = type;
                //日付と日時の混ざった列は日時 (日付は 0 時の日時として読める。文字の列にすると、値がシリアル値の数で出る)
                else if (current != type) _types[column] = IsDateLike(current.Value) && IsDateLike(type) ? SheetsColumnType.DateTime : SheetsColumnType.String;
            }

            /// <summary>列の型 (型が混ざっていれば String)。値が 1 つも無ければ null。</summary>
            public SheetsColumnType? Get(int column) => _types[column];

            /// <summary>
            /// 型の混ざった列の、いちばん多い型 (同じ数なら、先に出た型) と、それと違う型の最初のセル。混ざっていなければ null。
            /// 日付と日時は 1 つの型として数える (混ざっても日時の列になるので)。
            /// </summary>
            public (SheetsColumnType Major, SheetsColumnType Type, int Row)? FindOddCell(int column)
            {
                if (_seen[column] is not { } seen) return null;
                static int Group(SheetsColumnType type) => IsDateLike(type) ? -1 : (int)type;
                var groups = seen.GroupBy(e => Group(e.Key))
                    .Select(g => (Count: g.Sum(e => e.Value.Count), FirstRow: g.Min(e => e.Value.FirstRow), Types: g.OrderBy(e => e.Value.FirstRow).Select(e => e.Key).ToList()))
                    .OrderByDescending(g => g.Count).ThenBy(g => g.FirstRow).ToList();
                if (groups.Count < 2) return null;
                var odd = groups.Skip(1).OrderBy(g => g.FirstRow).First();
                //多い方が日付と日時の両方なら、列の型と同じ日時で言う
                var major = groups[0].Types.Count == 1 ? groups[0].Types[0] : SheetsColumnType.DateTime;
                return (major, odd.Types[0], odd.FirstRow);
            }
        }

        /// <summary>
        /// キーの列のある表の、まだ使っていない行か: キーが空で、ほかの書ける列の値が、無いか FALSE (オフのチェックボックス) だけの行。
        /// 台帳の下の方まで先にチェックボックスや数式を入れてあるタブでは、データの無い行にも FALSE や数式の結果がある (FALSE と 0 を実測。割り算なら #DIV/0!)。
        /// 読み取り専用の列の値は、数式の結果と、配列数式が流し込んだ値だけを、データと見なさない。
        /// 読み取り専用の列でも、手で入れた値 (数式の混ざる列に、数式の代わりに打った値) は、書ける列の値と同じに見る。
        /// 手で入れた値があるのにキーが空の行は、まだ使っていない行にしない (キーの付け忘れなので、エラーで伝える)。
        /// </summary>
        /// <remarks>
        /// セルは、入力 (userEnteredValue の全体か、userEnteredValue/formulaValue) も読んだ応答のもの (<see cref="IsEntered"/>)。
        /// 読み取り専用の列が無ければ、入力は見ないので、effectiveValue だけの応答でよい (<see cref="TableCellFields"/>)。
        /// </remarks>
        static bool IsUnusedRow(List<JsonElement> cells, int columnCount, int keyIndex, Func<int, bool> isReadOnly)
        {
            for (var c = 0; c < columnCount && c < cells.Count; c++)
            {
                if (!SheetsValues.HasValue(cells[c])) continue;
                if (c == keyIndex) return false;
                if (SheetsValues.IsFalse(cells[c])) continue;
                if (!isReadOnly(c) || IsEntered(cells[c])) return false;
            }
            return true;
        }

        /// <summary>
        /// 手で入れたセルか (数式でも、配列数式の流し込み先でもない)。実測: 手で入れたセルは userEnteredValue がある
        /// (fields が userEnteredValue/formulaValue なら、中身の無いオブジェクト)。数式のセルは formulaValue があり、流し込み先は userEnteredValue が無い。
        /// </summary>
        static bool IsEntered(JsonElement cell)
            => cell.ValueKind == JsonValueKind.Object && cell.TryGetProperty("userEnteredValue", out var entered) && entered.ValueKind == JsonValueKind.Object && !entered.TryGetProperty("formulaValue", out _);

        /// <summary>
        /// 表の行を読むときの、セルの読む項目。キーの列のある表で、読み取り専用の列があれば、セルが数式かどうかも読む
        /// (まだ使っていない行の見分けで、読み取り専用の列の、手で入れた値と数式の結果を分けるため。応答は 3 割ほど大きくなる。実測)。
        /// </summary>
        static string TableCellFields(SheetsTableDefinition definition)
            => !definition.IsReadOnlyTable && definition.SheetColumns.Any(e => e.IsReadOnly) ? "values(effectiveValue,userEnteredValue/formulaValue)" : "values(effectiveValue)";

        //見出しのセルの文字 (数値・真偽の見出しも文字にする)
        static string HeaderText(JsonElement value)
        {
            if (value.TryGetProperty("stringValue", out var s) && s.ValueKind == JsonValueKind.String) return s.GetString() ?? string.Empty;
            if (value.TryGetProperty("numberValue", out var n) && SheetsValues.TryGetNumber(n, out var d)) return SheetsValues.FormatNumber(d);
            if (value.TryGetProperty("boolValue", out var b) && b.ValueKind is JsonValueKind.True or JsonValueKind.False) return b.GetBoolean() ? "TRUE" : "FALSE";
            //エラーのセルは使えない見出し (空と同じ)
            return string.Empty;
        }

        //見出しのセルがエラー (許可の前の IMPORTRANGE・壊れた配列数式など) なら、「見出しが無い」「メタ情報と違う」でなく、そのセルを示して断る。
        //見るのは、見出しとして使う列 (count 個)。型の推定 (withTrailingErrors) では、そのすぐ右に続くエラーのセルも見る。右に続くエラーのセルは、見出しの最後の列がエラーになったもので、
        //見ないと、その列が黙って表から落ちる (エラーのセルの見出しの文字は空なので、末尾の空のセルと一緒に切り落とされる)。
        //空のセルを挟んだ右のセルは、表の外なので見ない。読み出しでは、定義の列より右のセルは、エラーでも表の外 (利用者が右に足した列)
        void ThrowIfHeaderError(string table, List<JsonElement> headerCells, int count, bool withTrailingErrors)
        {
            for (var c = 0; c < headerCells.Count && (withTrailingErrors || c < count); c++)
            {
                var errorText = SheetsValues.ErrorTextOf(headerCells[c]);
                if (errorText == null)
                {
                    if (count <= c) break;
                    continue;
                }
                throw new GoogleWorkspaceException($"{Owner}: the header cell of column {SheetsTableDefinition.ColumnLetter(c)} (row {Settings.HeaderRow.ToString(CultureInfo.InvariantCulture)}) of table '{table}' is an error ({errorText}). " +
                    "Fix the cell in the spreadsheet.", GoogleWorkspaceErrorKind.InvalidRequest);
            }
        }

        //読み出しで、見出しの行が定義と違ったとき。
        //スプレッドシートから作った定義 (メタ情報のファイルを使わない構成) は、ここで捨てて、次の読み出しで作り直す (アプリを起動し直さなくてよい)。
        //この読み出しは例外で終える (同じ要求の中で、読んだ後に定義を替えない)
        GoogleWorkspaceException HeaderChanged(SheetsTableDefinition definition)
        {
            var isInferred = DiscardInferredDefinition(definition);
            //列は変わっていなくて、見出しの上に行 (表題の行など) を挿し込まれただけのときも、ここに来る。そのままメタ情報を更新すると、挿し込まれた行を見出しとして定義を作るので、先に確かめるよう伝える
            var row = Settings.HeaderRow.ToString(CultureInfo.InvariantCulture);
            var moved = $" If rows were inserted above the header row (the column names are no longer in row {row}), remove them, or change HeaderRow of the connection string, instead.";
            return isInferred
                ? new($"{Owner}: the header row (row {row}) of the tab of table '{definition.Name}' is different from the columns the connector read from the spreadsheet before " +
                    "(a column was added, removed, renamed or moved). The connector reads the columns again on the next read. Try again." + moved, GoogleWorkspaceErrorKind.InvalidRequest)
                : new($"{Owner}: the header row (row {row}) of the tab of table '{definition.Name}' is different from the Google Sheets metadata " +
                    "(a column was added, removed, renamed or moved). Update the Google Sheets metadata in the designer (and deploy the design again)." + moved, GoogleWorkspaceErrorKind.InvalidRequest);
        }

        //スプレッドシートから作った定義なら捨てる (次に呼ばれたときに作り直す)。メタ情報のファイルの定義なら false。
        //同じ定義を持つ別の要求が先に捨てていても (その後に作り直した定義は、捨てない)、スプレッドシートから作った定義として答える
        //(「いま持っている定義か」で答えると、同時に走った 2 つ目の要求に、使っていないメタ情報のファイルの更新を案内する)
        bool DiscardInferredDefinition(SheetsTableDefinition definition)
        {
            lock (_definitions)
            {
                if (_definitions.TryGetValue(definition.Name, out var cached) && ReferenceEquals(cached, definition)) _definitions.Remove(definition.Name);
                return _inferred.TryGetValue(definition, out _);
            }
        }

        /// <summary>
        /// 書く前の確かめで、定義では書ける列の見出しの位置に、数式のセルがあったとき (<see cref="FindChangedHeader"/>)。
        /// その列の見出しを数式に変えた (列は同じ) のか、見出しが数式の列が挿し込まれた・動かされた (列がずれた) のかを、数式の文字からは見分けられないので、どちらでも書かない。
        /// 見出しを数式に変えた列は、定義を作り直すと読み取り専用になる (スプレッドシートから作った定義は、ここで捨てて、次の読み出しで作り直す)。
        /// </summary>
        internal GoogleWorkspaceException HeaderFormulaInWritableColumn(SheetsTableDefinition definition, string column)
        {
            var isInferred = DiscardInferredDefinition(definition);
            return new($"The header cell at the position of column '{column}' of the tab of table '{definition.Name}' is a formula, but the column is not read-only in " +
                (isInferred ? "the columns the connector read from the spreadsheet before" : "the Google Sheets metadata") +
                " (the header was changed to a formula, or a column was added or moved while saving). Nothing was written. " +
                (isInferred
                    ? "The connector reads the columns again on the next read. Try again."
                    : "Try again. If this happens again, update the Google Sheets metadata in the designer (and deploy the design again)."),
                GoogleWorkspaceErrorKind.Conflict);
        }

        /// <summary>
        /// 書く前の確かめで、定義では書ける列のセルに、数式があったとき (定義を作った後に、数式を入れられた)。定義を作り直すと、その列は読み取り専用になる。
        /// スプレッドシートから作った定義は、ここで捨てて、次の読み出しで作り直す (捨てないと、アプリを起動し直すまで、同じセルの更新が毎回ここで止まる)。
        /// </summary>
        internal GoogleWorkspaceException FormulaInWritableCell(SheetsTableDefinition definition, int rowNumber, string column)
        {
            var isInferred = DiscardInferredDefinition(definition);
            return new($"The cell of row {rowNumber.ToString(CultureInfo.InvariantCulture)}, column '{column}' of table '{definition.Name}' has a formula, so it is not overwritten. Nothing was written. " +
                (isInferred
                    ? "The connector reads the columns again on the next read (the column becomes read-only)."
                    : "Update the Google Sheets metadata (the column becomes read-only)."),
                GoogleWorkspaceErrorKind.InvalidRequest);
        }

        //見出しの行 (HeaderRow) が空のとき・タブの行が HeaderRow より少ないとき。見出しの上に行を挿し込まれて、見出しが下へずれたときも、ここに来る
        GoogleWorkspaceException HeaderMissing(string table)
            => new($"{Owner}: the tab of table '{table}' has no header row (row {Settings.HeaderRow.ToString(CultureInfo.InvariantCulture)} is empty or is not in the tab). Write the column names in that row. " +
                "If rows were inserted above the header row, remove them, or change HeaderRow of the connection string to the row of the column names.", GoogleWorkspaceErrorKind.InvalidRequest);

        // ---------------------------------------------------------------- 読み出し

        /// <summary>グリッドで読んだタブの行 (見出しの行から。<see cref="Rows"/> の [0] が見出しの行)。JSON の文書を持つので使い終わったら Dispose する。</summary>
        internal sealed class GridRows : IDisposable
        {
            readonly JsonDocument _document;
            public List<JsonElement> Rows { get; }
            /// <summary>行を読んだ応答に入っていた、タブのタイトル・行数・固定した行の数 (行と同じ時のもの。先に引いた行数より新しい)。</summary>
            public SheetProperties Sheet { get; }

            public GridRows(JsonDocument document, List<JsonElement> rows, SheetProperties sheet)
            {
                _document = document;
                Rows = rows;
                Sheet = sheet;
            }

            public void Dispose() => _document.Dispose();
        }

        /// <summary>
        /// タブの見出しの行から最後の行までを、グリッド (spreadsheets.get の rowData) で読む。cellFields はセル (CellData) の読む項目。
        /// 応答のタブの ID・読んだ範囲の始まり (見出しの行・A 列) を確かめる。省かれた末尾の行は無いものとして扱う。
        /// </summary>
        /// <remarks>
        /// 範囲の終わりは、先に引いたタブの行数 (sheet)。行数を引いてから読むまでの間に、ほかの人が行を挿し込むと、最後の行が範囲の外に出て、応答から欠ける (実測)。
        /// 応答にタブの今の行数を入れさせて (範囲つきの spreadsheets.get も、タブの全体の行数を返す。実測)、求めた範囲より多ければ、その行数で読み直す。
        /// 行が減っていたときは、Google が範囲をタブの大きさに切り詰めて返す (実測) ので、読み直さない。
        /// </remarks>
        internal async Task<GridRows> ReadGridAsync(string table, SheetProperties sheet, string cellFields)
        {
            if (sheet.RowCount < Settings.HeaderRow) throw HeaderMissing(table);
            for (var attempt = 1; ; attempt++)
            {
                var grid = await ReadGridOnceAsync(table, sheet, cellFields);
                if (grid.Sheet.RowCount <= sheet.RowCount) return grid;
                grid.Dispose();
                if (MaxGridReads <= attempt)
                    throw new GoogleWorkspaceException($"{Owner}: rows were being added to the tab of table '{table}' while it was read, so the read was stopped (the last rows could be missing). Try again.",
                        GoogleWorkspaceErrorKind.Conflict);
                sheet = grid.Sheet;
            }
        }

        //読んでいる間に行が足され続けたときに、読む回数の上限 (これを超えたら Conflict)
        const int MaxGridReads = 3;

        async Task<GridRows> ReadGridOnceAsync(string table, SheetProperties sheet, string cellFields)
        {
            var fields = "sheets(properties(sheetId,title,gridProperties(rowCount,frozenRowCount)),data(startRow,startColumn,rowData(" + cellFields + ")))";
            var url = SpreadsheetUrl + "?ranges=" + Uri.EscapeDataString(RowsRange(sheet.Title, Settings.HeaderRow, sheet.RowCount)) + "&fields=" + Uri.EscapeDataString(fields);
            var json = await _client.SendAsync(HttpMethod.Get, url, null, true) ?? throw Unexpected($"the cells of table '{table}'");
            try
            {
                JsonElement? data = null;
                SheetProperties? now = null;
                if (json.RootElement.TryGetProperty("sheets", out var sheets) && sheets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var s in sheets.EnumerateArray())
                    {
                        //既定値 (0) の項目は応答の JSON に入らないことがある
                        if (s.ValueKind != JsonValueKind.Object) continue;
                        if (!s.TryGetProperty("properties", out var p) || p.ValueKind != JsonValueKind.Object) p = default;
                        var id = p.ValueKind == JsonValueKind.Object && p.TryGetProperty("sheetId", out var i) && i.ValueKind == JsonValueKind.Number && i.TryGetInt32(out var n) ? n : 0;
                        if (id != sheet.SheetId) continue;
                        //タブの今の行数 (範囲でなく、タブの全体。実測)。固定した行が無ければ、項目ごと無い (実測)
                        if (p.ValueKind == JsonValueKind.Object && p.TryGetProperty("gridProperties", out var g) && g.ValueKind == JsonValueKind.Object &&
                            g.TryGetProperty("rowCount", out var rc) && rc.ValueKind == JsonValueKind.Number && rc.TryGetInt32(out var rowCount))
                        {
                            var title = p.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? sheet.Title : sheet.Title;
                            var frozen = g.TryGetProperty("frozenRowCount", out var f) && f.ValueKind == JsonValueKind.Number && f.TryGetInt32(out var fr) ? fr : 0;
                            now = new SheetProperties(sheet.SheetId, title, rowCount, frozen);
                        }
                        if (s.TryGetProperty("data", out var d) && d.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in d.EnumerateArray())
                            {
                                data = item;
                                break;
                            }
                        }
                        data ??= default(JsonElement);
                        break;
                    }
                }
                if (data == null) throw Unexpected($"the cells of table '{table}'");
                if (now == null) throw Unexpected($"the cells of table '{table}' (the response has no row count of the tab)");
                var range = data.Value;
                if (range.ValueKind == JsonValueKind.Object)
                {
                    var startRow = range.TryGetProperty("startRow", out var sr) && sr.ValueKind == JsonValueKind.Number ? sr.TryGetInt32(out var srn) ? srn : -1 : 0;
                    var startColumn = range.TryGetProperty("startColumn", out var sc) && sc.ValueKind == JsonValueKind.Number ? sc.TryGetInt32(out var scn) ? scn : -1 : 0;
                    if (startRow != Settings.HeaderRow - 1 || startColumn != 0)
                        throw Unexpected($"the cells of table '{table}' (the range of the response is not the range that was asked)");
                }
                var rows = range.ValueKind == JsonValueKind.Object && range.TryGetProperty("rowData", out var r) && r.ValueKind == JsonValueKind.Array
                    ? r.EnumerateArray().ToList() : new List<JsonElement>();
                return new GridRows(json, rows, now);
            }
            catch
            {
                json.Dispose();
                throw;
            }
        }

        static List<JsonElement> Cells(JsonElement row)
            => row.ValueKind == JsonValueKind.Object && row.TryGetProperty("values", out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().ToList() : new();

        /// <summary>
        /// 表のタブを全部読む (グリッドの effectiveValue。エラーのセルは errorValue で分かる)。定義の列が、見出しの行の A 列から同じ並びで無ければエラー (定義の範囲の中の列の追加・削除・名前の変更・入れ替え)。定義より右に足された列は読まない。
        /// 全部が空の行と、キーの列のある表のまだ使っていない行 (<see cref="IsUnusedRow"/>) は飛ばす (途中の空の行で打ち切らない)。ほかの行が MaxRows を超えたらエラー (切り捨てない)。
        /// キーの列のある表は、キーの空・重複をエラーにする。
        /// </summary>
        internal async Task<SheetData> ReadTableAsync(SheetsTableDefinition definition)
        {
            var sheet = await GetSheetAsync(definition.Name, definition.SheetId);
            using var grid = await ReadGridAsync(definition.Name, sheet, TableCellFields(definition));
            var rows = grid.Rows;

            //見出しが定義のとおりか: 定義の列が、A 列から同じ並びであること。
            //定義より右に足された列は、表の外 (読まない・書かない。列は位置で読み、追加と更新は定義の列の数だけを A 列から書くので、どの処理にも影響しない)
            var columns = definition.SheetColumns.ToList();
            var headerCells = rows.Count == 0 ? new List<JsonElement>() : Cells(rows[0]);
            ThrowIfHeaderError(definition.Name, headerCells, columns.Count, false);
            var header = headerCells.Take(columns.Count).Select(cell => cell.ValueKind == JsonValueKind.Object && cell.TryGetProperty("effectiveValue", out var e) && e.ValueKind == JsonValueKind.Object ? HeaderText(e) : string.Empty);
            if (!header.SequenceEqual(columns.Select(e => e.Name), StringComparer.Ordinal)) throw HeaderChanged(definition);

            //タイトル・行数・固定した行の数は、行を読んだ応答のもの (行と同じ時のもの)
            var result = new SheetData { Title = grid.Sheet.Title, RowCount = grid.Sheet.RowCount, FrozenRowCount = grid.Sheet.FrozenRowCount };
            var keyIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var r = 1; r < rows.Count; r++)
            {
                var rowNumber = Settings.HeaderRow + r;
                var cells = Cells(rows[r]);
                //見出しより右のセルは見ない。末尾の省略された空のセルは空
                if (!cells.Take(columns.Count).Any(SheetsValues.HasValue)) continue;
                //キーの列の無い表は、数式だけのタブ (IMPORTRANGE・ピボット テーブルなど) のこともあるので、数式の結果だけの行も読む
                if (!definition.IsReadOnlyTable && IsUnusedRow(cells, columns.Count, definition.Key.Index, c => columns[c].IsReadOnly)) continue;
                if (Settings.MaxRows <= result.Rows.Count) throw TooManyRows(definition.Name);
                var row = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var column in columns)
                    row[column.Name] = column.Index < cells.Count ? SheetsValues.FromCell(definition.Name, column, rowNumber, cells[column.Index]) : null;
                if (definition.IsReadOnlyTable)
                {
                    row[SheetsTableDefinition.RowColumn] = (decimal)rowNumber;
                }
                else
                {
                    var key = row[definition.KeyColumn];
                    if (key == null)
                        throw new GoogleWorkspaceException($"{Owner}: the key column '{definition.KeyColumn}' of row {rowNumber.ToString(CultureInfo.InvariantCulture)} of table '{definition.Name}' is empty. " +
                            "Every row must have a key.", GoogleWorkspaceErrorKind.InvalidRequest);
                    var text = SheetsValues.KeyText(SheetsValues.ToComparable(key)!);
                    if (keyIndex.TryGetValue(text, out var other))
                        throw new GoogleWorkspaceException($"{Owner}: rows {other.ToString(CultureInfo.InvariantCulture)} and {rowNumber.ToString(CultureInfo.InvariantCulture)} of table '{definition.Name}' " +
                            $"have the same key in column '{definition.KeyColumn}'. Keys must be unique.", GoogleWorkspaceErrorKind.InvalidRequest);
                    keyIndex[text] = rowNumber;
                }
                result.Rows.Add(row);
                result.RowNumbers.Add(rowNumber);
            }
            return result;
        }

        // ---------------------------------------------------------------- 書き込み

        /// <summary>
        /// 行を 1 つ足す (values:append・RAW・INSERT_ROWS)。値は見出しの全部の列 (左から順)。
        /// 応答の updatedRows が 1 でなければ結果不明 (WriteResultUnknown)。送り直さない。
        /// 応答に tableRange が無いときも結果不明: Google が表を見つけられずに、見出しの行の位置に行を挿し込んだ (タブを読んだ後に、見出しの上へ空の行を挿し込まれた・見出しの行を空にされた)。
        /// 行は入った後なので、防げない。足した行が表の下に無いことを伝える。
        /// 戻り値が false なら、何も書かれていない: 429 で断られて待った・送る前にトークンが使えなくなっていた・401 で断られた (<see cref="GoogleClient.SendPositionalWriteAsync"/>)。
        /// 書く先はタブの名前と列の位置で決まるので、同じ要求を送り直さない: 呼ぶ側が、タブを読み直して (名前・見出し・キーの重なり・行数)、attempt を 1 つ増やして呼び直す。
        /// </summary>
        internal async Task<bool> AppendAsync(string table, string title, JsonArray row, int attempt = 1)
        {
            var range = CellsRange(title, Settings.HeaderRow, 0, row.Count - 1);
            var url = SpreadsheetUrl + "/values/" + Uri.EscapeDataString(range) + ":append?valueInputOption=RAW&insertDataOption=INSERT_ROWS";
            var body = new JsonObject { ["range"] = range, ["majorDimension"] = "ROWS", ["values"] = new JsonArray(row) };
            var (mustRecheck, json) = await _client.SendPositionalWriteAsync(HttpMethod.Post, url, body, attempt);
            if (mustRecheck) return false;
            using var disposing = json;
            var updatedRows = json != null && json.RootElement.TryGetProperty("updates", out var updates) && updates.ValueKind == JsonValueKind.Object &&
                updates.TryGetProperty("updatedRows", out var u) && u.ValueKind == JsonValueKind.Number && u.TryGetInt32(out var n) ? n : -1;
            if (updatedRows != 1)
                throw new GoogleWorkspaceException($"{Owner}: Google accepted the append to table '{table}' but did not report one appended row. " +
                    "The row may have been written. Check the tab before retrying.", GoogleWorkspaceErrorKind.WriteResultUnknown);
            //実測: 表が見つかれば、応答に tableRange がある。無いのは、範囲 (見出しの行の A 列から最後の列まで) のセルに値が 1 つも無かったとき。
            //Google は、すぐ下に表があっても探さずに、範囲の行に行を挿し込む (そこにあった行から下は、上書きされずに 1 行ずれる)。足した行は、表の下でなく、見出しの行の位置にある。
            //タブを読んだときは見出しがあったので、その後に、見出しの上へ空の行を挿し込まれたか、見出しの行を空にされた。題のある行を挿し込まれて、題のすぐ下に入った形は、tableRange があるので、ここでは見分けられない
            if (!json!.RootElement.TryGetProperty("tableRange", out _))
                throw new GoogleWorkspaceException($"{Owner}: the row was added to the tab of table '{table}', but not under the table. Google put it in row {Settings.HeaderRow.ToString(CultureInfo.InvariantCulture)} " +
                    "(the header row of the connection), because that row was empty at that moment: someone inserted rows above the header row, or cleared it, while saving. " +
                    "The rows below moved down and nothing was overwritten. Fix the header row in the spreadsheet, and move the added row under the table (do not delete it).",
                    GoogleWorkspaceErrorKind.WriteResultUnknown);
            return true;
        }

        //行の目印 (Developer Metadata) のキー。目印は書き込み 1 回の間だけ付けて、終わったら消す
        internal const string RowAnchorKey = "codeer.lowcode.row";

        //目印がタブの上限まで溜まっているときの、Google の文言 (400 INVALID_ARGUMENT。実測。REQ-01 の 33)
        const string RowAnchorStorageFullMessage = "would exceed the allowed storage limit";

        //外しそこねた目印の ID (この接続が付けたものだけ)。次に目印を付ける要求と一緒に外す (CreateRowAnchorAsync)。プロセスを止めると忘れる (残った目印は、文書の掃除の手順で消す)
        readonly ConcurrentQueue<long> _leftAnchors = new();
        const int MaxLeftAnchorsPerRequest = 50;

        /// <summary>外しそこねた目印を覚える。次に目印を付ける要求と一緒に外す。</summary>
        internal void RememberLeftAnchor(long metadataId) => _leftAnchors.Enqueue(metadataId);

        static JsonObject AnchorFilter(long metadataId)
            => new() { ["developerMetadataLookup"] = new JsonObject { ["metadataId"] = metadataId } };

        /// <summary>
        /// 行に目印 (Developer Metadata) を付ける (batchUpdate の createDeveloperMetadata。位置は行番号で指す)。目印は行と一緒に動くので、この後は行番号に頼らずにその行を指せる。
        /// 付けた行が求めた行かは、<see cref="ReadAnchoredRowAsync"/> で確かめる (付けるまでの間に行が動くと別の行に付く)。
        /// </summary>
        internal async Task<long> CreateRowAnchorAsync(string table, int sheetId, int rowNumber)
        {
            var request = new JsonObject
            {
                ["createDeveloperMetadata"] = new JsonObject
                {
                    ["developerMetadata"] = new JsonObject
                    {
                        ["metadataKey"] = RowAnchorKey,
                        ["metadataValue"] = Guid.NewGuid().ToString("N"),
                        ["location"] = RowLocation(sheetId, rowNumber),
                        ["visibility"] = "PROJECT",
                    },
                },
            };
            //前の書き込みで外しそこねた目印 (RememberLeftAnchor) を、同じ要求の先頭で外す (要求を増やさない。もう無い目印を指しても、何も起きない)
            var left = new List<long>();
            while (left.Count < MaxLeftAnchorsPerRequest && _leftAnchors.TryDequeue(out var leftId)) left.Add(leftId);
            var requests = new JsonArray();
            foreach (var leftId in left) requests.Add(new JsonObject { ["deleteDeveloperMetadata"] = new JsonObject { ["dataFilter"] = AnchorFilter(leftId) } });
            requests.Add(request);
            //失敗したら、外せたか分からないので、次の機会にもう一度外す (例外は、下の catch がそのまま扱う。いつも false)。
            //要求そのものを断られたとき (400) だけは、覚え直さない (外す要求のせいで断られたのなら、この後の更新と削除が全部止まる)
            bool KeepLeftAnchors(Exception e)
            {
                if (e is not GoogleWorkspaceException { Kind: GoogleWorkspaceErrorKind.InvalidRequest })
                    foreach (var leftId in left) _leftAnchors.Enqueue(leftId);
                return false;
            }
            JsonDocument? json;
            try
            {
                json = await _client.SendAsync(HttpMethod.Post, SpreadsheetUrl + ":batchUpdate", new JsonObject { ["requests"] = requests }, false);
            }
            catch (Exception e) when (KeepLeftAnchors(e))
            {
                throw;
            }
            catch (GoogleWorkspaceException e) when (e.Kind == GoogleWorkspaceErrorKind.WriteResultUnknown)
            {
                //目印は行の値ではないので、行は何も書いていない (目印が残っても読み書きに影響しない)
                throw new GoogleWorkspaceException($"{Owner}: could not mark the row of table '{table}' before writing. Nothing was written to the rows. Try again.",
                    GoogleWorkspaceErrorKind.ServiceUnavailable, e.StatusCode, e.ErrorStatus, e);
            }
            catch (GoogleWorkspaceException e) when (e.Kind == GoogleWorkspaceErrorKind.InvalidRequest && e.Message.Contains(RowAnchorStorageFullMessage, StringComparison.Ordinal))
            {
                //外しそこねた目印が、タブの上限 (30,000 文字。この目印で 600 個。実測) まで溜まっている。Google の文言だけでは、何をすればよいか分からないので案内を足す。
                //自動では消さない (キーで消すと、ほかのプロセスが書いている途中の目印も消える)
                throw new GoogleWorkspaceException($"{Owner}: could not mark the row of table '{table}' before writing, because the tab is full of row markers that earlier writes could not remove. " +
                    "Nothing was written to the rows. Updates and deletes of this tab fail until the markers are removed: while the application is stopped, " +
                    $"send deleteDeveloperMetadata with the metadataKey '{RowAnchorKey}' to spreadsheets.batchUpdate of the Google Sheets API (see the document of the connector). " +
                    $"Google said: {e.Message}", GoogleWorkspaceErrorKind.InvalidRequest, e.StatusCode, e.ErrorStatus, e);
            }
            using var _ = json;
            if (json != null && json.RootElement.TryGetProperty("replies", out var replies) && replies.ValueKind == JsonValueKind.Array)
            {
                //前に外しそこねた目印を外す要求を先に入れたときは、その応答 (deleteDeveloperMetadata) が先に並ぶ
                foreach (var reply in replies.EnumerateArray())
                {
                    if (reply.ValueKind != JsonValueKind.Object || !reply.TryGetProperty("createDeveloperMetadata", out var created)) continue;
                    if (created.ValueKind == JsonValueKind.Object && created.TryGetProperty("developerMetadata", out var metadata) && metadata.ValueKind == JsonValueKind.Object &&
                        metadata.TryGetProperty("metadataId", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var value)) return value;
                    break;
                }
            }
            throw Unexpected($"the row marker of table '{table}'");
        }

        /// <summary>
        /// 目印の付いた行のセルと今の行番号 (values:batchGetByDataFilter・FORMULA。数式のセルは "=" で始まる文字)。目印の行が無ければ null。
        /// <paramref name="headerSheetId"/> を渡すと、同じ要求で、そのタブの見出しの行も読む (Header。渡さなければ null)。
        /// 応答の要素の順は決まっていない (実測) ので、どの要素かは、応答に写されるフィルター (dataFilters) で見分ける。
        /// </summary>
        internal async Task<(int RowNumber, List<JsonElement> Cells, List<JsonElement>? Header)?> ReadAnchoredRowAsync(string table, long metadataId, int? headerSheetId = null)
        {
            var filters = new JsonArray(AnchorFilter(metadataId));
            if (headerSheetId is { } sheetId)
                filters.Add(new JsonObject { ["gridRange"] = new JsonObject { ["sheetId"] = sheetId, ["startRowIndex"] = Settings.HeaderRow - 1, ["endRowIndex"] = Settings.HeaderRow } });
            var body = new JsonObject
            {
                ["dataFilters"] = filters,
                ["majorDimension"] = "ROWS",
                ["valueRenderOption"] = "FORMULA",
            };
            //読むだけの要求なので送り直してよい
            using var json = await _client.SendAsync(HttpMethod.Post, SpreadsheetUrl + "/values:batchGetByDataFilter", body, true) ?? throw Unexpected($"the marked row of table '{table}'");
            if (!json.RootElement.TryGetProperty("valueRanges", out var ranges) || ranges.ValueKind != JsonValueKind.Array) return null;
            static bool IsFor(JsonElement entry, string filter)
                => entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("dataFilters", out var f) && f.ValueKind == JsonValueKind.Array && f.EnumerateArray().Any(e => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(filter, out _));
            static List<JsonElement> FirstRow(JsonElement valueRange)
                => valueRange.ValueKind == JsonValueKind.Object && valueRange.TryGetProperty("values", out var v) && v.ValueKind == JsonValueKind.Array && v.EnumerateArray().FirstOrDefault() is { ValueKind: JsonValueKind.Array } first
                    ? first.EnumerateArray().Select(e => e.Clone()).ToList() : new();
            var entries = ranges.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("valueRange", out var range) && range.ValueKind == JsonValueKind.Object).ToList();
            List<JsonElement>? header = null;
            if (headerSheetId != null)
            {
                //見出しの行が読めなかった (要素が無い) ときは、空の見出し = 定義と違う、として扱う
                var headerEntry = entries.FirstOrDefault(e => IsFor(e, "gridRange"));
                header = headerEntry.ValueKind == JsonValueKind.Object ? FirstRow(headerEntry.GetProperty("valueRange")) : new();
            }
            var matched = headerSheetId == null ? entries : entries.Where(e => IsFor(e, "developerMetadataLookup")).ToList();
            if (matched.Count == 0) return null;
            if (1 < matched.Count) throw new GoogleWorkspaceException($"{Owner}: the row marker of table '{table}' matched more than one range.", GoogleWorkspaceErrorKind.Conflict);
            var valueRange = matched[0].GetProperty("valueRange");
            var rangeText = valueRange.TryGetProperty("range", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? string.Empty : string.Empty;
            var rowNumber = FirstRowOf(rangeText) ?? throw Unexpected($"the marked row of table '{table}'");
            var cells = new List<JsonElement>();
            if (valueRange.TryGetProperty("values", out var values) && values.ValueKind == JsonValueKind.Array)
            {
                var rows = values.EnumerateArray().ToList();
                if (1 < rows.Count) throw new GoogleWorkspaceException($"{Owner}: the row marker of table '{table}' covers more than one row.", GoogleWorkspaceErrorKind.Conflict);
                if (rows.Count == 1 && rows[0].ValueKind == JsonValueKind.Array) cells.AddRange(rows[0].EnumerateArray().Select(e => e.Clone()));
            }
            return (rowNumber, cells, header);
        }

        /// <summary>
        /// 数式のまま読んだ見出しの行 (<see cref="ReadAnchoredRowAsync"/> の Header) が、表の定義の列の並びのままかを確かめ、違う最初の列の名前を返す (同じなら null)。
        /// 見出しのセルが数式の列は、数式の文字が返るので見比べられない。飛ばすのは、定義で読み取り専用の列だけ (見出しのセルが数式の列は、定義を作るときに、いつも読み取り専用になる。その列には書かない)。
        /// 定義では書ける列の位置に数式のセルがあれば、違う、とする (isFormula = true)。飛ばすと、定義の最後の列の前に、見出しが数式の列が挿し込まれたときに、
        /// 右へずれた最後の列に気づかずに、その値を挿し込まれた列に書く。定義より右の列は見ない。
        /// </summary>
        internal static string? FindChangedHeader(SheetsTableDefinition definition, IReadOnlyList<JsonElement> header, out bool isFormula)
        {
            isFormula = false;
            foreach (var column in definition.SheetColumns)
            {
                var text = string.Empty;
                if (column.Index < header.Count)
                {
                    var cell = header[column.Index];
                    text = cell.ValueKind switch
                    {
                        JsonValueKind.String => cell.GetString() ?? string.Empty,
                        JsonValueKind.Number => SheetsValues.TryGetNumber(cell, out var number) ? SheetsValues.FormatNumber(number) : string.Empty,
                        JsonValueKind.True => "TRUE",
                        JsonValueKind.False => "FALSE",
                        _ => string.Empty,
                    };
                }
                if (string.Equals(text, column.Name, StringComparison.Ordinal)) continue;
                if (text.StartsWith('='))
                {
                    if (column.IsReadOnly) continue;
                    isFormula = true;
                }
                return column.Name;
            }
            return null;
        }

        //A1 記法の範囲 ('タブ'!A5:Z5・'タブ'!5:5) の始まりの行番号
        static int? FirstRowOf(string range)
        {
            var separator = range.LastIndexOf('!');
            var cells = separator < 0 ? range : range[(separator + 1)..];
            var first = cells.Split(':')[0];
            var digits = new string(first.SkipWhile(char.IsLetter).ToArray());
            return digits.Length != 0 && digits.All(char.IsDigit) && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var row) && 0 < row ? row : null;
        }

        /// <summary>
        /// 目印の付いた行に値を書く (values:batchUpdateByDataFilter・RAW)。row は A 列からの値で、null のセルは書かない (Sheets API は null を飛ばす)。
        /// 行の位置を指すのは目印なので、確かめてから書くまでの間に行が並べ替え・挿入・削除されても、別の行には書かない。書いたセルの数を返す (目印の行が無くなっていれば 0)。
        /// 応答から書けたかが分からなければ WriteResultUnknown (「行が無かった」にすると、書けているのに失敗と伝えることになる)。
        /// 戻り値が null なら、何も書かれていない: 429 で断られて待った・送る前にトークンが使えなくなっていた・401 で断られた (<see cref="GoogleClient.SendPositionalWriteAsync"/>)。
        /// 値は A 列からの位置で書くので、同じ要求を送り直さない: 呼ぶ側が、見出し・キー・書くセルを確かめ直して、attempt を 1 つ増やして呼び直す。
        /// 書いた後の行のセル (Cells。数式のまま) と行番号も返す (includeValuesInResponse)。実測: 応答の updatedData は、目印の行の全体で、null を送って書かなかったセルの値も入る。
        /// 確かめてから書くまでの間に、行の番号を変えない編集 (上書きの貼り付け・セルを消して上に詰める) で、目印の行に別のレコードが来ていれば、そのレコードのキーが返る
        /// (目印は行に付いたままなので、防げない。呼ぶ側が、キーを見比べて、書いた後に気づく)。
        /// </summary>
        internal async Task<(int Updated, int RowNumber, List<JsonElement> Cells)?> UpdateAnchoredRowAsync(string table, long metadataId, JsonArray row, int attempt = 1)
        {
            var body = new JsonObject
            {
                ["valueInputOption"] = "RAW",
                //確かめ (ReadAnchoredRowAsync) と同じ読み方。要求は増えない (応答が、行 1 つの分だけ大きくなる)
                ["includeValuesInResponse"] = true,
                ["responseValueRenderOption"] = "FORMULA",
                ["data"] = new JsonArray(new JsonObject
                {
                    ["dataFilter"] = AnchorFilter(metadataId),
                    ["majorDimension"] = "ROWS",
                    ["values"] = new JsonArray(row),
                }),
            };
            var (mustRecheck, json) = await _client.SendPositionalWriteAsync(HttpMethod.Post, SpreadsheetUrl + "/values:batchUpdateByDataFilter", body, attempt);
            if (mustRecheck) return null;
            using var disposing = json;
            if (json != null)
            {
                if (json.RootElement.TryGetProperty("totalUpdatedCells", out var cells))
                {
                    if (cells.ValueKind == JsonValueKind.Number && cells.TryGetInt32(out var n))
                    {
                        if (n <= 0) return (0, 0, new());
                        //書いた行の、書いた後のセル。無ければ、どの行に書いたかを確かめられない (下の例外)
                        if (json.RootElement.TryGetProperty("responses", out var responses) && responses.ValueKind == JsonValueKind.Array && responses.GetArrayLength() == 1 &&
                            responses[0].ValueKind == JsonValueKind.Object && responses[0].TryGetProperty("updatedData", out var data) && data.ValueKind == JsonValueKind.Object &&
                            data.TryGetProperty("range", out var range) && range.ValueKind == JsonValueKind.String && FirstRowOf(range.GetString() ?? string.Empty) is { } rowNumber &&
                            data.TryGetProperty("values", out var values) && values.ValueKind == JsonValueKind.Array && values.GetArrayLength() == 1 && values[0].ValueKind == JsonValueKind.Array)
                            return (n, rowNumber, values[0].EnumerateArray().Select(e => e.Clone()).ToList());
                    }
                }
                //合う目印が無ければ、spreadsheetId だけが返る (実測)
                else if (json.RootElement.TryGetProperty("spreadsheetId", out _)) return (0, 0, new());
            }
            throw new GoogleWorkspaceException($"{Owner}: Google accepted the update of table '{table}', but the response does not tell whether the row was written. Check the tab before retrying.",
                GoogleWorkspaceErrorKind.WriteResultUnknown);
        }

        /// <summary>目印を消す (batchUpdate の deleteDeveloperMetadata)。</summary>
        /// <param name="once">429 で断られても、待ってやり直さない (書く要求が割り当てで断られ続けた後の後始末。同じ割り当てに掛かって、エラーを返すまでの時間が延びる)。</param>
        internal async Task DeleteRowAnchorAsync(long metadataId, bool once = false)
        {
            var request = new JsonObject { ["deleteDeveloperMetadata"] = new JsonObject { ["dataFilter"] = AnchorFilter(metadataId) } };
            var body = new JsonObject { ["requests"] = new JsonArray(request) };
            using var _ = once
                ? await _client.SendWriteOnceAsync(HttpMethod.Post, SpreadsheetUrl + ":batchUpdate", body)
                : await _client.SendAsync(HttpMethod.Post, SpreadsheetUrl + ":batchUpdate", body, false);
        }

        static JsonObject RowLocation(int sheetId, int rowNumber)
            => new() { ["dimensionRange"] = new JsonObject { ["sheetId"] = sheetId, ["dimension"] = "ROWS", ["startIndex"] = rowNumber - 1, ["endIndex"] = rowNumber } };

        /// <summary>
        /// 目印の行を消す。行は番号でしか消せない (deleteDimension) ので、目印の位置を読んでから消すまでの間に行が動くことに備えて、
        /// 1 つの batchUpdate (まとめて実行され、どれかが断られると全部が行われない。実測) に、3 つの要求を入れる:
        /// 1. その行にある目印を外す (ID と位置の両方で指す。その行に無ければ何もしない)
        /// 2. 同じ ID の目印を、その行に付け直す (目印が別の行に残っていれば、ID が重なるので断られる = 行が動いていたら、何も消さずに 400 で終わる)
        /// 3. その行を消す (付け直した目印は、行と一緒に消える)
        /// appendRow なら、3 の前に、タブの下に空の行を 1 つ足す (固定していない行が 1 つも残らない削除は、Google が 400 で断る。実測)。
        /// 戻り値は、1 が目印を外したか (= 消した行が、目印の行だったか)。false は、目印がもう無かった (ほかの人が、同じ時に目印の行を消した) ので、
        /// 詰まってその番号に来た別の行を消したこと (目印が無いと 2 が通るので、これは防げない。気づけるだけ)。
        /// 戻り値が null なら、何も消えていない: 429 で断られて待った・送る前にトークンが使えなくなっていた・401 で断られた (<see cref="GoogleClient.SendPositionalWriteAsync"/>)。
        /// 行は番号で消すので、同じ要求を送り直さない (待っている間に目印の行が消されると、2 が通って、詰まってその番号に来た行を消す):
        /// 呼ぶ側が、目印の今の位置を読み直して、attempt を 1 つ増やして呼び直す。
        /// </summary>
        internal async Task<bool?> DeleteAnchoredRowAsync(int sheetId, long metadataId, int rowNumber, bool appendRow = false, int attempt = 1)
        {
            var filter = AnchorFilter(metadataId);
            var lookup = (JsonObject)filter["developerMetadataLookup"]!;
            lookup["metadataLocation"] = RowLocation(sheetId, rowNumber);
            lookup["locationMatchingStrategy"] = "EXACT_LOCATION";
            var requests = new JsonArray(
                new JsonObject { ["deleteDeveloperMetadata"] = new JsonObject { ["dataFilter"] = filter } },
                new JsonObject
                {
                    ["createDeveloperMetadata"] = new JsonObject
                    {
                        ["developerMetadata"] = new JsonObject
                        {
                            ["metadataId"] = metadataId,
                            ["metadataKey"] = RowAnchorKey,
                            ["metadataValue"] = Guid.NewGuid().ToString("N"),
                            ["location"] = RowLocation(sheetId, rowNumber),
                            ["visibility"] = "PROJECT",
                        },
                    },
                });
            if (appendRow) requests.Add(new JsonObject { ["appendDimension"] = new JsonObject { ["sheetId"] = sheetId, ["dimension"] = "ROWS", ["length"] = 1 } });
            requests.Add(new JsonObject
            {
                ["deleteDimension"] = new JsonObject
                {
                    ["range"] = new JsonObject { ["sheetId"] = sheetId, ["dimension"] = "ROWS", ["startIndex"] = rowNumber - 1, ["endIndex"] = rowNumber },
                },
            });
            var (mustRecheck, json) = await _client.SendPositionalWriteAsync(HttpMethod.Post, SpreadsheetUrl + ":batchUpdate", new JsonObject { ["requests"] = requests }, attempt);
            if (mustRecheck) return null;
            using var disposing = json;
            if (json != null && json.RootElement.TryGetProperty("replies", out var replies) && replies.ValueKind == JsonValueKind.Array && 0 < replies.GetArrayLength() &&
                replies[0].ValueKind == JsonValueKind.Object && replies[0].TryGetProperty("deleteDeveloperMetadata", out var removed) && removed.ValueKind == JsonValueKind.Object)
            {
                //外した目印が無ければ、deletedDeveloperMetadata の項目ごと無い (実測)
                return removed.TryGetProperty("deletedDeveloperMetadata", out var list) && list.ValueKind == JsonValueKind.Array && 0 < list.GetArrayLength();
            }
            //行は消えている (200) が、消した行が目印の行だったかが分からない
            throw new GoogleWorkspaceException($"{Owner}: a row was deleted, but the response of Google does not tell whether it was the row asked for. Check the tab before retrying.",
                GoogleWorkspaceErrorKind.WriteResultUnknown);
        }
    }
}
