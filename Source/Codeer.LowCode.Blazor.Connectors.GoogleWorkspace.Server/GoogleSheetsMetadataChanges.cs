namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// メタ情報の更新 (<see cref="GoogleSheetsMetadataFile.UpdateAsync"/>) の結果。前のファイルから、型か読み取り専用が変わった列と、型を決められずに文字にした列を持つ。
    /// 型の推定は、スプレッドシートの今の中身で決まる (型の違う値が 1 つ混ざると文字・数式が 1 つ入ると読み取り専用) ので、
    /// 更新のたびに、列の扱いが知らないうちに変わることがある。呼ぶ側 (デザイナ・道具) は、変わった列を利用者に見せる。
    /// </summary>
    public sealed class GoogleSheetsMetadataUpdateResult
    {
        internal GoogleSheetsMetadataUpdateResult(string dataSourceName, IReadOnlyList<GoogleSheetsColumnChange> changedColumns, IReadOnlyList<GoogleSheetsTypeNote> typeNotes)
        {
            DataSourceName = dataSourceName;
            ChangedColumns = changedColumns;
            TypeNotes = typeNotes;
        }

        /// <summary>データソース名。</summary>
        public string DataSourceName { get; }

        /// <summary>
        /// 前のファイルにも新しい定義にもある列のうち、型か読み取り専用が変わったもの (表の名前の順・列は見出しの順)。
        /// 前のファイルが無い (初めての更新)・前のファイルに無い表・足された列・無くなった列は入らない。
        /// </summary>
        public IReadOnlyList<GoogleSheetsColumnChange> ChangedColumns { get; }

        /// <summary>
        /// 型を決められずに、文字 (String) にした列 (表の名前の順・列は見出しの順): 型の違う値が混ざった列と、値の無い列。
        /// 前のファイルが無くても (初めての更新でも) 入る。変わっていなくても、更新のたびに入る。
        /// メタ情報のファイルで "KeepType": true を書いた列は入らない (文字の列として使うと決めた列は、KeepType を書けば出なくなる)。
        /// </summary>
        public IReadOnlyList<GoogleSheetsTypeNote> TypeNotes { get; }
    }

    /// <summary>型を決められずに文字にした理由。</summary>
    public enum GoogleSheetsTypeNoteKind
    {
        /// <summary>型の違う値が混ざっている (日付と日時が混ざっただけの列は、日時の列になるので、入らない)。</summary>
        MixedTypes,
        /// <summary>値が 1 つも無い (見出しだけのタブ・まだ使っていない列。書式だけを付けてあっても同じ)。</summary>
        NoValues,
    }

    /// <summary>メタ情報の更新で、型を決められずに文字 (String) にした列。</summary>
    public sealed class GoogleSheetsTypeNote
    {
        GoogleSheetsTypeNote(GoogleSheetsTypeNoteKind kind, string table, string column, SheetsColumnType? majorType, SheetsColumnType? oddType, int? oddRow)
        {
            Kind = kind;
            Table = table;
            Column = column;
            MajorType = majorType;
            OddType = oddType;
            OddRow = oddRow;
        }

        internal static GoogleSheetsTypeNote NoValues(string table, string column) => new(GoogleSheetsTypeNoteKind.NoValues, table, column, null, null, null);

        internal static GoogleSheetsTypeNote Mixed(string table, string column, SheetsColumnType major, SheetsColumnType odd, int row) => new(GoogleSheetsTypeNoteKind.MixedTypes, table, column, major, odd, row);

        /// <summary>理由。</summary>
        public GoogleSheetsTypeNoteKind Kind { get; }
        /// <summary>表名 (接続文字列の Sheets の別名)。</summary>
        public string Table { get; }
        /// <summary>列名 (見出し)。</summary>
        public string Column { get; }
        /// <summary>型の混ざった列の、いちばん多い型 (同じ数なら、上の行にある方)。値の無い列は null。</summary>
        public SheetsColumnType? MajorType { get; }
        /// <summary>型の混ざった列の、いちばん多い型と違う型の、最初のセルの型。値の無い列は null。</summary>
        public SheetsColumnType? OddType { get; }
        /// <summary>そのセルの行 (スプレッドシートの行番号)。値の無い列は null。セルの値は持たない。</summary>
        public int? OddRow { get; }
    }

    /// <summary>メタ情報の更新で、型か読み取り専用が変わった列。</summary>
    public sealed class GoogleSheetsColumnChange
    {
        internal GoogleSheetsColumnChange(string table, string column, SheetsColumnType previousType, SheetsColumnType type, bool wasReadOnly, bool isReadOnly)
        {
            Table = table;
            Column = column;
            PreviousType = previousType;
            Type = type;
            WasReadOnly = wasReadOnly;
            IsReadOnly = isReadOnly;
        }

        /// <summary>表名 (接続文字列の Sheets の別名)。</summary>
        public string Table { get; }
        /// <summary>列名 (見出し)。</summary>
        public string Column { get; }
        /// <summary>前のファイルの型。</summary>
        public SheetsColumnType PreviousType { get; }
        /// <summary>新しい型。</summary>
        public SheetsColumnType Type { get; }
        /// <summary>前のファイルで読み取り専用だったか。</summary>
        public bool WasReadOnly { get; }
        /// <summary>新しい定義で読み取り専用か。</summary>
        public bool IsReadOnly { get; }
        /// <summary>型が変わったか。</summary>
        public bool IsTypeChanged => PreviousType != Type;
        /// <summary>読み取り専用かどうかが変わったか。</summary>
        public bool IsReadOnlyChanged => WasReadOnly != IsReadOnly;

        internal static List<GoogleSheetsColumnChange> Find(IReadOnlyDictionary<string, List<SheetsColumnDefinition>> previous, IEnumerable<SheetsTableDefinition> tables)
        {
            var changes = new List<GoogleSheetsColumnChange>();
            foreach (var table in tables.OrderBy(e => e.Name, StringComparer.Ordinal))
            {
                if (!previous.TryGetValue(table.Name, out var oldColumns)) continue;
                foreach (var column in table.SheetColumns)
                {
                    var old = oldColumns.FirstOrDefault(e => e.Name == column.Name);
                    if (old == null || (old.Type == column.Type && old.IsReadOnly == column.IsReadOnly)) continue;
                    changes.Add(new GoogleSheetsColumnChange(table.Name, column.Name, old.Type, column.Type, old.IsReadOnly, column.IsReadOnly));
                }
            }
            return changes;
        }
    }
}
