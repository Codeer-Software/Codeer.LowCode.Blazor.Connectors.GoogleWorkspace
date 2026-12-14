using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.DesignLogic;
using Codeer.LowCode.Blazor.DesignLogic.Check;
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
        /// </summary>
        public static void Setup(DesignerEnvironment designerEnvironment)
        {
            _environment = designerEnvironment;
            designerEnvironment.AddMainMenu(() => UpdateMetadata(designerEnvironment), "Tools",
                IsJapanese ? "Google スプレッドシートのメタ情報を更新" : "Update Google Sheets Metadata");
            designerEnvironment.AddCustomDesignCheckHandler(() => CheckMetadata(designerEnvironment));
        }

        //メタ情報が無い (表が 1 つも読めない) Google スプレッドシートのデータソースを使うモジュールがあれば、直し方を伝える
        //(本体のチェックは「テーブルが存在しません」とだけ言うので、何をすればよいかが分からない)
        static List<DesignCheckInfo> CheckMetadata(DesignerEnvironment environment)
        {
            var result = new List<DesignCheckInfo>();
            if (string.IsNullOrEmpty(GetProjectDirectory())) return result;
            var used = environment.GetDesignData().Modules.ToList().Select(e => e.DataSourceName).ToHashSet();
            foreach (var dataSource in environment.GetDesignerSettings().DataSources)
            {
                if (!used.Contains(dataSource.Name)) continue;
                var settings = ReadSettings(dataSource, out var error);
                if (error != null) { result.Add(CreateSettingsError(dataSource.Name, error)); continue; }
                if (settings == null || settings.Sheets.Count == 0) continue;
                if (0 < environment.GetDbInfo(dataSource.Name).Count) continue;
                result.Add(new AppSettingsDesignCheckInfo
                {
                    Message = IsJapanese
                        ? $"Google スプレッドシートのデータソース '{dataSource.Name}' のメタ情報がありません。メニューの Tools > Google スプレッドシートのメタ情報を更新 を実行してください。"
                        : $"There is no Google Sheets metadata for the data source '{dataSource.Name}'. Run Tools > Update Google Sheets Metadata.",
                });
            }
            return result;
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

                var connections = GoogleSheetsConnection.FromDataSources(environment.GetDesignerSettings().DataSources);
                if (connections.Count == 0)
                {
                    environment.ShowToast(IsJapanese ? "Google スプレッドシートのデータソースがありません。" : "There is no Google Sheets data source.", false);
                    return;
                }
                foreach (var connection in connections) await GoogleSheetsMetadataFile.UpdateAsync(connection, directory);

                environment.RefreshDatabase();
                environment.ShowToast(IsJapanese ? "Google スプレッドシートのメタ情報を更新しました。" : "Google Sheets metadata has been updated.", true);
            }
            catch (Exception e)
            {
                MessageWindow.Show(e.Message, "Error");
            }
        }
    }
}
