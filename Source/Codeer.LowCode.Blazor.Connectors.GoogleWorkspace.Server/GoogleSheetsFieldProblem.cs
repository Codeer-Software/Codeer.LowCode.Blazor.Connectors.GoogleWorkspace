using Codeer.LowCode.Blazor.Repository.Design;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>列とフィールドの食い違いの種類。</summary>
    public enum GoogleSheetsFieldProblemKind
    {
        /// <summary>
        /// フィールドの種類が、列の型に合わない (文字の列に結んだ DateField・NumberField・BooleanField など)。
        /// 文字の列では、エラーにならずに、違う値が読み書きされる (日付は、スプレッドシートに文字として入り、読むときは、文字が日付の形でなければ空になる)。
        /// ほかの型の列では、保存が断られる。
        /// </summary>
        TypeMismatch,
        /// <summary>
        /// 読み取り専用の列 (数式のある列) に結んだフィールドが、詳細のレイアウトで入力できる。
        /// 追加では、入れた値が書かれずに成功になり、更新では、値を変えるとエラーになる。
        /// </summary>
        ReadOnlyColumn,
    }

    /// <summary>
    /// メタ情報のファイルの列と、モジュールのフィールドの食い違い (<see cref="GoogleSheetsMetadataFile.FindFieldProblems"/>)。
    /// デザイナのデザインチェックに出すためのもの。文言は、出す側が作る。
    /// </summary>
    public sealed class GoogleSheetsFieldProblem
    {
        internal GoogleSheetsFieldProblem(GoogleSheetsFieldProblemKind kind, string module, string field, string fieldType, string table, string column, SheetsColumnType columnType, string? layout)
        {
            Kind = kind;
            Module = module;
            Field = field;
            FieldType = fieldType;
            Table = table;
            Column = column;
            ColumnType = columnType;
            Layout = layout;
        }

        /// <summary>食い違いの種類。</summary>
        public GoogleSheetsFieldProblemKind Kind { get; }
        /// <summary>モジュール名。</summary>
        public string Module { get; }
        /// <summary>フィールド名。</summary>
        public string Field { get; }
        /// <summary>フィールドの種類 (DateField など)。</summary>
        public string FieldType { get; }
        /// <summary>表名 (モジュールの DbTable)。</summary>
        public string Table { get; }
        /// <summary>列名 (フィールドの DbColumn)。</summary>
        public string Column { get; }
        /// <summary>メタ情報のファイルの列の型。</summary>
        public SheetsColumnType ColumnType { get; }
        /// <summary>
        /// 入力できる形で置かれている詳細のレイアウトの名前 (<see cref="GoogleSheetsFieldProblemKind.ReadOnlyColumn"/> だけ。既定のレイアウトは空の文字)。
        /// いくつもあれば、名前の順で最初のもの。
        /// </summary>
        public string? Layout { get; }

        /// <summary>
        /// データソースのモジュールのフィールドを、表の列の定義と見比べる。表・列がメタ情報に無いものは見ない (無いことは、本体のデザインチェックが知らせる)。
        /// </summary>
        internal static List<GoogleSheetsFieldProblem> Find(IReadOnlyDictionary<string, List<SheetsColumnDefinition>> tables, string dataSourceName, IEnumerable<ModuleDesign> modules)
        {
            var problems = new List<GoogleSheetsFieldProblem>();
            foreach (var module in modules)
            {
                if (module == null || module.DataSourceName != dataSourceName || string.IsNullOrEmpty(module.DbTable)) continue;
                if (!tables.TryGetValue(module.DbTable, out var columns)) continue;
                foreach (var field in module.Fields.OfType<DbValueFieldDesignBase>())
                {
                    if (string.IsNullOrEmpty(field.DbColumn)) continue;
                    //リンク越しのフィールド (名前が「リンクのフィールド.相手のフィールド」) の列は、相手のモジュールの表の列。相手のモジュールで見る
                    if (field.Name.Contains('.')) continue;
                    var column = columns.FirstOrDefault(e => e.Name == field.DbColumn);
                    if (column == null) continue;
                    var fieldType = FieldTypeName(field);
                    if (!IsTypeMatched(field, column.Type))
                        problems.Add(new GoogleSheetsFieldProblem(GoogleSheetsFieldProblemKind.TypeMismatch, module.Name, field.Name, fieldType, module.DbTable, column.Name, column.Type, null));
                    //追加も更新もしないモジュールは、書かないので見ない
                    if (column.IsReadOnly && (module.CanCreate || module.CanUpdate) && FindEditableLayout(module, field.Name) is { } layout)
                        problems.Add(new GoogleSheetsFieldProblem(GoogleSheetsFieldProblemKind.ReadOnlyColumn, module.Name, field.Name, fieldType, module.DbTable, column.Name, column.Type, layout));
                }
            }
            return problems;
        }

        static string FieldTypeName(FieldDesignBase field)
        {
            var name = field.GetType().Name;
            return name.EndsWith("Design", StringComparison.Ordinal) ? name[..^"Design".Length] : name;
        }

        /// <summary>
        /// フィールドの種類が、列の型の値を読み書きできるか。決まった型の値を持つ 4 つの種類だけを見る
        /// (TextField・IdField・LinkField・SelectField などは、どの型の列にも結べるので、見ない)。
        /// 書き込みは、コネクターの値の変換 (<see cref="SheetsValues.TryConvert"/>) が受け取る組み合わせ:
        /// 数値の列は数、日付・日時の列は日付と日時、真偽の列は真偽だけ。文字の列は何でも受け取って文字にする (エラーにならずに、違う値になる)。
        /// </summary>
        static bool IsTypeMatched(DbValueFieldDesignBase field, SheetsColumnType type) => field switch
        {
            DateFieldDesign or DateTimeFieldDesign => type is SheetsColumnType.Date or SheetsColumnType.DateTime,
            NumberFieldDesign => type == SheetsColumnType.Number,
            BooleanFieldDesign => type == SheetsColumnType.Bool,
            _ => true,
        };

        /// <summary>
        /// フィールドが、表示だけ (IsViewOnly) でなく置かれている詳細のレイアウトの名前。無ければ null。
        /// 表示だけかどうかは、置いた所の設定が無ければ、外側のレイアウトの設定を引き継ぐ (どこにも無ければ、入力できる)。
        /// 一覧のレイアウト・スクリプトでの切り替え・権限は見ない。
        /// </summary>
        static string? FindEditableLayout(ModuleDesign module, string fieldName)
        {
            foreach (var layout in module.DetailLayouts.OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                if (layout.Value?.Layout != null && HasEditable(layout.Value.Layout, fieldName, false)) return layout.Key;
            }
            return null;
        }

        static bool HasEditable(LayoutDesignBase layout, string fieldName, bool inherited)
        {
            var isViewOnly = layout.IsViewOnly ?? inherited;
            switch (layout)
            {
                case FieldLayoutDesign field:
                    return field.FieldName == fieldName && !isViewOnly;
                case GridLayoutDesign grid:
                    return grid.Rows.Where(e => e != null).SelectMany(e => e.Columns).Any(e => e?.Layout != null && HasEditable(e.Layout, fieldName, isViewOnly));
                case TabLayoutDesign tab:
                    return tab.Layouts.Any(e => e != null && HasEditable(e, fieldName, isViewOnly));
                case CanvasLayoutDesign canvas:
                    return canvas.Elements.Any(e => e?.Layout != null && HasEditable(e.Layout, fieldName, isViewOnly));
                default:
                    return false;
            }
        }
    }
}
