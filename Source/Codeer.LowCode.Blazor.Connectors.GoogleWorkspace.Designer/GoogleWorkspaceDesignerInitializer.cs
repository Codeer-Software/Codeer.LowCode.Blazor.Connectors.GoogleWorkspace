using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.DesignLogic.Check;
using Codeer.LowCode.Blazor.DesignLogic.Location;
using Codeer.LowCode.Blazor.Designer.Extensibility;
using Codeer.LowCode.Blazor.Designer.Views.Windows;
using Codeer.LowCode.Blazor.SystemSettings;
using System.Globalization;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer
{
    /// <summary>
    /// デザイナで Google スプレッドシートのデータソースを扱う (AI 用の仕様ドキュメント・メタ情報の更新のメニュー・デザインチェック・デザイナ用のコネクター)。
    /// </summary>
    public static class GoogleWorkspaceDesignerInitializer
    {
        const string Prefix = "Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer.SpecDocs.";

        static DesignerEnvironment? _environment;

        static bool IsJapanese => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja";

        /// <summary>
        /// Google スプレッドシートのモジュールを設計するための AI 用の仕様ドキュメントを登録する (ai-refresh が _specs/GoogleSheets.md に書き出す)。
        /// デザイナのアプリの OnStartup で、base.OnStartup(e) より前に呼ぶ。
        /// これを呼ぶと、<see cref="CreateConnectors"/> のコネクターは表の定義を、プロジェクトのフォルダに保存したファイルから読む
        /// (スプレッドシートに取りに行くのは Tools のメニューで更新したときだけ。headless の CLI でも同じ)。
        /// </summary>
        public static void Initialize(DesignerEnvironment designerEnvironment)
        {
            _environment = designerEnvironment;
            var assembly = typeof(GoogleWorkspaceDesignerInitializer).Assembly;
            foreach (var name in assembly.GetManifestResourceNames()
                         .Where(e => e.StartsWith(Prefix, StringComparison.Ordinal) && e.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(e => e, StringComparer.Ordinal))
            {
                SpecDocCatalog.RegisterEmbedded(assembly, name);
            }
        }

        /// <summary>
        /// メニュー Tools &gt; Google スプレッドシートのメタ情報を更新 と、デザインチェックの案内を足す。デザイナのアプリの OnStartup で、base.OnStartup(e) の後に呼ぶ。
        /// メタ情報の更新は、前のメタ情報から型か読み取り専用が変わった列と、型を決められずに文字にした列 (型の混ざった列・値の無い列) があれば、窓で知らせる。
        /// デザインチェックは、メタ情報が無いこと・接続文字列の誤り・列の定義とフィールドの食い違い (列の型に合わない種類のフィールド・読み取り専用の列の入力できるフィールド) を知らせる。
        /// </summary>
        public static void Setup(DesignerEnvironment designerEnvironment)
        {
            _environment = designerEnvironment;
            designerEnvironment.AddMainMenu(() => UpdateMetadata(designerEnvironment), "Tools",
                IsJapanese ? "Google スプレッドシートのメタ情報を更新" : "Update Google Sheets Metadata");
            designerEnvironment.AddCustomDesignCheckHandler(() => CheckMetadata(designerEnvironment));
        }

        //指摘の種類のコード ("GoogleSheetsDesignCheck:番号"。デザインのファイルに保存される抑止の設定が指すので、番号は変えない・欠番は使い回さない)
        static class GoogleSheetsDesignCheck
        {
            public const int TypeMismatch = 1;
            public const int ReadOnlyColumn = 2;
        }

        //メタ情報が無い (表が 1 つも読めない) Google スプレッドシートのデータソースを使うモジュールがあれば、直し方を伝える
        //(本体のチェックは「テーブルが存在しません」とだけ言うので、何をすればよいかが分からない)。
        //メタ情報があれば、列の定義とフィールドの食い違いを伝える (本体のチェックは、列があるかだけを見る。食い違っていても、実行時にエラーにならない形がある)
        static List<DesignCheckInfo> CheckMetadata(DesignerEnvironment environment)
        {
            var result = new List<DesignCheckInfo>();
            var directory = GetProjectDirectory();
            if (string.IsNullOrEmpty(directory)) return result;
            var modules = environment.GetDesignData().Modules.ToList();
            var used = modules.Select(e => e.DataSourceName).ToHashSet();
            foreach (var dataSource in environment.GetDesignerSettings().DataSources)
            {
                if (!used.Contains(dataSource.Name)) continue;
                var settings = ReadSettings(dataSource, out var error);
                if (error != null) { result.Add(CreateSettingsError(dataSource.Name, error)); continue; }
                if (settings == null) continue;
                //メタ情報のファイルが読めないと、表の定義が 1 つも取れない。「メタ情報が無い」より先に、読めない理由を出す
                List<GoogleSheetsFieldProblem> problems;
                try
                {
                    problems = GoogleSheetsMetadataFile.FromProject(directory).FindFieldProblems(dataSource.Name, modules).ToList();
                }
                catch (GoogleWorkspaceException e)
                {
                    //文言が、直し方を案内する
                    result.Add(new AppSettingsDesignCheckInfo { Message = e.Message });
                    continue;
                }
                if (environment.GetDbInfo(dataSource.Name).Count == 0)
                {
                    result.Add(new AppSettingsDesignCheckInfo
                    {
                        Message = IsJapanese
                            ? $"Google スプレッドシートのデータソース '{dataSource.Name}' のメタ情報がありません。メニューの Tools > Google スプレッドシートのメタ情報を更新 を実行してください。"
                            : $"There is no Google Sheets metadata for the data source '{dataSource.Name}'. Run Tools > Update Google Sheets Metadata.",
                    });
                    continue;
                }
                result.AddRange(problems.Select(CreateFieldProblem));
            }
            return result;
        }

        //列の定義とフィールドの食い違い。位置はフィールド (出力の一覧の行から、そのフィールドを開ける。抑止の設定も、フィールドに保存される)
        static DesignCheckInfo CreateFieldProblem(GoogleSheetsFieldProblem problem)
        {
            var column = $"'{problem.Table}.{problem.Column}'";
            if (problem.Kind == GoogleSheetsFieldProblemKind.ReadOnlyColumn)
            {
                var layout = string.IsNullOrEmpty(problem.Layout) ? string.Empty : $" '{problem.Layout}'";
                return new FieldDesignCheckInfo
                {
                    Code = DesignCheckCode.Create(typeof(GoogleSheetsDesignCheck), GoogleSheetsDesignCheck.ReadOnlyColumn),
                    Location = new FieldDesignDataLocation { Module = problem.Module, Field = problem.Field, Member = "DbColumn" },
                    Message = IsJapanese
                        ? $"Google スプレッドシートの列 {column} は読み取り専用 (数式のある列) ですが、フィールドが詳細のレイアウト{layout}で入力できます。" +
                          "追加では、入れた値が書かれずに保存が成功し、更新では、値を変えるとエラーになります。レイアウトで、このフィールドを表示だけ (IsViewOnly) にしてください。"
                        : $"The Google Sheets column {column} is read-only (it has formulas), but the field can be edited in the detail layout{layout}. " +
                          "On insert the entered value is not written and the save still succeeds; on update a changed value causes an error. Make the field view-only (IsViewOnly) in the layout.",
                };
            }
            var isText = problem.ColumnType == SheetsColumnType.String;
            return new FieldDesignCheckInfo
            {
                Code = DesignCheckCode.Create(typeof(GoogleSheetsDesignCheck), GoogleSheetsDesignCheck.TypeMismatch),
                Location = new FieldDesignDataLocation { Module = problem.Module, Field = problem.Field, Member = "DbColumn" },
                Message = IsJapanese
                    ? $"フィールドの種類 {problem.FieldType} が、Google スプレッドシートの列 {column} の型 {problem.ColumnType} に合いません。" +
                      (isText
                          ? "文字の列では、エラーにならずに、値が文字として読み書きされます (型の違う値が混ざった列・値の無い列は、文字の列になります)。"
                          : "この列には、このフィールドの値を保存できません。") +
                      "スプレッドシートの列の値と書式をそろえてメタ情報を更新するか、フィールドの種類を列の型に合わせてください。"
                    : $"The field type {problem.FieldType} does not match the type {problem.ColumnType} of the Google Sheets column {column}. " +
                      (isText
                          ? "On a String column, values are read and written as text without any error (a column with mixed value types or without values becomes a String column). "
                          : "Values of this field cannot be saved to this column. ") +
                      "Make the values and the format of the column consistent in the spreadsheet and update the Google Sheets metadata, or use a field type that matches the column.",
            };
        }

        //メタ情報の更新の後の知らせ (知らせる列が無ければ null): 前のメタ情報から型か読み取り専用が変わった列と、型を決められずに文字にした列 (型の混ざった列・値の無い列)。
        //列は、それぞれ 20 件まで並べる
        static string? CreateUpdateMessage(List<GoogleSheetsMetadataUpdateResult> results)
        {
            const int MaxLines = 20;
            var ja = IsJapanese;
            var changed = new List<string>();
            var notes = new List<string>();
            foreach (var result in results)
            {
                foreach (var change in result.ChangedColumns)
                {
                    var parts = new List<string>();
                    if (change.IsTypeChanged) parts.Add(ja ? $"型 {change.PreviousType} → {change.Type}" : $"type {change.PreviousType} -> {change.Type}");
                    if (change.IsReadOnlyChanged)
                        parts.Add(change.IsReadOnly
                            ? (ja ? "読み取り専用になった" : "became read-only")
                            : (ja ? "読み取り専用でなくなった" : "is no longer read-only"));
                    changed.Add($"  {result.DataSourceName} / {change.Table} / {change.Column}: {string.Join(ja ? "・" : ", ", parts)}");
                }
                foreach (var note in result.TypeNotes)
                {
                    var reason = note.Kind == GoogleSheetsTypeNoteKind.NoValues
                        ? (ja ? "値が無い" : "no values")
                        : (ja ? $"{note.MajorType} の値の列の {note.OddRow} 行目に、{note.OddType} の値がある" : $"a {note.OddType} value in row {note.OddRow} of a column of {note.MajorType} values");
                    notes.Add($"  {result.DataSourceName} / {note.Table} / {note.Column}: {reason}");
                }
            }
            if (changed.Count == 0 && notes.Count == 0) return null;

            static void Cut(List<string> lines, bool ja)
            {
                if (lines.Count <= MaxLines) return;
                var rest = lines.Count - MaxLines;
                lines.RemoveRange(MaxLines, rest);
                lines.Add(ja ? $"  (ほか {rest} 列)" : $"  (and {rest} more columns)");
            }
            Cut(changed, ja);
            Cut(notes, ja);

            var message = new List<string> { ja ? "Google スプレッドシートのメタ情報を更新しました。確かめてほしい列があります。" : "Google Sheets metadata has been updated. Please check the columns below." };
            if (changed.Count != 0)
            {
                message.Add(string.Empty);
                message.Add(ja ? "前のメタ情報から、型か読み取り専用が変わった列 (読み取り専用になった列は、どこかに数式があります):" : "Columns whose type or read-only state changed from the previous metadata (a column that became read-only has a formula somewhere):");
                message.AddRange(changed);
            }
            if (notes.Count != 0)
            {
                message.Add(string.Empty);
                message.Add(ja ? "型を決められずに、文字 (String) の列にした列:" : "Columns that became String because their type could not be decided:");
                message.AddRange(notes);
                message.Add(ja
                    ? "日付・数・真偽として使う列は、スプレッドシートを直して (混ざった値を直す・値を 1 つ入れる)、更新し直してください。文字の列として使う列は、メタ情報のファイルのその列に \"KeepType\": true を書くと、次から出ません。"
                    : "For a column used as a date, a number or a boolean, fix the spreadsheet (fix the mixed value, or enter one value) and update again. For a column used as text, write \"KeepType\": true to the column in the metadata file to stop this notice.");
            }
            message.Add(string.Empty);
            message.Add(ja ? "これらの列に結んだフィールドは、デザインチェックで確かめられます。" : "The design check reports the fields bound to these columns.");
            return string.Join("\n", message);
        }

        //データソースの設定を読む。Google スプレッドシートのデータソースでなければ null。接続文字列が誤っていれば null を返し、error に理由 (検証の文言。鍵は入らない)
        static GoogleSheetsConnectionSettings? ReadSettings(DataSource dataSource, out string? error)
        {
            error = null;
            try
            {
                var settings = GoogleSheetsConnectionSettings.FromDataSource(dataSource);
                //必須の項目・ID の形・鍵なども検証する (接続を作ると検証される)
                if (settings != null) GoogleSheetsConnection.FromDataSources([dataSource]);
                return settings;
            }
            catch (GoogleWorkspaceException e)
            {
                error = e.Message;
                return null;
            }
        }

        static DesignCheckInfo CreateSettingsError(string dataSourceName, string error)
            => new AppSettingsDesignCheckInfo
            {
                Message = IsJapanese
                    ? $"Google スプレッドシートのデータソース '{dataSourceName}' の接続文字列に誤りがあります: {error}"
                    : $"The connection string of the Google Sheets data source '{dataSourceName}' is invalid: {error}",
            };

        //接続文字列が誤っているデータソースは飛ばす (例外にするとプロジェクトを開いた時点でデザイナが止まる。誤りはデザインチェックとメタ情報の更新で伝える)
        static List<GoogleSheetsConnection> GetValidConnections(IEnumerable<DataSource> dataSources)
        {
            var list = new List<GoogleSheetsConnection>();
            foreach (var dataSource in dataSources)
            {
                if (ReadSettings(dataSource, out _) != null) list.AddRange(GoogleSheetsConnection.FromDataSources([dataSource]));
            }
            return list;
        }

        /// <summary>
        /// デザイナ用のコネクター (IDbAccessorFactory の実装で DbAccessor の Connectors に渡す)。Google スプレッドシートのデータソースごとに 1 つ。
        /// 例: <c>new DbAccessor(dataSources) { Connectors = GoogleWorkspaceDesignerInitializer.CreateConnectors(dataSources) }</c>。
        /// 表の定義はプロジェクトのメタ情報のファイル (サーバー専用ファイル) から読む。プロジェクトを開いていなければスプレッドシートの見出しとセルから作る。
        /// </summary>
        public static IDataSourceConnector[] CreateConnectors(IEnumerable<DataSource> dataSources)
        {
            var directory = GetProjectDirectory();
            var metadataFile = string.IsNullOrEmpty(directory) ? null : GoogleSheetsMetadataFile.FromProject(directory);
            return GetValidConnections(dataSources).Select(e => (IDataSourceConnector)new GoogleSheetsConnector(e, metadataFile)).ToArray();
        }

        static string? GetProjectDirectory()
        {
            if (_environment == null) return null;
            try
            {
                return _environment.CurrentFileDirectory;
            }
            catch (NullReferenceException)
            {
                //プロジェクトを開いていない
                return null;
            }
        }

        static async void UpdateMetadata(DesignerEnvironment environment)
        {
            try
            {
                var directory = GetProjectDirectory();
                if (string.IsNullOrEmpty(directory)) return;

                //データソースごとに、接続を作って更新する。途中のデータソースが失敗しても (接続文字列の誤りも)、残りを続け、
                //書き終えたファイルの分は、表の定義を読み直して、知らせを出す
                var results = new List<GoogleSheetsMetadataUpdateResult>();
                Exception? failure = null;
                var failed = new List<string>();
                var count = 0;
                //一覧は、始めたときの写しを回す (更新を待っている間に、設定の画面で一覧を変えられても、止まらない)
                foreach (var dataSource in environment.GetDesignerSettings().DataSources.ToList())
                {
                    try
                    {
                        foreach (var connection in GoogleSheetsConnection.FromDataSources([dataSource]))
                        {
                            count++;
                            results.Add(await GoogleSheetsMetadataFile.UpdateAsync(connection, directory));
                        }
                    }
                    catch (Exception e)
                    {
                        count++;
                        failure ??= e;
                        failed.Add(dataSource.Name);
                    }
                }
                if (count == 0)
                {
                    environment.ShowToast(IsJapanese ? "Google スプレッドシートのデータソースがありません。" : "There is no Google Sheets data source.", false);
                    return;
                }

                if (results.Count != 0) environment.RefreshDatabase();
                if (failure == null)
                    environment.ShowToast(IsJapanese ? "Google スプレッドシートのメタ情報を更新しました。" : "Google Sheets metadata has been updated.", true);
                //型か読み取り専用が変わった列と、型を決められずに文字にした列は、トーストでなく、閉じるまで残る窓で知らせる (知らないうちに、列の扱いが変わるため)
                if (CreateUpdateMessage(results) is { } message)
                    MessageWindow.Show(message, IsJapanese ? "メタ情報の更新" : "Metadata update");
                if (failure != null)
                {
                    //更新できなかったデータソースの名前を出す (失敗の文言に、名前が無いことがある)。エラーの文言は、最初の 1 件。
                    //書き終えたデータソースがあれば、それも伝える (知らせる列が無いと、エラーの窓だけになり、ファイルを書き換えたことが分からない)
                    var updatedNames = string.Join(", ", results.Select(e => e.DataSourceName));
                    var failedNames = string.Join(", ", failed);
                    var text = IsJapanese
                        ? (results.Count == 0 ? string.Empty : $"次のデータソースのメタ情報は更新しました: {updatedNames}\r\n\r\n") +
                            $"次のデータソースは更新できませんでした: {failedNames}\r\n\r\n{failure.Message}" +
                            (failed.Count < 2 ? string.Empty : "\r\n\r\n(エラーは、最初の 1 件だけを出しています。)")
                        : (results.Count == 0 ? string.Empty : $"The metadata of these data sources has been updated: {updatedNames}\r\n\r\n") +
                            $"These data sources could not be updated: {failedNames}\r\n\r\n{failure.Message}" +
                            (failed.Count < 2 ? string.Empty : "\r\n\r\n(Only the first error is shown.)");
                    MessageWindow.Show(text, IsJapanese ? "エラー" : "Error");
                }
            }
            catch (Exception e)
            {
                MessageWindow.Show(e.Message, IsJapanese ? "エラー" : "Error");
            }
        }
    }
}
