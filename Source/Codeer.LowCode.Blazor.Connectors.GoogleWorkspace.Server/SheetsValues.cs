using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>値の変換 (本体のパラメータ・Sheets API のセルの値・突き合わせの文字)。</summary>
    static class SheetsValues
    {
        /// <summary>スプレッドシートの日付のシリアル値の起点 (0 = 1899-12-30)。</summary>
        internal static readonly DateTime SerialEpoch = new(1899, 12, 30, 0, 0, 0, DateTimeKind.Unspecified);

        //グリッドのセルのエラー (effectiveValue.errorValue.type) → 画面に出るエラーの文字
        static string ErrorText(string? type) => type switch
        {
            "NULL_VALUE" => "#NULL!",
            "DIVIDE_BY_ZERO" => "#DIV/0!",
            "VALUE" => "#VALUE!",
            "REF" => "#REF!",
            "NAME" => "#NAME?",
            "NUM" => "#NUM!",
            "N_A" => "#N/A",
            "LOADING" => "Loading...",
            _ => "#ERROR!",
        };

        static readonly Regex NumberText = new(@"^[+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?\z", RegexOptions.CultureInvariant);

        /// <summary>数値を decimal にする。decimal に入らない値 (桁あふれ・NaN・無限大) は GoogleWorkspaceException。</summary>
        internal static decimal ToDecimal(object value)
        {
            try
            {
                //文字は、条件の値の変換 (TryConvert) と同じ形だけを数として読む (Convert.ToDecimal は桁区切りを読むので、"1,5" が 15 になる)。真偽の値も数にしない
                if (value is string text)
                    return NumberText.IsMatch(text.Trim()) ? decimal.Parse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture) : throw new FormatException();
                if (value is bool) throw new InvalidCastException();
                return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is OverflowException or FormatException or InvalidCastException)
            {
                throw new GoogleWorkspaceException($"The value '{Shorten(Convert.ToString(value, CultureInfo.InvariantCulture))}' is not a number that can be handled.", GoogleWorkspaceErrorKind.InvalidRequest, e);
            }
        }

        /// <summary>
        /// JSON の数値 → decimal。有効桁を 15 桁に丸める (double から decimal への変換の丸め。書き込みの <see cref="ToStorableNumber"/> と同じ)。
        /// スプレッドシートの数値は倍精度で、計算の結果は 17 桁まで返る (実測: =0.1+0.2 は 0.30000000000000004、画面は 0.3)。
        /// 丸めないと、数式の列の値が画面と違う端数つきになり、一致の条件に合わない。大きい値・小さい値の指数表記 (1e+20) も読む。
        /// decimal に入らない大きさの値 (1e+300 など) は false。
        /// </summary>
        internal static bool TryGetNumber(JsonElement element, out decimal value)
        {
            value = 0;
            if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out var d) || double.IsNaN(d) || double.IsInfinity(d)) return false;
            try
            {
                value = (decimal)d;
                return true;
            }
            catch (OverflowException)
            {
                return false;
            }
        }

        /// <summary>数値の文字 (末尾の 0 を落とす: 1.0 と 1 を同じにする)。指数表記にならない。</summary>
        internal static string FormatNumber(decimal value) => (value / 1.000000000000000000000000000000000m).ToString(CultureInfo.InvariantCulture);

        /// <summary>突き合わせ・キーに使う値の文字 (数値は末尾の 0 を落とす)。</summary>
        internal static string KeyText(object value)
        {
            switch (value)
            {
                case decimal d:
                    return FormatNumber(d);
                case sbyte or byte or short or ushort or int or uint or long or ulong or float or double:
                    return KeyText(ToDecimal(value));
                case DateOnly date:
                    return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                case DateTime dateTime:
                    return dateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture);
                case DateTimeOffset offset:
                    return KeyText(offset.DateTime);
                case bool b:
                    return b ? "true" : "false";
                default:
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            }
        }

        static bool IsNumber(object value) => value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal;

        /// <summary>
        /// 本体のパラメータの値を列の型の比較用の値にする (数値 = decimal・日付 = その日の 0 時の DateTime・日時 = DateTime (Unspecified)・真偽 = bool・文字 = string)。
        /// 列の型で表せない値 (数値の列に数値でない文字など) は false。日時は時差の換算をしない (Local・Utc も壁時計の時刻のまま)。
        /// </summary>
        internal static bool TryConvert(SheetsColumnType type, object value, out object converted)
        {
            converted = value;
            switch (type)
            {
                case SheetsColumnType.Number:
                    if (IsNumber(value))
                    {
                        try { converted = ToDecimal(value); return true; }
                        catch (GoogleWorkspaceException) { return false; }
                    }
                    if (value is string text && NumberText.IsMatch(text.Trim()) && decimal.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    {
                        converted = number;
                        return true;
                    }
                    return false;
                case SheetsColumnType.Date:
                    switch (value)
                    {
                        case DateOnly date: converted = date.ToDateTime(TimeOnly.MinValue); return true;
                        case DateTime dateTime: converted = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified); return true;
                        case DateTimeOffset offset: converted = offset.DateTime; return true;
                        case string s when DateOnly.TryParseExact(s.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d): converted = d.ToDateTime(TimeOnly.MinValue); return true;
                    }
                    return false;
                case SheetsColumnType.DateTime:
                    switch (value)
                    {
                        case DateTime dateTime: converted = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified); return true;
                        case DateOnly date: converted = date.ToDateTime(TimeOnly.MinValue); return true;
                        case DateTimeOffset offset: converted = offset.DateTime; return true;
                        //Z や時差の付いた文字も、書かれた時刻のまま読む (DateTime.TryParse は、サーバーの時刻帯の時刻に換算する)
                        case string s when DateTimeOffset.TryParse(s.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed):
                            converted = DateTime.SpecifyKind(parsed.DateTime, DateTimeKind.Unspecified);
                            return true;
                    }
                    return false;
                case SheetsColumnType.Bool:
                    switch (value)
                    {
                        case bool b: converted = b; return true;
                        case string s when bool.TryParse(s.Trim(), out var parsed): converted = parsed; return true;
                    }
                    return false;
                default:
                    converted = value switch
                    {
                        bool b => b ? "true" : "false",
                        _ when IsNumber(value) => FormatNumber(ToDecimal(value)),
                        DateOnly or DateTime or DateTimeOffset => KeyText(value),
                        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
                    };
                    return true;
            }
        }

        /// <summary>
        /// 比較用の値 (<see cref="TryConvert"/>) → セルに書いて読み直したときの値。日付の列は時刻を落とし、日時の列はミリ秒までにする。ほかの型はそのまま。
        /// </summary>
        internal static object ToStored(SheetsColumnType type, object converted)
        {
            //数値は、末尾の 0 を落とす (読み出しで返る値と同じ形。1.00 を渡された追加が、キーを 1.00 で返さない)
            if (converted is decimal number) return number / 1.000000000000000000000000000000000m;
            if (converted is not DateTime dateTime) return converted;
            return type switch
            {
                SheetsColumnType.Date => dateTime.Date,
                SheetsColumnType.DateTime => new DateTime(dateTime.Ticks - dateTime.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Unspecified),
                _ => converted,
            };
        }

        /// <summary>
        /// 結合の相手の列の型の値にする (<see cref="TryConvert"/>)。文字にして比べる結合 (asText) では、文字を数にしたときに形が変わる値 ("01" → 1) は結ばない。
        /// </summary>
        internal static bool TryConvertJoinKey(SheetsColumnType type, object value, bool asText, out object converted)
        {
            if (!TryConvert(type, value, out converted)) return false;
            return !asText || type != SheetsColumnType.Number || value is not string text || FormatNumber((decimal)converted) == text;
        }

        /// <summary>読んだ値を比較用の値にする (日付は DateTime)。</summary>
        internal static object? ToComparable(object? value) => value is DateOnly date ? date.ToDateTime(TimeOnly.MinValue) : value;

        /// <summary>比較用の値どうしの比較 (数値は数値・日時は日時・文字は序数・真偽は false &lt; true)。</summary>
        internal static int Compare(object a, object b)
        {
            a = ToComparable(a)!;
            b = ToComparable(b)!;
            if (a is decimal da && b is decimal db) return da.CompareTo(db);
            if (a is string sa && b is string sb) return string.CompareOrdinal(sa, sb);
            if (a is DateTime ta && b is DateTime tb) return ta.Ticks.CompareTo(tb.Ticks);
            if (a.GetType() == b.GetType() && a is IComparable comparable) return comparable.CompareTo(b);
            return string.CompareOrdinal(KeyText(a), KeyText(b));
        }

        // ---------------------------------------------------------------- セルの値

        /// <summary>シリアル値 → 日時 (1899-12-30 起点の日数。ミリ秒で丸める)。表せない値は null。</summary>
        internal static DateTime? FromSerial(decimal serial)
        {
            //0001-01-01 から 9999-12-31 まで
            if (serial < -693593m || 2958466m <= serial) return null;
            var milliseconds = decimal.Round(serial * 86400000m, 0, MidpointRounding.AwayFromZero);
            //丸めて 10000-01-01 になる値 (9999-12-31 の最後の 0.5 ミリ秒) も、表せない
            if (2958466m * 86400000m <= milliseconds) return null;
            return SerialEpoch.AddMilliseconds((double)milliseconds);
        }

        /// <summary>日時 → シリアル値 (1899-12-30 起点の日数)。</summary>
        internal static decimal ToSerial(DateTime value)
            => (decimal)(DateTime.SpecifyKind(value, DateTimeKind.Unspecified) - SerialEpoch).Ticks / TimeSpan.TicksPerDay;

        /// <summary>グリッドのセルがエラー (effectiveValue.errorValue) なら、画面に出るエラーの文字。エラーでなければ null。</summary>
        internal static string? ErrorTextOf(JsonElement cell)
        {
            if (cell.ValueKind != JsonValueKind.Object || !cell.TryGetProperty("effectiveValue", out var value) || value.ValueKind != JsonValueKind.Object) return null;
            if (!value.TryGetProperty("errorValue", out var error)) return null;
            return ErrorText(error.ValueKind == JsonValueKind.Object && error.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null);
        }

        /// <summary>
        /// グリッドのセル (spreadsheets.get の CellData) → 列の型の .NET の値。effectiveValue が無い・"" は null。
        /// エラーのセル (effectiveValue.errorValue) は、どの行のどの列かを示して GoogleWorkspaceException。エラーの文字と同じ文字を入力したセルは文字のまま。
        /// </summary>
        internal static object? FromCell(string table, SheetsColumnDefinition column, int rowNumber, JsonElement cell)
        {
            if (cell.ValueKind != JsonValueKind.Object || !cell.TryGetProperty("effectiveValue", out var value) || value.ValueKind != JsonValueKind.Object) return null;
            if (ErrorTextOf(cell) is { } errorText)
            {
                throw new GoogleWorkspaceException($"Google Sheets: the cell of row {Row(rowNumber)}, column '{column.Name}' of table '{table}' is an error ({errorText}). Fix the cell in the spreadsheet.",
                    GoogleWorkspaceErrorKind.InvalidRequest);
            }
            foreach (var name in new[] { "numberValue", "stringValue", "boolValue" })
            {
                if (value.TryGetProperty(name, out var primitive)) return FromValue(table, column, rowNumber, primitive);
            }
            return null;
        }

        /// <summary>グリッドのセルに値 (エラーを含む) があるか。</summary>
        internal static bool HasValue(JsonElement cell)
        {
            if (cell.ValueKind != JsonValueKind.Object || !cell.TryGetProperty("effectiveValue", out var value) || value.ValueKind != JsonValueKind.Object) return false;
            if (value.TryGetProperty("stringValue", out var s)) return IsNotEmptyText(s);
            return value.TryGetProperty("numberValue", out _) || value.TryGetProperty("boolValue", out _) || value.TryGetProperty("errorValue", out _);
        }

        /// <summary>JSON の値が、空でない文字か (文字に直さずに見る。"" の元の文字は 2 文字)。</summary>
        internal static bool IsNotEmptyText(JsonElement element) => element.ValueKind == JsonValueKind.String && 2 < element.GetRawText().Length;

        /// <summary>
        /// JSON の文字。.NET が文字に直せない値 (片割れのサロゲートのエスケープ "\ud83d"。GetString が InvalidOperationException を投げる) は null。
        /// スプレッドシートの文字の関数は UTF-16 の単位で数えるので、絵文字を途中で切る数式 (LEFT・MID) の結果は、片割れになる。
        /// </summary>
        internal static string? TryGetText(JsonElement element)
        {
            try
            {
                return element.GetString();
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>グリッドのセルが FALSE (オフのチェックボックス) か。</summary>
        internal static bool IsFalse(JsonElement cell)
            => cell.ValueKind == JsonValueKind.Object && cell.TryGetProperty("effectiveValue", out var value) && value.ValueKind == JsonValueKind.Object &&
                value.TryGetProperty("boolValue", out var b) && b.ValueKind == JsonValueKind.False;

        /// <summary>
        /// 値 (JSON の数値・文字・真偽。values API の UNFORMATTED_VALUE・SERIAL_NUMBER と、グリッドの effectiveValue の中身) → 列の型の .NET の値。値が無い・"" は null。
        /// 文字 = 文字のまま (数値は数値の文字・真偽は true / false) / 数値 = JSON の数値 / 日付 = 整数のシリアル値 / 日時 = シリアル値 / 真偽 = JSON の真偽。
        /// 型に合わない値は、どの行のどの列かを示して GoogleWorkspaceException (別の値にしない)。
        /// </summary>
        internal static object? FromValue(string table, SheetsColumnDefinition column, int rowNumber, JsonElement element)
        {
            if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
            string? text = null;
            if (element.ValueKind == JsonValueKind.String)
            {
                //文字に直せない値は、行と列を示して断る (.NET の例外のまま出すと、どのセルかが分からない)
                text = TryGetText(element) ?? throw new GoogleWorkspaceException($"Google Sheets: the cell of row {Row(rowNumber)}, column '{column.Name}' of table '{table}' has text that cannot be read " +
                    "(half of a surrogate pair, such as an emoji cut in the middle by LEFT or MID). Fix the cell in the spreadsheet.", GoogleWorkspaceErrorKind.InvalidRequest);
                if (text.Length == 0) return null;
            }
            switch (column.Type)
            {
                case SheetsColumnType.String:
                    if (text != null) return text;
                    if (TryGetNumber(element, out var n)) return FormatNumber(n);
                    if (element.ValueKind is JsonValueKind.True or JsonValueKind.False) return element.GetBoolean() ? "true" : "false";
                    break;
                case SheetsColumnType.Number:
                    if (TryGetNumber(element, out var d)) return d;
                    break;
                case SheetsColumnType.Date:
                    if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out var day) && day == decimal.Truncate(day) && FromSerial(day) is { } date)
                        return DateOnly.FromDateTime(date);
                    break;
                case SheetsColumnType.DateTime:
                    if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out var serial) && FromSerial(serial) is { } dateTime) return dateTime;
                    break;
                case SheetsColumnType.Bool:
                    if (element.ValueKind is JsonValueKind.True or JsonValueKind.False) return element.GetBoolean();
                    break;
            }
            //数値なのに読めないのは、decimal に入らない大きさ (TryGetNumber)。「数値でない」と言うと、型の誤りに見える
            if (column.Type is SheetsColumnType.Number or SheetsColumnType.String && element.ValueKind == JsonValueKind.Number)
            {
                throw new GoogleWorkspaceException($"Google Sheets: the cell of row {Row(rowNumber)}, column '{column.Name}' of table '{table}' is a number too large to be read ('{Shorten(element.GetRawText())}'). " +
                    "The connector reads numbers up to about 7.9e+28. Fix the cell in the spreadsheet.", GoogleWorkspaceErrorKind.InvalidRequest);
            }
            var expected = column.Type switch
            {
                SheetsColumnType.Number => "a number",
                SheetsColumnType.Date => "a date (a whole serial number)",
                SheetsColumnType.DateTime => "a date and time",
                SheetsColumnType.Bool => "TRUE or FALSE",
                _ => "text",
            };
            throw new GoogleWorkspaceException($"Google Sheets: the cell of row {Row(rowNumber)}, column '{column.Name}' of table '{table}' is not {expected} ('{Shorten(text ?? element.GetRawText())}'). " +
                "Fix the cell, or change the type of the column in the Google Sheets metadata file.", GoogleWorkspaceErrorKind.InvalidRequest);
        }

        /// <summary>
        /// 書く値 → セルに書く JSON (RAW で書く)。null は "" (セルを空にする)。日付・日時はシリアル値の数値。
        /// 数値はスプレッドシートが持てる値 (倍精度) で往復して変わらないものだけ。列の型で表せない値は GoogleWorkspaceException。
        /// </summary>
        internal static JsonNode ToCell(string table, SheetsColumnDefinition column, object? value)
        {
            if (value == null || value is DBNull) return JsonValue.Create(string.Empty)!;
            if (!TryConvert(column.Type, value, out var converted))
                throw new GoogleWorkspaceException($"The value '{Shorten(Convert.ToString(value, CultureInfo.InvariantCulture))}' cannot be written to column '{column.Name}' of table '{table}' ({column.Type}).",
                    GoogleWorkspaceErrorKind.InvalidRequest);
            switch (column.Type)
            {
                case SheetsColumnType.Number:
                    return JsonValue.Create(ToStorableNumber(table, column, (decimal)converted))!;
                case SheetsColumnType.Date:
                case SheetsColumnType.DateTime:
                    return JsonValue.Create(ToSerial((DateTime)ToStored(column.Type, converted)))!;
                case SheetsColumnType.Bool:
                    return JsonValue.Create((bool)converted)!;
                default:
                    return JsonValue.Create((string)converted)!;
            }
        }

        //スプレッドシートの数値は倍精度。往復して変わる値 (有効桁が 15 桁を超えるなど) は書かない (黙って丸めない)
        static decimal ToStorableNumber(string table, SheetsColumnDefinition column, decimal value)
        {
            if (!IsStorable(value))
                throw new GoogleWorkspaceException($"The number '{FormatNumber(value)}' cannot be stored exactly in column '{column.Name}' of table '{table}' (a spreadsheet keeps about 15 significant digits).",
                    GoogleWorkspaceErrorKind.InvalidRequest);
            return value;
        }

        static bool IsStorable(decimal value)
        {
            try
            {
                return (decimal)(double)value == value;
            }
            catch (OverflowException)
            {
                //decimal の上限の近くは、倍精度に丸めると decimal に入らない値になる
                return false;
            }
        }

        static string Row(int rowNumber) => rowNumber.ToString(CultureInfo.InvariantCulture);

        internal static string Shorten(string? text)
        {
            text ??= string.Empty;
            return text.Length <= 100 ? text : text[..100] + "...";
        }
    }
}
