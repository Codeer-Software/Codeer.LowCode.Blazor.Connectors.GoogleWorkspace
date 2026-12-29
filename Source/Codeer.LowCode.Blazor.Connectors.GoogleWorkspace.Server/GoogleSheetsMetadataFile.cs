using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.Repository.Design;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// 表の定義 (メタ情報) を保存したファイル (googlesheets.&lt;データソース名&gt;.metadata.json)。デザインのプロジェクトのサーバー専用ファイルに置き、
    /// デザインと一緒に配られる (App.zip に入る)。デザイナも Web アプリもこのファイルから表の定義を読む (スプレッドシートに取りに行かない)。
    /// 接続の情報 (スプレッドシートの ID・サービス アカウント・鍵) は入らない。
    /// 列の型 (Type) は手で直してよい。直した列に "KeepType": true を書くと、次の更新でもその型が残る。
    /// タブの ID・キーの列は実行時の接続文字列の Sheets のものを使う (ファイルの SheetId・Key は書き出したときのもので、読む人の手がかり)。
    /// </summary>
    public sealed class GoogleSheetsMetadataFile
    {
        class TableData
        {
            public string Name { get; set; } = string.Empty;
            /// <summary>書き出したときのタブの ID (手がかり。実行時は接続文字列のもの)。</summary>
            public int SheetId { get; set; }
            /// <summary>書き出したときのタブのタイトル (手がかり)。</summary>
            public string? Title { get; set; }
            /// <summary>書き出したときのキーの列 (手がかり。キーの列を書いていない表は __row)。</summary>
            public string? Key { get; set; }
            public List<ColumnData> Columns { get; set; } = new();
        }

        class ColumnData
        {
            public string Name { get; set; } = string.Empty;
            public SheetsColumnType Type { get; set; }
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public bool ReadOnly { get; set; }
            [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
            public bool KeepType { get; set; }
        }

        class FileData
        {
            public List<TableData> Tables { get; set; } = new();
        }

        static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
            //知らない項目 (名前の打ち間違い・大文字小文字の違い) は、黙って無視せずにエラーにする。無視すると、"keepType": true と書いた列の型が、次の更新で推定に戻る
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };

        static readonly ConcurrentDictionary<string, SemaphoreSlim> _updateLocks = new(StringComparer.OrdinalIgnoreCase);

        //読んだ定義 (場所とデータソースごと)。中身 (プロジェクト) か App.zip の更新日時と大きさ (配られたデザイン) が変わるまで使い回す。
        //値は差し替えるだけで中を変えないので、読む側はロックなしで使える
        sealed class Entry
        {
            public object Sync { get; } = new();
            public (object Stamp, Dictionary<string, List<SheetsColumnDefinition>> Tables)? Loaded { get; set; }
        }

        static readonly ConcurrentDictionary<string, Entry> _cache = new(StringComparer.OrdinalIgnoreCase);

        readonly string _directory;
        readonly bool _isDeployedDesign;

        GoogleSheetsMetadataFile(string directory, bool isDeployedDesign)
        {
            //空は今のフォルダ (本体が App.zip を探す場所と同じ)
            _directory = string.IsNullOrEmpty(directory) ? Directory.GetCurrentDirectory() : Path.GetFullPath(directory);
            _isDeployedDesign = isDeployedDesign;
        }

        /// <summary>デザインのプロジェクトのファイル (デザイナ用)。</summary>
        /// <param name="projectDirectory">デザインのプロジェクトのフォルダ。</param>
        public static GoogleSheetsMetadataFile FromProject(string projectDirectory) => new(projectDirectory, false);

        /// <summary>配られたデザイン (App.zip) の中のファイル (Web アプリ用)。App.zip が差し替わると次の読み出しから新しい内容になる。</summary>
        /// <param name="designFileDirectory">App.zip のあるフォルダ。</param>
        public static GoogleSheetsMetadataFile FromDeployedDesign(string designFileDirectory) => new(designFileDirectory, true);

        internal static string GetFileName(string dataSourceName)
            => $"googlesheets.{string.Concat(dataSourceName.Select(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.' ? c : '_'))}.metadata.json";

        /// <summary>
        /// 接続の Sheets の全部の表の列を、スプレッドシートの見出しとセルから作り直して、プロジェクトのサーバー専用ファイルに保存する (次のデプロイでデザインと一緒に配られる)。
        /// 前のファイルで KeepType の付いた列は、前の型を残す。読めなければファイルを変えない。書き終えてから置き換える。同じファイルの更新は直列にする。
        /// </summary>
        /// <param name="connection">スプレッドシートへの接続。</param>
        /// <param name="projectDirectory">デザインのプロジェクトのフォルダ。</param>
        /// <returns>
        /// 更新の結果。前のファイルから、型か読み取り専用が変わった列と、型を決められずに文字にした列 (型の混ざった列・値の無い列) を持つ (ファイルは、新しい定義で書いてある)。
        /// 型の違う値が 1 つ混ざった列は文字に、数式が 1 つ入った列は読み取り専用に変わるので、呼ぶ側は、これらの列を利用者に見せる。
        /// </returns>
        public static async Task<GoogleSheetsMetadataUpdateResult> UpdateAsync(GoogleSheetsConnection connection, string projectDirectory)
        {
            var fileName = GetFileName(connection.Settings.Name);
            var updateLock = _updateLocks.GetOrAdd(Path.Combine(Path.GetFullPath(projectDirectory), fileName), _ => new SemaphoreSlim(1, 1));
            await updateLock.WaitAsync();
            try
            {
                var bytes = Access(fileName, false, false, () => DesignDataFileManager.ReadProjectServerFile(projectDirectory, fileName));
                //読めない前のファイルを、黙って捨てない (直した型の KeepType が消える)。Parse の文言が、直すか消すかを案内する
                var previous = bytes == null ? new() : Parse(bytes, fileName);
                var notes = new List<GoogleSheetsTypeNote>();
                var tables = await connection.InferTableDefinitionsAsync(null, name => previous.GetValueOrDefault(name), notes);
                //表が 1 つも無い定義で、前のファイル (直した型の KeepType も) を置き換えない。設定の検証が先に断るので、ふつうはここに来ない
                if (tables.Count == 0)
                    throw new GoogleWorkspaceException($"The Google Sheets metadata file '{fileName}' was not updated: the data source '{connection.Settings.Name}' has no table in Sheets of the connection string.");
                var titles = (await connection.GetSheetsAsync()).ToDictionary(e => e.SheetId, e => e.Title);
                var content = Serialize(tables, titles);
                //書く内容を読み直して、同じ定義になることを確かめてから書く
                var written = Parse(content, fileName);
                if (written.Count != tables.Count || written.Values.Sum(e => e.Count) != tables.Sum(e => e.SheetColumns.Count()))
                    throw new GoogleWorkspaceException($"The Google Sheets metadata file '{fileName}' could not be written correctly.");
                Access(fileName, true, false, () => { DesignDataFileManager.WriteProjectServerFile(projectDirectory, fileName, content); return true; });
                //列は見出しの順のまま、表を名前の順にする (安定な並べ替え)
                return new GoogleSheetsMetadataUpdateResult(connection.Settings.Name, GoogleSheetsColumnChange.Find(previous, tables), notes.OrderBy(e => e.Table, StringComparer.Ordinal).ToList());
            }
            finally
            {
                updateLock.Release();
            }
        }

        static byte[] Serialize(List<SheetsTableDefinition> tables, Dictionary<int, string> titles)
        {
            var data = new FileData
            {
                Tables = tables.OrderBy(e => e.Name, StringComparer.Ordinal).Select(table => new TableData
                {
                    Name = table.Name,
                    SheetId = table.SheetId,
                    Title = titles.GetValueOrDefault(table.SheetId),
                    Key = table.KeyColumn,
                    Columns = table.SheetColumns.Select(e => new ColumnData { Name = e.Name, Type = e.Type, ReadOnly = e.IsReadOnly, KeepType = e.KeepType }).ToList(),
                }).ToList(),
            };
            return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data, _jsonOptions));
        }

        /// <summary>このファイルの表の列 (表名 → シートの列。見出しの順)。ファイルが無ければ空。</summary>
        internal Dictionary<string, List<SheetsColumnDefinition>> Load(string dataSourceName)
        {
            var fileName = GetFileName(dataSourceName);
            var entry = _cache.GetOrAdd((_isDeployedDesign ? "zip|" : "project|") + _directory + "|" + fileName, _ => new Entry());
            lock (entry.Sync)
            {
                if (_isDeployedDesign)
                {
                    //App.zip の更新日時と大きさで差し替えを知る (読む前に取る)
                    var stamp = Access(fileName, false, ZipStamp);
                    if (entry.Loaded is { } loaded && loaded.Stamp.Equals(stamp)) return loaded.Tables;
                    var bytes = Access(fileName, false, () =>
                    {
                        using var stream = DesignDataFileManager.GetServerFile(_directory, fileName);
                        return stream?.ToArray();
                    });
                    var tables = bytes == null ? new Dictionary<string, List<SheetsColumnDefinition>>() : Parse(bytes, fileName);
                    entry.Loaded = (stamp, tables);
                    return tables;
                }
                else
                {
                    //プロジェクトのファイルは中身で比べる (小さいファイルなので読むのは毎回。解釈は変わったときだけ)
                    var bytes = Access(fileName, false, () => DesignDataFileManager.ReadProjectServerFile(_directory, fileName));
                    var content = bytes == null ? string.Empty : Convert.ToBase64String(bytes);
                    if (entry.Loaded is { } loaded && loaded.Stamp.Equals(content)) return loaded.Tables;
                    var tables = bytes == null ? new Dictionary<string, List<SheetsColumnDefinition>>() : Parse(bytes, fileName);
                    entry.Loaded = (content, tables);
                    return tables;
                }
            }
        }

        /// <summary>
        /// データソースのモジュールのフィールドと、このファイルの列の定義の食い違いを探す (デザイナのデザインチェック用。スプレッドシートには取りに行かない)。
        /// 見るのは 2 つ: 列の型に合わない種類のフィールド (文字の列に結んだ DateField・NumberField・BooleanField など) と、
        /// 読み取り専用の列に結んだフィールドが、詳細のレイアウトで入力できること。
        /// ファイルが無い・表や列がファイルに無いものは見ない。ファイルが読めなければ <see cref="GoogleWorkspaceException"/>。
        /// </summary>
        /// <param name="dataSourceName">データソース名。</param>
        /// <param name="modules">デザインのモジュール (ほかのデータソースのモジュールは飛ばす)。</param>
        public IReadOnlyList<GoogleSheetsFieldProblem> FindFieldProblems(string dataSourceName, IEnumerable<ModuleDesign> modules)
            => GoogleSheetsFieldProblem.Find(Load(dataSourceName), dataSourceName, modules);

        //ファイルの読み書きの失敗 (ほかのプロセスが開いている・権限が無い・読み取り専用・コピーの途中の App.zip) を、コネクターの例外にする
        //(呼ぶ側は GoogleWorkspaceException だけを受ける。デザイナのデザインチェックは、ほかの例外を受ける所が無い)。
        //文言にパスは入れない (内側の例外には、.NET の文言のまま残る)。失敗しても、前に読んだ内容は覚えたままで、次の呼び出しで読み直す
        T Access<T>(string fileName, bool isWrite, Func<T> access) => Access(fileName, isWrite, _isDeployedDesign, access);

        static T Access<T>(string fileName, bool isWrite, bool isDeployedDesign, Func<T> access)
        {
            try
            {
                return access();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException or System.Security.SecurityException)
            {
                throw new GoogleWorkspaceException(isWrite
                    ? $"The Google Sheets metadata file '{fileName}' could not be written (the file is read-only or in use by another program, or the folder cannot be accessed)."
                    : isDeployedDesign
                        ? $"The Google Sheets metadata file '{fileName}' could not be read from App.zip of the deployed design (App.zip is being copied, is in use by another program, is broken, or cannot be accessed). Try again; if this continues, deploy the design again."
                        : $"The Google Sheets metadata file '{fileName}' could not be read (the file is in use by another program, or cannot be accessed). Try again.",
                    GoogleWorkspaceErrorKind.NotSupported, e);
            }
        }

        //App.zip の名前は本体の配置の決まり (DesignDataFileManager が読む <フォルダ>/App.zip)
        (bool Exists, DateTime LastWriteTimeUtc, long Length) ZipStamp()
        {
            var zip = new FileInfo(Path.Combine(_directory, "App.zip"));
            return zip.Exists ? (true, zip.LastWriteTimeUtc, zip.Length) : (false, default, 0);
        }

        /// <summary>表がファイルに無いときのエラー (どこを直せばよいかを入れる)。</summary>
        internal GoogleWorkspaceException TableNotFound(string dataSourceName, string table)
            => new(_isDeployedDesign
                ? $"Table '{table}' is not in the Google Sheets metadata ({GetFileName(dataSourceName)}) of the deployed design. Update the Google Sheets metadata in the designer and deploy the design again."
                : $"Table '{table}' is not in the Google Sheets metadata ({GetFileName(dataSourceName)}) of the design project. Update the Google Sheets metadata (Tools menu of the designer).",
                GoogleWorkspaceErrorKind.NotFound);

        /// <summary>
        /// ファイルを読む。手で直したファイルの null (要素・Columns) は無いものとして読む。
        /// 知らない項目 (名前の打ち間違い・大文字小文字の違い) は、黙って無視せずにエラーにする。
        /// 型の名前の誤り・列名に使えない名前・重なる列名は、黙って飛ばさずにエラーにする (列を落とすと見出しの照合で別の列に値が入るため)。
        /// </summary>
        static Dictionary<string, List<SheetsColumnDefinition>> Parse(byte[] bytes, string fileName)
        {
            FileData? data;
            try
            {
                data = JsonSerializer.Deserialize<FileData>(bytes, _jsonOptions);
            }
            catch (JsonException e)
            {
                throw new GoogleWorkspaceException($"The Google Sheets metadata file '{fileName}' cannot be read{(string.IsNullOrEmpty(e.Path) ? string.Empty : " (" + e.Path + ")")}. " +
                    "The property names are case-sensitive, and only Tables, Name, SheetId, Title, Key, Columns, Type, ReadOnly and KeepType can be used. " +
                    "Type must be one of String, Number, Date, DateTime and Bool. ReadOnly and KeepType must be true or false. " +
                    "Fix the file, or delete it and update the Google Sheets metadata again.", GoogleWorkspaceErrorKind.NotSupported);
            }
            var tables = new Dictionary<string, List<SheetsColumnDefinition>>(StringComparer.Ordinal);
            foreach (var table in data?.Tables ?? new())
            {
                if (table == null) continue;
                //名前の無い表を飛ばすと、次のメタ情報の更新で、その表の直した型 (KeepType) が黙って推定に戻る
                if (string.IsNullOrEmpty(table.Name))
                    throw new GoogleWorkspaceException($"The Google Sheets metadata file '{fileName}' has a table without Name. Fix the file, or delete it and update the Google Sheets metadata again.",
                        GoogleWorkspaceErrorKind.NotSupported);
                var columns = new List<SheetsColumnDefinition>();
                var index = 0;
                foreach (var column in (table.Columns ?? new()).Where(e => e != null))
                {
                    if (SheetsTableDefinition.GetHeaderProblem(column.Name ?? string.Empty) != null || columns.Any(e => e.Name == column.Name) || !Enum.IsDefined(column.Type))
                        throw new GoogleWorkspaceException($"The Google Sheets metadata file '{fileName}' has an invalid column in table '{table.Name}'. Fix the file, or delete it and update the Google Sheets metadata again.",
                            GoogleWorkspaceErrorKind.NotSupported);
                    columns.Add(new SheetsColumnDefinition { Name = column.Name!, Type = column.Type, IsReadOnly = column.ReadOnly, KeepType = column.KeepType, Index = index++ });
                }
                if (!tables.TryAdd(table.Name, columns))
                    throw new GoogleWorkspaceException($"The Google Sheets metadata file '{fileName}' has more than one table '{table.Name}'. Fix the file, or delete it and update the Google Sheets metadata again.",
                        GoogleWorkspaceErrorKind.NotSupported);
            }
            return tables;
        }
    }
}
