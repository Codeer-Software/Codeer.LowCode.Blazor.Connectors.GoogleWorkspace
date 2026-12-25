using Codeer.LowCode.Blazor.SystemSettings;
using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>表 (タブ 1 つ) の結び付け。接続文字列の Sheets の 1 項目 (表名:sheetId[:キーの列の見出し])。</summary>
    public sealed class GoogleSheetBinding
    {
        /// <summary>タブの ID (スプレッドシートの URL の gid。整数。0 も有効)。タブの名前ではなくこれで選ぶ (名前は変えられるため)。</summary>
        public int SheetId { get; set; }

        /// <summary>キーの列の見出し。書いた表はこの列がキー (空・重複は読むたびにエラー)。null なら行番号の列 (__row) をキーにした読み取り専用の表。</summary>
        public string? KeyColumn { get; set; }
    }

    /// <summary>
    /// Google スプレッドシート 1 つへの接続の設定。データソース (DataSources) の ConnectionString に
    /// "Provider=GoogleSheets;SpreadsheetId=...;Sheets=Projects:101:ProjectId,Requests:102;ServiceAccountEmail=...;PrivateKey=..." の形で書く。
    /// </summary>
    public class GoogleSheetsConnectionSettings
    {
        /// <summary>ConnectionString の Provider の値。これがあるデータソースを Google スプレッドシートとして扱う。</summary>
        public const string ProviderName = "GoogleSheets";

        static readonly Regex AliasPattern = new("^[A-Za-z0-9_]{1,100}\\z", RegexOptions.CultureInvariant);
        //スプレッドシートの ID (URL の /d/ と /edit の間)。URL のパスに入れるので使える文字を絞る
        static readonly Regex SpreadsheetIdPattern = new("^[A-Za-z0-9_-]{1,200}\\z", RegexOptions.CultureInvariant);
        //文言に出してよいキーの名前 (知らないキーを伝えるとき)
        static readonly Regex ShowableKeyPattern = new("^[A-Za-z0-9_]{1,40}\\z", RegexOptions.CultureInvariant);

        static readonly HashSet<string> KnownKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            "Provider", nameof(SpreadsheetId), nameof(Sheets), nameof(ServiceAccountEmail), nameof(PrivateKey), nameof(ServiceAccountKeyFile),
            nameof(AllowWrite), nameof(HeaderRow), nameof(MaxRows), nameof(TimeoutSeconds), nameof(ApiUrl), nameof(TokenUrl),
        };

        /// <summary>データソース名 (モジュールの DataSourceName)。</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>スプレッドシートの ID (URL の https://docs.google.com/spreadsheets/d/&lt;ID&gt;/edit の部分)。</summary>
        public string SpreadsheetId { get; set; } = string.Empty;

        /// <summary>表名 (モジュールの DbTable に書く別名) → タブの ID とキーの列。ここに無いタブは触らない。</summary>
        public Dictionary<string, GoogleSheetBinding> Sheets { get; set; } = new(StringComparer.Ordinal);

        /// <summary>サービス アカウントのメールアドレス。<see cref="PrivateKey"/> と組で書く (<see cref="ServiceAccountKeyFile"/> とどちらか)。</summary>
        public string ServiceAccountEmail { get; set; } = string.Empty;

        /// <summary>サービス アカウントの秘密鍵 (PEM。改行は \n と書いてよい)。接続文字列ごと秘密として扱う。</summary>
        public string PrivateKey { get; set; } = string.Empty;

        /// <summary>サービス アカウントの JSON の鍵のファイルのパス (Google Cloud のコンソールで作るもの)。</summary>
        public string ServiceAccountKeyFile { get; set; } = string.Empty;

        /// <summary>書き込み (追加・更新・削除) を許すか。既定は false (読むだけ。トークンも読み取りのスコープで取る)。</summary>
        public bool AllowWrite { get; set; }

        /// <summary>見出しの行の番号 (1 始まり)。データはその次の行から。</summary>
        public int HeaderRow { get; set; } = 1;

        /// <summary>1 つの表から読むデータの行の上限。超えたらエラーにする (黙って切り捨てない)。</summary>
        public int MaxRows { get; set; } = 5000;

        /// <summary>1 回の要求のタイムアウト (秒)。</summary>
        public int TimeoutSeconds { get; set; } = 100;

        /// <summary>Sheets API の URL。既定は https://sheets.googleapis.com/ 。モックにつなぐときだけ変える (https のみ。http は localhost だけ)。</summary>
        public string ApiUrl { get; set; } = GoogleEndpoints.SheetsApi;

        /// <summary>トークンのエンドポイントの URL。既定は https://oauth2.googleapis.com/token 。モックにつなぐときだけ変える。</summary>
        public string TokenUrl { get; set; } = GoogleEndpoints.Token;

        /// <summary>読み取りのスコープ。</summary>
        internal const string ReadOnlyScope = "https://www.googleapis.com/auth/spreadsheets.readonly";
        /// <summary>読み書きのスコープ。</summary>
        internal const string ReadWriteScope = "https://www.googleapis.com/auth/spreadsheets";

        /// <summary>
        /// データソースが Google スプレッドシート用 (ConnectionString が Provider=GoogleSheets) なら設定を読む。違えば null。
        /// 書き方が誤っていれば GoogleWorkspaceException (設定の誤りを黙って既定値にしない。知らないキーも誤り)。
        /// </summary>
        public static GoogleSheetsConnectionSettings? FromDataSource(DataSource dataSource)
        {
            DbConnectionStringBuilder builder;
            try
            {
                builder = new DbConnectionStringBuilder { ConnectionString = dataSource.ConnectionString };
            }
            catch (ArgumentException)
            {
                return null;
            }
            if (!builder.TryGetValue("Provider", out var provider) ||
                !string.Equals(provider?.ToString(), ProviderName, StringComparison.OrdinalIgnoreCase)) return null;

            var owner = Owner(dataSource.Name);
            foreach (string key in builder.Keys)
            {
                if (!KnownKeys.Contains(key))
                    throw new GoogleWorkspaceException($"{owner}: {(ShowableKeyPattern.IsMatch(key) ? $"'{key}'" : "a key")} is not a setting of the Google Sheets connection string.");
            }

            string Get(string key) => builder.TryGetValue(key, out var v) ? v?.ToString()?.Trim() ?? string.Empty : string.Empty;
            int GetInt(string key, int defaultValue)
            {
                var text = Get(key);
                if (string.IsNullOrWhiteSpace(text)) return defaultValue;
                if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && 0 < v) return v;
                throw new GoogleWorkspaceException($"{owner}: {key} must be a positive integer.");
            }
            bool GetBool(string key)
            {
                var text = Get(key);
                if (string.IsNullOrWhiteSpace(text)) return false;
                if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase)) return true;
                if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase)) return false;
                throw new GoogleWorkspaceException($"{owner}: {key} must be true or false.");
            }
            string GetOr(string key, string defaultValue)
            {
                var text = Get(key);
                return string.IsNullOrWhiteSpace(text) ? defaultValue : text;
            }

            var defaults = new GoogleSheetsConnectionSettings();
            return new GoogleSheetsConnectionSettings
            {
                Name = dataSource.Name,
                SpreadsheetId = Get(nameof(SpreadsheetId)),
                Sheets = ParseSheets(dataSource.Name, Get(nameof(Sheets))),
                ServiceAccountEmail = Get(nameof(ServiceAccountEmail)),
                PrivateKey = Get(nameof(PrivateKey)),
                ServiceAccountKeyFile = Get(nameof(ServiceAccountKeyFile)),
                AllowWrite = GetBool(nameof(AllowWrite)),
                HeaderRow = GetInt(nameof(HeaderRow), defaults.HeaderRow),
                MaxRows = GetInt(nameof(MaxRows), defaults.MaxRows),
                TimeoutSeconds = GetInt(nameof(TimeoutSeconds), defaults.TimeoutSeconds),
                ApiUrl = GetOr(nameof(ApiUrl), defaults.ApiUrl),
                TokenUrl = GetOr(nameof(TokenUrl), defaults.TokenUrl),
            };
        }

        static string Owner(string name) => $"Google Sheets data source '{name}'";

        /// <summary>
        /// "表名:sheetId[:キーの列の見出し],..." を読む。表名は英数字と _、sheetId は 0 以上の整数、見出しは列名に使える文字。重複はエラー。
        /// 誤りの文言には、何番目の項目かだけを出す (接続文字列の区切りの誤りで、鍵などほかの項目の値が紛れ込むことがあるため)。
        /// </summary>
        internal static Dictionary<string, GoogleSheetBinding> ParseSheets(string dataSourceName, string text)
        {
            var sheets = new Dictionary<string, GoogleSheetBinding>(StringComparer.Ordinal);
            var number = 0;
            foreach (var part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                number++;
                var pair = part.Split(':');
                if (pair.Length is < 2 or > 3) throw InvalidSheets(dataSourceName, number);
                var alias = pair[0].Trim();
                if (!AliasPattern.IsMatch(alias)) throw InvalidSheets(dataSourceName, number);
                if (!int.TryParse(pair[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var sheetId)) throw InvalidSheets(dataSourceName, number);
                string? key = null;
                if (pair.Length == 3)
                {
                    key = pair[2].Trim();
                    if (SheetsTableDefinition.GetHeaderProblem(key) != null) throw InvalidSheets(dataSourceName, number);
                }
                if (sheets.ContainsKey(alias))
                    throw new GoogleWorkspaceException($"{Owner(dataSourceName)}: the table name '{alias}' appears more than once in Sheets.");
                if (sheets.Values.Any(e => e.SheetId == sheetId))
                    throw new GoogleWorkspaceException($"{Owner(dataSourceName)}: the sheet id {sheetId.ToString(CultureInfo.InvariantCulture)} appears more than once in Sheets.");
                sheets[alias] = new GoogleSheetBinding { SheetId = sheetId, KeyColumn = key };
            }
            return sheets;
        }

        static GoogleWorkspaceException InvalidSheets(string dataSourceName, int number)
            => new($"{Owner(dataSourceName)}: the entry {number.ToString(CultureInfo.InvariantCulture)} of Sheets is invalid. " +
                "Write 'TableName:SheetId' or 'TableName:SheetId:KeyColumnHeader' (letters, digits and _ for the name, the integer gid of the tab for the id) separated by commas.");

        //HttpClient のタイムアウトの上限 (int.MaxValue ミリ秒) に収まる秒数
        const int MaxTimeoutSeconds = int.MaxValue / 1000;

        internal GoogleServiceAccount CreateServiceAccount() => GoogleServiceAccount.Create(Owner(Name), ServiceAccountEmail, PrivateKey, ServiceAccountKeyFile);

        internal string Scope => AllowWrite ? ReadWriteScope : ReadOnlyScope;

        /// <summary>設定の全部を検証する (鍵も読んで確かめる。読んだ鍵は破棄する)。</summary>
        internal void Validate()
        {
            ValidateWithoutKey();
            CreateServiceAccount().Dispose();
        }

        /// <summary>鍵のほかを検証する (鍵のファイルを読まない)。鍵は、<see cref="CreateServiceAccount"/> が作るときに確かめる。</summary>
        internal void ValidateWithoutKey()
        {
            var owner = Owner(Name);
            if (!SpreadsheetIdPattern.IsMatch(SpreadsheetId ?? string.Empty))
                throw new GoogleWorkspaceException($"{owner}: {nameof(SpreadsheetId)} is required (the id in the URL of the spreadsheet: letters, digits, - and _).");
            //表が 1 つも無い設定 (Sheets を書いていない・「,,」) を通すと、メタ情報の更新が、前の定義を空の一覧で置き換える
            if (Sheets == null || Sheets.Count == 0)
                throw new GoogleWorkspaceException($"{owner}: {nameof(Sheets)} is required (at least one table: 'TableName:SheetId' or 'TableName:SheetId:KeyColumnHeader', separated by commas).");
            foreach (var (alias, binding) in Sheets)
            {
                if (!AliasPattern.IsMatch(alias) || binding == null || binding.SheetId < 0 || (binding.KeyColumn != null && SheetsTableDefinition.GetHeaderProblem(binding.KeyColumn) != null))
                    throw new GoogleWorkspaceException($"{owner}: the table '{(AliasPattern.IsMatch(alias) ? alias : "?")}' in Sheets is invalid.");
            }
            if (HeaderRow <= 0 || MaxRows <= 0 || TimeoutSeconds <= 0)
                throw new GoogleWorkspaceException($"{owner}: {nameof(HeaderRow)}, {nameof(MaxRows)} and {nameof(TimeoutSeconds)} must be positive.");
            if (MaxTimeoutSeconds < TimeoutSeconds) throw new GoogleWorkspaceException($"{owner}: {nameof(TimeoutSeconds)} must be {MaxTimeoutSeconds} or less.");
            //見出しの行と上限を足しても行番号 (int) に収まること
            if (int.MaxValue / 2 < HeaderRow || int.MaxValue / 2 < MaxRows)
                throw new GoogleWorkspaceException($"{owner}: {nameof(HeaderRow)} or {nameof(MaxRows)} is too large.");
            GoogleEndpoints.Validate(owner, nameof(ApiUrl), ApiUrl ?? string.Empty, true);
            GoogleEndpoints.Validate(owner, nameof(TokenUrl), TokenUrl ?? string.Empty, false);
        }

        //同じ接続先・同じ資格情報・同じ表なら同じ接続 (トークン・定義のキャッシュ) を使う。鍵は変えたら別の接続になるように、鍵の SHA-256 を含める
        internal string GetIdentityKey()
        {
            using var account = CreateServiceAccount();
            return GetIdentityKey(account);
        }

        /// <param name="account">この設定から作ったサービス アカウント (<see cref="CreateServiceAccount"/>)。</param>
        internal string GetIdentityKey(GoogleServiceAccount account)
            => string.Join("\n", Name, SpreadsheetId, account.IdentityKey,
                string.Join(",", Sheets.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key + ":" + e.Value.SheetId.ToString(CultureInfo.InvariantCulture) + ":" + e.Value.KeyColumn)),
                AllowWrite, HeaderRow, MaxRows, TimeoutSeconds, GoogleEndpoints.Validate(Name, nameof(ApiUrl), ApiUrl, true), TokenUrl);
    }
}
