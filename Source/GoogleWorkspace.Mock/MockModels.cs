using System.Text.Json.Nodes;

namespace GoogleWorkspace.Mock
{
    /// <summary>
    /// セル 1 つ。Value は計算後の値 (string / decimal / bool。空は null)。Formula があれば数式のセル (値は Value)。Error があればエラーのセル (#DIV/0! など)。
    /// Format は数値の書式の種類 (DATE / DATE_TIME / TIME / NUMBER / CURRENCY / TEXT など。Sheets API の numberFormat.type)。
    /// 値が無く Format だけのセルは、書式だけのセル (値としては空。グリッドの読み出しで fields に書式があるときだけ返る)。
    /// Spill は、配列数式が流し込んだ値のセル (入力は無く、値だけがある。実物ではグリッドに userEnteredValue が無い)。起点は、同じ列の上にある、Formula に ARRAYFORMULA を含むセル。
    /// </summary>
    public sealed class MockCell
    {
        public object? Value { get; set; }
        public string? Formula { get; set; }
        public string? Error { get; set; }
        public string? Format { get; set; }
        public bool Spill { get; set; }

        /// <summary>配列数式の起点 (モックは、下の行の全部を流し込み先として扱う)。</summary>
        public bool IsArrayOrigin => Formula != null && Formula.Contains("ARRAYFORMULA", StringComparison.OrdinalIgnoreCase);

        public bool IsEmpty => Value == null && Formula == null && Error == null;

        public MockCell Clone() => (MockCell)MemberwiseClone();

        /// <summary>
        /// mock-data.json のセルの書き方: null・"" = 空 / 文字 / 数値 / 真偽 /
        /// {"value": 46376, "format": "DATE"} / {"formula": "=E2*2", "value": 30000} / {"error": "#DIV/0!"} / {"format": "DATE"} (書式だけのセル) /
        /// {"spill": 30000} (配列数式が流し込んだ値)。
        /// </summary>
        public static MockCell? FromJson(JsonNode? node)
        {
            switch (node)
            {
                case null:
                    return null;
                case JsonObject o:
                    {
                        var cell = new MockCell
                        {
                            Value = ToValue(o["spill"] ?? o["value"]),
                            Spill = o["spill"] != null,
                            Formula = o["formula"]?.GetValue<string>(),
                            Error = o["error"]?.GetValue<string>(),
                            Format = o["format"]?.GetValue<string>(),
                        };
                        return cell.IsEmpty && cell.Format == null ? null : cell;
                    }
                default:
                    {
                        var value = ToValue(node);
                        return value == null ? null : new MockCell { Value = value };
                    }
            }
        }

        /// <summary>JSON の値 → セルの値 (文字の "" は空)。</summary>
        public static object? ToValue(JsonNode? node)
        {
            if (node is not JsonValue v) return null;
            if (v.TryGetValue<string>(out var s)) return s.Length == 0 ? null : s;
            if (v.TryGetValue<bool>(out var b)) return b;
            if (v.TryGetValue<decimal>(out var d)) return d;
            if (v.TryGetValue<double>(out var f)) return (decimal)f;
            return null;
        }
    }

    /// <summary>タブ 1 つ。Rows[0] がシートの 1 行目。</summary>
    public sealed class MockSheet
    {
        public int SheetId { get; set; }
        public string Title { get; set; } = string.Empty;
        /// <summary>シートの行数 (gridProperties.rowCount)。行を足すと増え、消すと減る。</summary>
        public int RowCount { get; set; } = 1000;
        /// <summary>
        /// 固定した行の数 (gridProperties.frozenRowCount。0 なら応答に入らない)。
        /// 実物 (2026-12-23 の実測): 固定していない行を全部消す deleteDimension は 400 INVALID_ARGUMENT。
        /// </summary>
        public int FrozenRowCount { get; set; }
        public List<List<MockCell?>> Rows { get; set; } = new();
        /// <summary>
        /// 保護されていて、サービス アカウントが「編集できるユーザー」に入っていない列 (0 が A 列。列の全体)。
        /// 実物 (2026-12-21・22 の実測。REQ-01 の 38): その列のセルに書く要求は 400 INVALID_ARGUMENT。列を保護しているタブは、その列に値を書かなくても、
        /// 行の追加 (INSERT_ROWS) と行の削除も 400。保護していない列だけの更新・目印の付け外し・読み出しは通る。
        /// </summary>
        public List<int> ProtectedColumns { get; set; } = new();

        public MockCell? Cell(int row, int column)
            => 0 < row && row <= Rows.Count && 0 <= column && column < Rows[row - 1].Count ? Rows[row - 1][column] : null;

        public void SetCell(int row, int column, MockCell? cell)
        {
            while (Rows.Count < row) Rows.Add(new());
            var r = Rows[row - 1];
            while (r.Count <= column) r.Add(null);
            r[column] = cell;
            if (RowCount < Rows.Count) RowCount = Rows.Count;
        }

        public bool IsEmptyRow(int row) => row < 1 || Rows.Count < row || Rows[row - 1].All(e => e == null || e.IsEmpty);

