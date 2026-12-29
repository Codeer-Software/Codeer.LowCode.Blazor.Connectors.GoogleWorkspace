using Codeer.LowCode.Blazor.DataIO.Db.Definition;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>列の型 (メタ情報の更新のときにセルの値と書式から推定する。メタ情報のファイルの Type)。</summary>
    public enum SheetsColumnType
    {
        /// <summary>文字。推定できない列・型の混ざった列もこれ。.NET では string。</summary>
        String,
        /// <summary>数値 (通貨・割合・時刻の書式も含む)。.NET では decimal。</summary>
        Number,
        /// <summary>日付の書式の列。.NET では DateOnly。</summary>
        Date,
        /// <summary>日時の書式の列。.NET では DateTime (Kind は Unspecified。スプレッドシートの時刻をそのまま扱い、時差の換算をしない)。</summary>
        DateTime,
        /// <summary>真偽 (チェックボックスなど)。.NET では bool。</summary>
        Bool,
    }

    sealed class SheetsColumnDefinition
    {
        /// <summary>列名 (見出しのセルの文字。モジュールの DbColumn)。</summary>
        public string Name { get; init; } = string.Empty;
        public SheetsColumnType Type { get; init; }
        /// <summary>書き込めない列 (数式のある列・行番号の列)。</summary>
        public bool IsReadOnly { get; init; }
        /// <summary>メタ情報の更新で型を推定し直さない (手で直した型を残す)。</summary>
        public bool KeepType { get; init; }
        /// <summary>シートの列の位置 (0 始まり。A 列が 0)。行番号の列は -1。</summary>
        public int Index { get; init; } = -1;
    }

    /// <summary>
    /// 表 (スプレッドシートのタブ 1 つ) の定義。列 = 見出しの行のセル (左から順に。A 列から空でないセルが続く範囲)。
    /// キーの列を接続文字列に書いていない表は、行番号の列 (__row) をキーにした読み取り専用の表。
    /// </summary>
    sealed class SheetsTableDefinition
    {
        /// <summary>行番号の列 (シートの行の番号。1 始まり)。キーの列を書いていない表のキー。</summary>
        internal const string RowColumn = "__row";

        //見出しの長さの上限
        const int MaxHeaderLength = 100;

        /// <summary>表名 (接続文字列の Sheets に書いた別名)。</summary>
        public string Name { get; init; } = string.Empty;
        /// <summary>タブの ID (接続文字列の Sheets のもの)。</summary>
        public int SheetId { get; init; }
        /// <summary>キーの列名 (見出し。キーを書いていない表は <see cref="RowColumn"/>)。</summary>
        public string KeyColumn { get; init; } = RowColumn;
        /// <summary>読み取り専用の表 (キーの列を書いていない)。</summary>
        public bool IsReadOnlyTable => KeyColumn == RowColumn;
        /// <summary>列 (シートの列の順。行番号の列があれば最後)。</summary>
        public List<SheetsColumnDefinition> Columns { get; } = new();

        /// <summary>シートの列 (行番号の列を除く。見出しの順)。</summary>
        public IEnumerable<SheetsColumnDefinition> SheetColumns => Columns.Where(e => 0 <= e.Index);

        public SheetsColumnDefinition? FindColumn(string name) => Columns.FirstOrDefault(e => e.Name == name);

        public SheetsColumnDefinition Key => FindColumn(KeyColumn)!;

        /// <summary>
        /// 見出しを列名に使えない理由 (使えるなら null)。空・前後の空白・制御文字・/ (本体が JSON の列の区切りに使う)・. (リンク越しの名前と紛らわしい)・
        /// , と : (接続文字列の Sheets の区切り)・行番号の列の名前・長すぎる見出し。
        /// </summary>
        internal static string? GetHeaderProblem(string header)
        {
            if (string.IsNullOrWhiteSpace(header)) return "empty";
            if (header.Trim().Length != header.Length) return "has spaces at the start or the end";
            if (MaxHeaderLength < header.Length) return $"is longer than {MaxHeaderLength} characters";
            if (header.Any(char.IsControl)) return "has a control character (a line break or a tab)";
            if (header.IndexOfAny(['/', '.', ',', ':']) >= 0) return "has one of the characters / . , :";
            if (header == RowColumn) return $"is the reserved name {RowColumn}";
            return null;
        }

        /// <summary>A1 記法の列の文字 (0 → A・25 → Z・26 → AA)。</summary>
        internal static string ColumnLetter(int index)
        {
            var text = string.Empty;
            for (var n = index + 1; 0 < n; n = (n - 1) / 26) text = (char)('A' + (n - 1) % 26) + text;
            return text;
        }

        /// <summary>A1 記法のタブ名 (いつも ' で囲み、中の ' は重ねる)。</summary>
        internal static string QuoteTitle(string title) => "'" + title.Replace("'", "''") + "'";

        public DbTableDefinition ToTableDefinition()
        {
            var table = new DbTableDefinition { Name = Name };
            foreach (var column in Columns)
            {
                var (netType, rawType) = column.Type switch
                {
                    SheetsColumnType.Number => (typeof(decimal), column.Index < 0 ? "sheets_row" : "sheets_number"),
                    SheetsColumnType.Date => (typeof(DateOnly), "sheets_date"),
                    SheetsColumnType.DateTime => (typeof(DateTime), "sheets_datetime"),
                    SheetsColumnType.Bool => (typeof(bool), "sheets_bool"),
                    _ => (typeof(string), "sheets_text"),
                };
                table.Columns.Add(new DbColumnDefinition
                {
                    Name = column.Name,
                    NetTypeFullName = netType.FullName!,
                    RawDbTypeName = rawType,
                    //スプレッドシートのセルはどれも空にできる
                    IsNullable = true,
                    //日時はスプレッドシートの時刻 (壁時計の時刻) のまま。UTC の時点ではない
                    IsUtcInstant = false,
                });
            }
            return table;
        }

        /// <summary>メタ情報の列 (シートの列) と接続文字列の結び付きから、実行に使う定義を作る。キーの列がメタ情報に無ければ例外。</summary>
        internal static SheetsTableDefinition Create(string dataSourceName, string name, GoogleSheetBinding binding, IEnumerable<SheetsColumnDefinition> sheetColumns)
        {
            var definition = new SheetsTableDefinition { Name = name, SheetId = binding.SheetId, KeyColumn = binding.KeyColumn ?? RowColumn };
            var index = 0;
            foreach (var column in sheetColumns)
            {
                definition.Columns.Add(new SheetsColumnDefinition { Name = column.Name, Type = column.Type, IsReadOnly = column.IsReadOnly, KeepType = column.KeepType, Index = index++ });
            }
            if (binding.KeyColumn == null)
            {
                definition.Columns.Add(new SheetsColumnDefinition { Name = RowColumn, Type = SheetsColumnType.Number, IsReadOnly = true, Index = -1 });
            }
            else
            {
                var key = definition.FindColumn(binding.KeyColumn)
                    ?? throw new GoogleWorkspaceException($"Google Sheets data source '{dataSourceName}': the key column '{binding.KeyColumn}' of table '{name}' is not in the header row of the tab. " +
                        "Check Sheets of the connection string (if the design has a Google Sheets metadata file, also update the Google Sheets metadata). " +
                        //見出しの上に題の行を挿し込まれたタブでは、題の行を見出しとして読むので、ここに来る
                        "If rows were inserted above the header row of the tab, remove them, or change HeaderRow of the connection string, before that.", GoogleWorkspaceErrorKind.NotFound);
                if (key.IsReadOnly)
                    throw new GoogleWorkspaceException($"Google Sheets data source '{dataSourceName}': the key column '{binding.KeyColumn}' of table '{name}' has formulas. A key column must hold plain values.");
            }
            return definition;
        }
    }
}