        /// <summary>
        /// セルに値 ("" も含む) が書かれた後に呼ぶ。同じ列の上に配列数式の起点があれば、流し込みを邪魔されるので、起点を #REF! にして、流し込んだ値を消す。
        /// 実物 (2026-12-18 の実測): 流し込み先に RAW で値や "" を書くと、起点が errorValue REF (Array result was not expanded because it would overwrite data in ...) になり、列の値が全部消える。
        /// "" は、グリッドを読んでも見えない空の文字としてセルに残る。null (書かない) なら壊れない。
        /// </summary>
        public void BlockArrays(int row, int column)
        {
            for (var r = Math.Min(row - 1, Rows.Count); 1 <= r; r--)
            {
                var origin = Cell(r, column);
                if (origin == null || !origin.IsArrayOrigin) continue;
                origin.Error = "#REF!";
                origin.Value = null;
                for (var below = r + 1; below <= Rows.Count; below++)
                    if (Cell(below, column) is { Spill: true }) Rows[below - 1][column] = null;
                return;
            }
        }

        public MockSheet Clone() => new() { SheetId = SheetId, Title = Title, RowCount = RowCount, FrozenRowCount = FrozenRowCount, ProtectedColumns = ProtectedColumns.ToList(), Rows = Rows.Select(r => r.Select(c => c?.Clone()).ToList()).ToList() };
    }

    public sealed class MockSpreadsheet
    {
        public string SpreadsheetId { get; set; } = string.Empty;
        public List<MockSheet> Sheets { get; set; } = new();
        /// <summary>行に付いた Developer Metadata。写しには入れない。</summary>
        public List<MockDeveloperMetadata> DeveloperMetadata { get; } = new();

        public MockSpreadsheet Clone() => new() { SpreadsheetId = SpreadsheetId, Sheets = Sheets.Select(e => e.Clone()).ToList() };
    }

    /// <summary>
    /// 行に付いた Developer Metadata。行 (<see cref="MockSheet.Rows"/> の要素のリスト) そのものに結び付くので、行の並べ替え・挿入で一緒に動き、行を消すと消える。
    /// 実物でも、行の挿入・上の行の削除・並べ替え・切り取りと貼り付けで行と一緒に動き、行を消すと消えた (2026-12-17 の実測。REQ-01 の 28・69)。
    /// 実物の「別の行を上書きで貼り付けると、目印は動かず行の値だけが変わる」は、テストでセルを直接書き換えて作る。
    /// </summary>
    public sealed class MockDeveloperMetadata
    {
        public long MetadataId { get; init; }
        public string Key { get; init; } = string.Empty;
        public string Value { get; init; } = string.Empty;
        public string Visibility { get; init; } = "DOCUMENT";
        public MockSheet Sheet { get; init; } = null!;
        public List<MockCell?> Row { get; init; } = null!;

        /// <summary>今の行番号 (1 始まり)。行が消えていれば null。</summary>
        public int? RowNumber
        {
            get
            {
                for (var i = 0; i < Sheet.Rows.Count; i++) if (ReferenceEquals(Sheet.Rows[i], Row)) return i + 1;
                return null;
            }
        }
    }

    /// <summary>Chat の投稿 1 つ。</summary>
    public sealed class MockChatMessage
    {
        public string Name { get; set; } = string.Empty;
        public string Space { get; set; } = string.Empty;
        public string? ClientId { get; set; }
        public string? RequestId { get; set; }
        /// <summary>保存された本文 (Markdown として読まれた投稿は、1 つだけの改行が空白になっている)。</summary>
        public string Text { get; set; } = string.Empty;
        /// <summary>書式の種類 (MARKUP_SYNTAX_MARKDOWN / MARKUP_SYNTAX_CHAT)。</summary>
        public string MarkupSyntax { get; set; } = "MARKUP_SYNTAX_MARKDOWN";

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["name"] = Name, ["sender"] = new JsonObject { ["type"] = "BOT" }, ["text"] = Text, ["space"] = new JsonObject { ["name"] = Space } };
            if (ClientId != null) o["clientAssignedMessageId"] = ClientId;
            o["markupSyntax"] = MarkupSyntax;
            return o;
        }
    }

    /// <summary>モックが受けた要求 (確かめる道具)。Path は復号したパス・Query は復号した値 (同じ名前は最後のもの)。</summary>
    public sealed record MockRequest(string Method, string Path, Dictionary<string, string> Query, string Body);

    /// <summary>
    /// 仕込む失敗。Method (null は全部) と PathContains (復号したパスに含む文字。null は全部) に合う要求の、Skip 回の後の Count 回に起きる。
    /// Mode: Status = Status の応答を返す (処理しない) / DropBefore = 処理せずに接続を切る / DropAfter = 処理してから接続を切る (書いたのに応答が届かない)。
    /// </summary>
    public sealed class MockFault
    {
        public string? Method { get; set; }
        public string? PathContains { get; set; }
        public int Status { get; set; } = 503;
        public string Mode { get; set; } = "Status";
        public int Count { get; set; } = 1;
        public int Skip { get; set; }
        public int? RetryAfterSeconds { get; set; }
        /// <summary>応答のエラーの文言 (既定は "Injected fault")。</summary>
        public string? Message { get; set; }
    }
}
