using GoogleWorkspace.Mock;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>
    /// モックの応答の形が、実物の Google で見た形 (2026-12-17・18 の実測。Docs/Details/TestResults.md) と同じこと。
    /// コネクターを通さずに、モックに要求を直接渡して応答の JSON を見る (モックが実物から離れたら、ここで気づく)。
    /// ID・値は作り物。実測した範囲だけを確かめる。エラーとトークンの口は、モックが実物と同じ所だけを入れてある
    /// (違うと分かっている所は Docs/GoogleWorkspaceMock.md の「実物との違い」。5xx は実物で見ていないので入れない)。
    /// </summary>
    public class MockShapeTest
    {
        const string Book = "shape-book";
        const string Root = "/v4/spreadsheets/" + Book;

        //Zero: タブの ID が 0。値の無いセル・0・false・エラー・計算の結果が空の数式・書式だけのセルを持つ
        //Lab: 目印を付けて書く行 (数式と書式のあるセル) / Tab 1: 引用符の要る名前 / Add・Gap・Half: 追記の位置 / Err: 打ったエラーの文字 (数式でないエラーの値)
        //Above・Side・Edge・Head: 見出しの上に行があるタブへの追記 (範囲の行が空・範囲の外の列だけに値・範囲の中の端の列だけに値・題と空の行)
        const string Data = """
            {
              "spreadsheets": [
                {
                  "spreadsheetId": "shape-book",
                  "sheets": [
                    {
                      "sheetId": 0, "title": "Zero",
                      "rows": [
                        [ "Key", "Num", "Flag", "Calc", "Date" ],
                        [ "k1", 0, false, { "formula": "=NA()", "error": "#N/A" }, { "value": 46376, "format": "DATE" } ],
                        [],
                        [ "k2", null, true, { "formula": "=\"\"" }, { "format": "DATE" } ],
                        [ "k3", 5, null, { "formula": "=1/0", "error": "#DIV/0!" } ],
                        [ null, null, null, null, { "format": "DATE" } ],
                        [ null, null, null, null, { "format": "DATE" } ]
                      ]
                    },
                    {
                      "sheetId": 7, "title": "Lab",
                      "rows": [
                        [ "Key", "B", "C", "D", "E" ],
                        [ "k1", "b0", { "formula": "=B2", "value": "b0" }, { "value": 1, "format": "NUMBER" }, { "formula": "=D2*2", "value": 2 } ]
                      ]
                    },
                    { "sheetId": 8, "title": "Tab 1", "rows": [ [ "Key" ], [ "k1" ] ] },
                    {
                      "sheetId": 9, "title": "Add",
                      "rows": [ [ "Key", "B", "C", "D", "E", "F" ], [ "a1", "b", 1, 2, 3, 4 ], [ "a2", "b", 1, 2, 3, 4 ] ]
                    },
                    {
                      "sheetId": 10, "title": "Gap",
                      "rows": [ [ "Key", "B", "C", "D", "E", "F" ], [ "g1", "b", 1, 2, 3, 4 ], [], [ "far", "b", 1, 2, 3, 4 ] ]
                    },
                    {
                      "sheetId": 13, "title": "Pre",
                      "rows": [ [ "Key", "Amount", "Done", "Tax" ], [ "k1", 200, false, { "formula": "=B2*0.1", "value": 20 } ],
                        [ null, null, false ], [ null, null, null, { "formula": "=B4*0.1", "value": 0 } ], [ null, null, null, { "spill": 0 } ] ]
                    },
                    {
                      "sheetId": 14, "title": "Last", "rowCount": 2, "frozenRowCount": 1,
                      "rows": [ [ "Key", "B" ], [ "l1", 1 ] ]
                    },
                    {
                      "sheetId": 11, "title": "Half",
                      "rows": [ [ "Key", "B", "C", "D", "E", "F" ], [ "h1", "b", 1, 2, 3, 4 ], [ null, "b" ] ]
                    },
                    {
                      "sheetId": 12, "title": "Arr",
                      "rows": [ [ "Key", "Num", "Twice" ], [ "r1", 1, { "formula": "=ARRAYFORMULA(IF(A2:A=\"\",,B2:B*2))", "value": 2 } ], [ "r2", 2, { "spill": 4 } ] ]
                    },
                    {
                      "sheetId": 15, "title": "Err",
                      "rows": [ [ "Key", "Typed" ], [ "e1", { "error": "#N/A" } ], [ "e2", { "error": "#DIV/0!" } ] ]
                    },
                    { "sheetId": 16, "title": "Above", "rows": [ [], [ "Key", "B" ], [ "a1", "b" ] ] },
                    { "sheetId": 17, "title": "Side", "rows": [ [ null, null, null, null, null, null, null, "x" ], [ "Key", "B" ], [ "s1", "b" ] ] },
                    { "sheetId": 18, "title": "Edge", "rows": [ [ null, null, "x" ], [ "Key", "B" ], [ "e1", "b" ] ] },
                    { "sheetId": 19, "title": "Head", "rows": [ [ "title" ], [], [ "Key", "B" ], [ "t1", "b" ] ] }
                  ]
                }
              ],
              "chat": {
                "directMessages": { "users/100000000000000000001": "spaces/shape-dm" }, "spaces": [ "spaces/shape-team" ],
                "users": { "users/100000000000000000001": "利用者 A" },
                "spaceDetails": { "spaces/shape-team": { "displayName": "連絡", "members": [ "users/100000000000000000001" ] } }
              }
            }
            """;

        MockGoogleWorkspace _mock = null!;
        string _token = null!;
        string _chatToken = null!;
        int _status;

        [SetUp]
        public void SetUp()
        {
            //鍵を登録しないモックは、JWT の署名を見ない (形だけ確かめる)
            _mock = new MockGoogleWorkspace((JsonObject)JsonNode.Parse(Data)!);
            static string Part(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string Token(string scope)
            {
                var jwt = Part("{\"alg\":\"RS256\",\"typ\":\"JWT\"}") + "." +
                    Part("{\"iss\":\"shape@mock-project.iam.gserviceaccount.com\",\"scope\":\"" + scope + "\",\"aud\":\"http://localhost/token\",\"iat\":" + now + ",\"exp\":" + (now + 3600) + "}") + ".c2ln";
                var form = "grant_type=" + Uri.EscapeDataString("urn:ietf:params:oauth:grant-type:jwt-bearer") + "&assertion=" + jwt;
                var (response, _) = _mock.Handle("POST", "/token", "/token", new(), new(), form, null);
                return response.Body!["access_token"]!.GetValue<string>();
            }
            _token = Token(MockGoogleWorkspace.ReadWriteScope);
            _chatToken = Token(MockGoogleWorkspace.ChatBotScope);
        }

        static string Text(JsonNode? node) => node == null ? "null" : node.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

        JsonNode? Send(string method, string rawPath, JsonNode? body = null, params (string Key, string Value)[] query)
        {
            var (response, _) = _mock.Handle(method, rawPath, Uri.UnescapeDataString(rawPath), query.ToDictionary(e => e.Key, e => e.Value),
                query.Where(e => e.Key == "ranges").Select(e => e.Value).ToList(), body?.ToJsonString() ?? string.Empty, "Bearer " + _token);
            _status = response.Status;
            return response.Body;
        }

        JsonNode Grid(string range, string cellFields)
            => Send("GET", Root, null, ("ranges", range), ("fields", "sheets(properties(sheetId,title),data(startRow,startColumn,rowData(" + cellFields + ")))"))!["sheets"]![0]!;

        //行に目印を付けて metadataId と応答を返す (row は 1 始まり)
        (long Id, JsonNode Response) Mark(int sheetId, int row, int rows = 1)
        {
            var response = Send("POST", Root + ":batchUpdate", JsonNode.Parse("{\"requests\":[{\"createDeveloperMetadata\":{\"developerMetadata\":{\"metadataKey\":\"codeer.lowcode.row\",\"metadataValue\":\"v1\"," +
                "\"location\":{\"dimensionRange\":{\"sheetId\":" + sheetId + ",\"dimension\":\"ROWS\",\"startIndex\":" + (row - 1) + ",\"endIndex\":" + (row - 1 + rows) + "}},\"visibility\":\"PROJECT\"}}}]}"))!;
            return (_status == 200 ? response["replies"]![0]!["createDeveloperMetadata"]!["developerMetadata"]!["metadataId"]!.GetValue<long>() : 0, response);
        }

        static JsonNode Lookup(long id) => JsonNode.Parse("{\"developerMetadataLookup\":{\"metadataId\":" + id + "}}")!;

        JsonNode? ReadMarked(long id)
            => Send("POST", Root + "/values:batchGetByDataFilter", new JsonObject { ["dataFilters"] = new JsonArray(Lookup(id)), ["majorDimension"] = "ROWS", ["valueRenderOption"] = "FORMULA" });

        JsonNode? WriteMarked(long id, string row, string? responseRender = null)
        {
            var body = new JsonObject
            {
                ["valueInputOption"] = "RAW",
                ["data"] = new JsonArray(new JsonObject { ["dataFilter"] = Lookup(id), ["majorDimension"] = "ROWS", ["values"] = new JsonArray(JsonNode.Parse(row)) }),
            };
            if (responseRender != null)
            {
                body["includeValuesInResponse"] = true;
                body["responseValueRenderOption"] = responseRender;
            }
            return Send("POST", Root + "/values:batchUpdateByDataFilter", body);
        }

        JsonNode? Append(string title, string row)
        {
            var range = "'" + title + "'!A1:F1";
            return Send("POST", Root + "/values/" + Uri.EscapeDataString(range) + ":append",
                new JsonObject { ["range"] = range, ["majorDimension"] = "ROWS", ["values"] = new JsonArray(JsonNode.Parse(row)) },
                ("valueInputOption", "RAW"), ("insertDataOption", "INSERT_ROWS"));
        }

        List<object?> Keys(int sheetId) => _mock.GetSheet(Book, sheetId).Rows.Select(r => r.ElementAtOrDefault(0)?.Value).ToList();

        JsonNode? Chat(string method, string path, JsonNode? body = null, params (string Key, string Value)[] query)
        {
            var (response, _) = _mock.Handle(method, path, path, query.ToDictionary(e => e.Key, e => e.Value), new(), body?.ToJsonString() ?? string.Empty, "Bearer " + _chatToken);
            _status = response.Status;
            return response.Body;
        }

        JsonNode? Post(string space, string text, string requestId, string? messageId = null, string? markupSyntax = null)
        {
            var body = new JsonObject { ["text"] = text };
            if (markupSyntax != null) body["markupSyntax"] = markupSyntax;
            var query = new List<(string, string)> { ("requestId", requestId) };
            if (messageId != null) query.Add(("messageId", messageId));
            return Chat("POST", "/v1/" + space + "/messages", body, query.ToArray());
        }

        [Test]
        public void タブの一覧はタブのIDと並びの番号が0でも入る()
        {
            //REQ-01 の 1・2
            var sheets = Send("GET", Root, null, ("fields", "sheets.properties(sheetId,title,sheetType,gridProperties(rowCount))"))!["sheets"]!.AsArray();

            Assert.That(Text(sheets[0]!["properties"]), Is.EqualTo("{\"sheetId\":0,\"title\":\"Zero\",\"index\":0,\"sheetType\":\"GRID\",\"gridProperties\":{\"rowCount\":1000,\"columnCount\":26}}"));
            Assert.That(Text(sheets[1]!["properties"]), Does.StartWith("{\"sheetId\":7,\"title\":\"Lab\",\"index\":1,"));
        }

        [Test]
        public void グリッドは始まりの0を省きタブのIDの0は入れる()
        {
            //REQ-01 の 2・61
            var whole = Grid("'Zero'!1:1000", "values(effectiveValue)");
            Assert.That(Text(whole["properties"]), Is.EqualTo("{\"sheetId\":0,\"title\":\"Zero\"}"));
            var data = whole["data"]![0]!.AsObject();
            Assert.That(data.ContainsKey("startRow"), Is.False);
            Assert.That(data.ContainsKey("startColumn"), Is.False);

            var part = Grid("'Zero'!B2:C3", "values(effectiveValue)")["data"]![0]!;
            Assert.That(part["startRow"]!.GetValue<int>(), Is.EqualTo(1));
            Assert.That(part["startColumn"]!.GetValue<int>(), Is.EqualTo(1));
        }

        [Test]
        public void グリッドの値は0とfalseが入り空の行は中身が無く末尾の空は省かれる()
        {
            //REQ-01 の 61〜63。fields が値だけなら、書式だけのセルは空のセルと同じ
            var rows = Grid("'Zero'!1:1000", "values(effectiveValue)")["data"]![0]!["rowData"]!.AsArray();

            //タブの末尾の空の行 (書式だけの 6・7 行目) は無い
            Assert.That(rows, Has.Count.EqualTo(5));
            //0・false は入る。エラーの N_A は message が無い
            Assert.That(Text(rows[1]), Is.EqualTo("{\"values\":[{\"effectiveValue\":{\"stringValue\":\"k1\"}},{\"effectiveValue\":{\"numberValue\":0}},{\"effectiveValue\":{\"boolValue\":false}}," +
                "{\"effectiveValue\":{\"errorValue\":{\"type\":\"N_A\"}}},{\"effectiveValue\":{\"numberValue\":46376}}]}"));
            //全部が空の行は {}
            Assert.That(Text(rows[2]), Is.EqualTo("{}"));
            //途中の空のセルは {}・行の末尾の空のセル (計算の結果が空の数式 ="" と、書式だけのセル) は無い
            Assert.That(Text(rows[3]), Is.EqualTo("{\"values\":[{\"effectiveValue\":{\"stringValue\":\"k2\"}},{},{\"effectiveValue\":{\"boolValue\":true}}]}"));
            //ほかのエラーは message がある
            Assert.That(rows[4]!["values"]![3]!["effectiveValue"]!["errorValue"]!["type"]!.GetValue<string>(), Is.EqualTo("DIVIDE_BY_ZERO"));
            Assert.That(rows[4]!["values"]![3]!["effectiveValue"]!["errorValue"]!["message"], Is.Not.Null);
        }

        [Test]
        public void 打ったエラーの文字は入力も実効値もエラーの値でmessageが無い()
        {
            //REQ-01 の 62 (書式が自動のセルに画面で打った・USER_ENTERED で書いたエラーの文字)。数式は無いが、入力 (userEnteredValue) はある (配列数式の流し込み先とは違う)。
            //どの種類も type だけで、message は無い (数式のエラーは、N_A のほかは message がある)
            var rows = Grid("'Err'!1:1000", "values(effectiveValue,effectiveFormat/numberFormat/type,userEnteredValue)")["data"]![0]!["rowData"]!.AsArray();

            Assert.That(Text(rows[1]!["values"]![1]), Is.EqualTo("{\"userEnteredValue\":{\"errorValue\":{\"type\":\"N_A\"}},\"effectiveValue\":{\"errorValue\":{\"type\":\"N_A\"}}}"));
            Assert.That(Text(rows[2]!["values"]![1]), Is.EqualTo("{\"userEnteredValue\":{\"errorValue\":{\"type\":\"DIVIDE_BY_ZERO\"}},\"effectiveValue\":{\"errorValue\":{\"type\":\"DIVIDE_BY_ZERO\"}}}"));
        }

        [Test]
        public void グリッドに書式を求めると書式だけのセルと行も返る()
        {
            //REQ-01 の 61 (H61b・H61c) で送った fields。型の推定 (メタ情報の更新) がいま送るのは userEnteredValue の全体 (配列数式の流し込み先を見分けるため)
            var rows = Grid("'Zero'!1:1000", "values(effectiveValue,effectiveFormat/numberFormat/type,userEnteredValue/formulaValue)")["data"]![0]!["rowData"]!.AsArray();

            Assert.That(rows, Has.Count.EqualTo(7));
            Assert.That(Text(rows[6]), Is.EqualTo("{\"values\":[{},{},{},{},{\"effectiveFormat\":{\"numberFormat\":{\"type\":\"DATE\"}}}]}"));
            var cells = rows[3]!["values"]!.AsArray();
            //数式でないセルは userEnteredValue が中身の無いオブジェクト・計算の結果が空の数式は effectiveValue が無い
            Assert.That(Text(cells[0]), Is.EqualTo("{\"userEnteredValue\":{},\"effectiveValue\":{\"stringValue\":\"k2\"}}"));
            Assert.That(Text(cells[3]), Is.EqualTo("{\"userEnteredValue\":{\"formulaValue\":\"=\\\"\\\"\"}}"));
            Assert.That(Text(cells[4]), Is.EqualTo("{\"effectiveFormat\":{\"numberFormat\":{\"type\":\"DATE\"}}}"));
        }

        [Test]
        public void 目印を付けた応答の位置はタブのIDが0のとき無く行の0は入る()
        {
            //REQ-01 の 2・66
            var (zeroId, zero) = Mark(0, 1);
            Assert.That(Text(zero), Is.EqualTo("{\"spreadsheetId\":\"shape-book\",\"replies\":[{\"createDeveloperMetadata\":{\"developerMetadata\":{\"metadataId\":" + zeroId +
                ",\"metadataKey\":\"codeer.lowcode.row\",\"metadataValue\":\"v1\",\"location\":{\"locationType\":\"ROW\",\"dimensionRange\":{\"dimension\":\"ROWS\",\"startIndex\":0,\"endIndex\":1}}," +
                "\"visibility\":\"PROJECT\"}}}],\"commentUpdateState\":\"NO_UPDATES_REQUESTED\"}"));

            var (_, lab) = Mark(7, 2);
            Assert.That(Text(lab["replies"]![0]!["createDeveloperMetadata"]!["developerMetadata"]!["location"]),
                Is.EqualTo("{\"locationType\":\"ROW\",\"dimensionRange\":{\"sheetId\":7,\"dimension\":\"ROWS\",\"startIndex\":1,\"endIndex\":2}}"));
        }

        [Test]
        public void 目印は2行には付けられない()
        {
            //REQ-01 の 66 (H66b)
            var (_, response) = Mark(7, 1, 2);

            Assert.That(_status, Is.EqualTo(400));
            Assert.That(Text(response["error"]), Is.EqualTo("{\"code\":400,\"message\":\"Invalid requests[0].createDeveloperMetadata: DimensionRange must represent a single row or column.\",\"status\":\"INVALID_ARGUMENT\"}"));
        }

        [Test]
        public void 目印の行を読むと範囲はタブの幅までで引用符は要る名前だけに付く()
        {
            //REQ-01 の 68
            var (lab, _) = Mark(7, 2);
            Assert.That(Text(ReadMarked(lab)), Is.EqualTo("{\"spreadsheetId\":\"shape-book\",\"valueRanges\":[{\"valueRange\":{\"range\":\"Lab!A2:Z2\",\"majorDimension\":\"ROWS\"," +
                "\"values\":[[\"k1\",\"b0\",\"=B2\",1,\"=D2*2\"]]},\"dataFilters\":[{\"developerMetadataLookup\":{\"metadataId\":" + lab + "}}]}]}"));

            var (quoted, _) = Mark(8, 2);
            Assert.That(ReadMarked(quoted)!["valueRanges"]![0]!["valueRange"]!["range"]!.GetValue<string>(), Is.EqualTo("'Tab 1'!A2:Z2"));
        }

        [Test]
        public void 目印の行に書くとnullの列は書かれず数えられない()
        {
            //REQ-01 の 29・71 (D29b・D29c)
            var (id, _) = Mark(7, 2);

            var first = WriteMarked(id, "[null,\"b1\",null,2,null]");
            Assert.That(Text(first), Is.EqualTo("{\"spreadsheetId\":\"shape-book\",\"totalUpdatedRows\":1,\"totalUpdatedColumns\":2,\"totalUpdatedCells\":2,\"totalUpdatedSheets\":1," +
                "\"responses\":[{\"updatedRange\":\"Lab!A2:D2\",\"updatedRows\":1,\"updatedColumns\":2,\"updatedCells\":2,\"dataFilter\":{\"developerMetadataLookup\":{\"metadataId\":" + id + "}}}]}"));
            var row = _mock.GetSheet(Book, 7).Rows[1];
            Assert.That(row.Select(e => e?.Formula ?? e?.Value), Is.EqualTo(new object?[] { "k1", "b1", "=B2", 2m, "=D2*2" }));
            //書いたセルの書式は残る
            Assert.That(row[3]!.Format, Is.EqualTo("NUMBER"));

            //"" は値と数式を消し、書いたセルに数える
            var second = WriteMarked(id, "[null,\"b2\",\"\",3,null]");
            Assert.That(second!["totalUpdatedCells"]!.GetValue<int>(), Is.EqualTo(3));
            Assert.That(second["responses"]![0]!["updatedRange"]!.GetValue<string>(), Is.EqualTo("Lab!A2:D2"));
            row = _mock.GetSheet(Book, 7).Rows[1];
            Assert.That(row.Select(e => e?.Formula ?? e?.Value), Is.EqualTo(new object?[] { "k1", "b2", null, 3m, "=D2*2" }));
        }

        [Test]
        public void 目印の行に書く要求にincludeValuesInResponseを付けると書いた後の行の全体が返る()
        {
            //2026-12-28 に実測: updatedData は、目印の行の全体 (範囲は A 列からタブの幅の最後の列まで)。null を送って書かなかったセル (キー・数式の列) の、書いた後の値も入る
            var (id, _) = Mark(7, 2);
            var lookup = "{\"developerMetadataLookup\":{\"metadataId\":" + id + "}}";

            Assert.That(Text(WriteMarked(id, "[null,\"b1\",null,2,null]", "FORMULA")), Is.EqualTo(
                "{\"spreadsheetId\":\"shape-book\",\"totalUpdatedRows\":1,\"totalUpdatedColumns\":2,\"totalUpdatedCells\":2,\"totalUpdatedSheets\":1," +
                "\"responses\":[{\"updatedRange\":\"Lab!A2:D2\",\"updatedRows\":1,\"updatedColumns\":2,\"updatedCells\":2,\"dataFilter\":" + lookup + "," +
                "\"updatedData\":{\"range\":\"Lab!A2:Z2\",\"majorDimension\":\"ROWS\",\"values\":[[\"k1\",\"b1\",\"=B2\",2,\"=D2*2\"]]}}]}"));

            //付けなければ、updatedData は無い (目印の行に書くとnullの列は書かれず数えられない)。後ろの列を送らなくても、行の全体が返る
            var short1 = WriteMarked(id, "[null,\"b2\"]", "FORMULA")!["responses"]![0]!;
            Assert.That(short1["updatedRange"]!.GetValue<string>(), Is.EqualTo("Lab!A2:B2"));
            Assert.That(Text(short1["updatedData"]!["values"]), Is.EqualTo("[[\"k1\",\"b2\",\"=B2\",2,\"=D2*2\"]]"));

            //行のセルが別のレコードのものに替わっていれば (目印は行に付いたまま)、書かなかったキーのセルに、いまその行にあるキーが返る
            _mock.EditSheet(Book, 7, s => s.SetCell(2, 0, MockCell.FromJson(JsonValue.Create("k9"))));
            Assert.That(Text(WriteMarked(id, "[null,\"b3\"]", "FORMULA")!["responses"]![0]!["updatedData"]!["values"]), Is.EqualTo("[[\"k9\",\"b3\",\"=B2\",2,\"=D2*2\"]]"));

            //全部の列が null の行: 数 (updatedRows・updatedCells・totalUpdatedCells) の無い応答。updatedRange は、目印の行の A 列のセル 1 つ
            Assert.That(Text(WriteMarked(id, "[null,null,null,null]", "FORMULA")), Is.EqualTo(
                "{\"spreadsheetId\":\"shape-book\",\"totalUpdatedSheets\":1,\"responses\":[{\"updatedRange\":\"Lab!A2\",\"dataFilter\":" + lookup + "," +
                "\"updatedData\":{\"range\":\"Lab!A2:Z2\",\"majorDimension\":\"ROWS\",\"values\":[[\"k9\",\"b3\",\"=B2\",2,\"=D2*2\"]]}}]}"));
            Assert.That(_status, Is.EqualTo(200));
        }

        [Test]
        public void 合う目印が無いときはどれもエラーにならず中身が無い()
        {
            //REQ-01 の 30・67・69
            var (id, _) = Mark(7, 2);
            JsonNode Unmark() => Send("POST", Root + ":batchUpdate", new JsonObject { ["requests"] = new JsonArray(new JsonObject { ["deleteDeveloperMetadata"] = new JsonObject { ["dataFilter"] = Lookup(id) } }) })!;

            //外すと、外した目印が返る。もう一度外すと中身が無い
            Assert.That(Unmark()["replies"]![0]!["deleteDeveloperMetadata"]!["deletedDeveloperMetadata"]!.AsArray(), Has.Count.EqualTo(1));
            Assert.That(Text(Unmark()), Is.EqualTo("{\"spreadsheetId\":\"shape-book\",\"replies\":[{\"deleteDeveloperMetadata\":{}}],\"commentUpdateState\":\"NO_UPDATES_REQUESTED\"}"));

            Assert.That(Text(WriteMarked(id, "[null,\"x\"]")), Is.EqualTo("{\"spreadsheetId\":\"shape-book\"}"));
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(Text(ReadMarked(id)), Is.EqualTo("{\"spreadsheetId\":\"shape-book\"}"));
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(_mock.GetSheet(Book, 7).Rows[1][1]!.Value, Is.EqualTo("b0"));

            var get = Send("GET", Root + "/developerMetadata/" + id);
            Assert.That(_status, Is.EqualTo(404));
            Assert.That(Text(get!["error"]), Is.EqualTo("{\"code\":404,\"message\":\"No developer metadata with ID " + id + ".\",\"status\":\"NOT_FOUND\"}"));
        }

        [Test]
        public void 行を消すと目印も消える()
        {
            //REQ-01 の 69
            var (id, _) = Mark(7, 2);

            Send("POST", Root + ":batchUpdate", JsonNode.Parse("{\"requests\":[{\"deleteDimension\":{\"range\":{\"sheetId\":7,\"dimension\":\"ROWS\",\"startIndex\":1,\"endIndex\":2}}}]}"));
            Assert.That(_status, Is.EqualTo(200));

            Send("GET", Root + "/developerMetadata/" + id);
            Assert.That(_status, Is.EqualTo(404));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(0));
        }

        //その行にある目印を外す・同じ ID で付け直す・その行を消す、を 1 つの要求で送る (コネクターの行の削除の形)
        JsonNode? DeleteMarkedRow(long id, int sheetId, int row, bool appendRow = false)
        {
            var place = "{\"dimensionRange\":{\"sheetId\":" + sheetId + ",\"dimension\":\"ROWS\",\"startIndex\":" + (row - 1) + ",\"endIndex\":" + row + "}}";
            return Send("POST", Root + ":batchUpdate", JsonNode.Parse("{\"requests\":[" +
                "{\"deleteDeveloperMetadata\":{\"dataFilter\":{\"developerMetadataLookup\":{\"metadataId\":" + id + ",\"metadataLocation\":" + place + ",\"locationMatchingStrategy\":\"EXACT_LOCATION\"}}}}," +
                "{\"createDeveloperMetadata\":{\"developerMetadata\":{\"metadataId\":" + id + ",\"metadataKey\":\"codeer.lowcode.row\",\"metadataValue\":\"v2\",\"location\":" + place + ",\"visibility\":\"PROJECT\"}}}," +
                (appendRow ? "{\"appendDimension\":{\"sheetId\":" + sheetId + ",\"dimension\":\"ROWS\",\"length\":1}}," : string.Empty) +
                "{\"deleteDimension\":{\"range\":{\"sheetId\":" + sheetId + ",\"dimension\":\"ROWS\",\"startIndex\":" + (row - 1) + ",\"endIndex\":" + row + "}}}]}"));
        }

        [Test]
        public void 固定していない行を全部消す要求は400で空の行を足してからなら消せる()
        {
            //2026-12-23 の実測。タブ 14 は、見出しを固定して、データの行が 1 つ (余りの行なし)
            var sheets = Send("GET", Root, null, ("fields", "sheets.properties(sheetId,title,sheetType,gridProperties(rowCount,frozenRowCount))"))!["sheets"]!.AsArray();
            JsonNode Grid(int sheetId) => sheets.Single(e => e!["properties"]!["sheetId"]!.GetValue<int>() == sheetId)!["properties"]!["gridProperties"]!;
            Assert.That(Grid(14)["frozenRowCount"]!.GetValue<int>(), Is.EqualTo(1));
            Assert.That(Grid(10).AsObject().ContainsKey("frozenRowCount"), Is.False);
            var (id, _) = Mark(14, 2);

            var refused = DeleteMarkedRow(id, 14, 2);
            Assert.That(_status, Is.EqualTo(400));
            Assert.That(Text(refused!["error"]), Is.EqualTo("{\"code\":400,\"message\":\"Invalid requests[2].deleteDimension: Sorry, it is not possible to delete all non-frozen rows.\",\"status\":\"INVALID_ARGUMENT\"}"));
            Assert.That(Keys(14), Is.EqualTo(new object?[] { "Key", "l1" }));

            var deleted = DeleteMarkedRow(id, 14, 2, true);
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(deleted!["replies"]!.AsArray(), Has.Count.EqualTo(4));
            Assert.That(deleted["replies"]![0]!["deleteDeveloperMetadata"]!["deletedDeveloperMetadata"]!.AsArray(), Has.Count.EqualTo(1));
            Assert.That(Keys(14), Is.EqualTo(new object?[] { "Key" }));
            Assert.That(_mock.GetSheet(Book, 14).RowCount, Is.EqualTo(2));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(0));
        }

        [Test]
        public void 目印を外して付け直して行を消す要求は目印が別の行にあると400で何も消さない()
        {
            //2026-12-22 の実測。タブ 10 は Key・g1・(空)・far。目印は g1 の行 (2 行目)
            var (id, _) = Mark(10, 2);
            static string Metadata(long id, string value) => "{\"metadataId\":" + id + ",\"metadataKey\":\"codeer.lowcode.row\",\"metadataValue\":\"" + value +
                "\",\"location\":{\"locationType\":\"ROW\",\"dimensionRange\":{\"sheetId\":10,\"dimension\":\"ROWS\",\"startIndex\":1,\"endIndex\":2}},\"visibility\":\"PROJECT\"}";

            //行が動いた形: 目印は 2 行目にあるのに、4 行目だと思って消す。ID が重なるので、付け直しが断られて、何も行われない
            var moved = DeleteMarkedRow(id, 10, 4);
            Assert.That(_status, Is.EqualTo(400));
            Assert.That(Text(moved!["error"]), Is.EqualTo("{\"code\":400,\"message\":\"Invalid requests[1].createDeveloperMetadata: Cannot add developer metadata with ID [" + id +
                "] because developer metadata with that ID already exists.\",\"status\":\"INVALID_ARGUMENT\"}"));
            Assert.That(Keys(10), Is.EqualTo(new object?[] { "Key", "g1", null, "far" }));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(1));

            //正しい形: 外した目印が応答に入り、行と一緒に、付け直した目印も消える
            var deleted = DeleteMarkedRow(id, 10, 2);
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(Text(deleted), Is.EqualTo("{\"spreadsheetId\":\"shape-book\",\"replies\":[{\"deleteDeveloperMetadata\":{\"deletedDeveloperMetadata\":[" + Metadata(id, "v1") + "]}}," +
                "{\"createDeveloperMetadata\":{\"developerMetadata\":" + Metadata(id, "v2") + "}},{}],\"commentUpdateState\":\"NO_UPDATES_REQUESTED\"}"));
            Assert.That(Keys(10), Is.EqualTo(new object?[] { "Key", null, "far" }));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(0));

            //目印がもう無い形 (ほかの人が、目印の行を消した): 外した目印は無く、付け直しが通って、その番号の行が消える
            var gone = DeleteMarkedRow(id, 10, 2);
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(Text(gone!["replies"]![0]), Is.EqualTo("{\"deleteDeveloperMetadata\":{}}"));
            Assert.That(Keys(10), Is.EqualTo(new object?[] { "Key", "far" }));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(0));
        }

        [Test]
        public void 追記は表のすぐ下に入りnullは数えず空の文字は数える()
        {
            //REQ-01 の 19・22 (C19a・C22a)
            var first = Append("Add", "[\"n1\",\"x\",\"y\",null,\"\",46370]");
            Assert.That(Text(first), Is.EqualTo("{\"spreadsheetId\":\"shape-book\",\"tableRange\":\"Add!A1:F3\"," +
                "\"updates\":{\"spreadsheetId\":\"shape-book\",\"updatedRange\":\"Add!A4:F4\",\"updatedRows\":1,\"updatedColumns\":5,\"updatedCells\":5}}"));
            //null の列も "" の列も、値の無いセル
            Assert.That(_mock.GetSheet(Book, 9).Rows[3].Select(e => e?.Value), Is.EqualTo(new object?[] { "n1", "x", "y", null, null, 46370m }));

            //末尾の null の列は updatedRange に入らない
            var second = Append("Add", "[\"n2\",\"x\",null]");
            Assert.That(second!["tableRange"]!.GetValue<string>(), Is.EqualTo("Add!A1:F4"));
            Assert.That(Text(second["updates"]), Does.Contain("\"updatedRange\":\"Add!A5:B5\",\"updatedRows\":1,\"updatedColumns\":2,\"updatedCells\":2"));
            Assert.That(_mock.GetSheet(Book, 9).RowCount, Is.EqualTo(1002));
        }

        [Test]
        public void 途中に空の行があると追記は最初のかたまりのすぐ下に挿し込まれる()
        {
            //REQ-01 の 20 (C20b)。空の行とその下の行は 1 行ずれる (上書きされない)
            var response = Append("Gap", "[\"n1\",\"x\",1,2,3,4]");

            Assert.That(response!["tableRange"]!.GetValue<string>(), Is.EqualTo("Gap!A1:F2"));
            Assert.That(response["updates"]!["updatedRange"]!.GetValue<string>(), Is.EqualTo("Gap!A3:F3"));
            Assert.That(Keys(10), Is.EqualTo(new object?[] { "Key", "g1", "n1", null, "far" }));
        }

        [Test]
        public void 先頭の列が空でもほかの列に値のある行は表に入る()
        {
            //REQ-01 の 20 (C20e)
            var response = Append("Half", "[\"n1\",\"x\",1,2,3,4]");

            Assert.That(response!["tableRange"]!.GetValue<string>(), Is.EqualTo("Half!A1:F3"));
            Assert.That(response["updates"]!["updatedRange"]!.GetValue<string>(), Is.EqualTo("Half!A4:F4"));
            Assert.That(Keys(11), Is.EqualTo(new object?[] { "Key", "h1", null, "n1" }));
        }

        [Test]
        public void チェックボックスや数式の結果だけの行も表に入る()
        {
            //2026-12-23 に実測。オフのチェックボックス (FALSE)・数式の 0・配列数式が流し込んだ 0 だけの行も、値のある行として表に入り、その下に挿し込まれる
            var response = Append("Pre", "[\"n1\",5,null,null]");

            Assert.That(response!["tableRange"]!.GetValue<string>(), Is.EqualTo("Pre!A1:D5"));
            Assert.That(response["updates"]!["updatedRange"]!.GetValue<string>(), Is.EqualTo("Pre!A6:B6"));
            Assert.That(Keys(13), Is.EqualTo(new object?[] { "Key", "k1", null, null, null, "n1" }));
        }

        [Test]
        public void 範囲の行のセルが空なら追記は表を探さずにその行に挿し込まれる()
        {
            //2026-12-28 に実測。見出しの上に空の行があるタブ (範囲は 1 行目のまま)。すぐ下に見出しと行があっても、表は無い (tableRange が無い)。
            //範囲の始まりの行に行が挿し込まれ、そこにあった空の行と、見出しから下は、1 行ずれる
            var above = Append("Above", "[\"n1\",\"x\",1]");
            Assert.That(Text(above), Is.EqualTo("{\"spreadsheetId\":\"shape-book\"," +
                "\"updates\":{\"spreadsheetId\":\"shape-book\",\"updatedRange\":\"Above!A1:C1\",\"updatedRows\":1,\"updatedColumns\":3,\"updatedCells\":3}}"));
            Assert.That(Keys(16), Is.EqualTo(new object?[] { "n1", null, "Key", "a1" }));
            Assert.That(_mock.GetSheet(Book, 16).RowCount, Is.EqualTo(1001));

            //同じ行の、範囲の外の列 (H) にだけ値があっても、同じ (その行も下へずれる)
            var side = Append("Side", "[\"n1\",\"x\",1]");
            Assert.That(side!["tableRange"], Is.Null);
            Assert.That(side["updates"]!["updatedRange"]!.GetValue<string>(), Is.EqualTo("Side!A1:C1"));
            Assert.That(Keys(17), Is.EqualTo(new object?[] { "n1", null, "Key", "s1" }));
            Assert.That(_mock.GetSheet(Book, 17).Rows[1][7]!.Value, Is.EqualTo("x"));
        }

        [Test]
        public void 範囲の行のどれかのセルに値があればその行から表になる()
        {
            //2026-12-28 に実測。範囲の中の端の列 (C) にだけ値がある行: その行から、続く行の終わりまでが表
            var edge = Append("Edge", "[\"n1\",\"x\",1]");
            Assert.That(edge!["tableRange"]!.GetValue<string>(), Is.EqualTo("Edge!A1:C3"));
            Assert.That(edge["updates"]!["updatedRange"]!.GetValue<string>(), Is.EqualTo("Edge!A4:C4"));
            Assert.That(Keys(18), Is.EqualTo(new object?[] { null, "Key", "e1", "n1" }));

            //題 (A1) と空の行の下に見出しがあるタブ: 表は題のセルだけ (tableRange はセル 1 つの形)。題のすぐ下に挿し込まれ、空の行と見出しから下は、1 行ずれる
            var head = Append("Head", "[\"n1\",\"x\",1]");
            Assert.That(head!["tableRange"]!.GetValue<string>(), Is.EqualTo("Head!A1"));
            Assert.That(head["updates"]!["updatedRange"]!.GetValue<string>(), Is.EqualTo("Head!A2:C2"));
            Assert.That(Keys(19), Is.EqualTo(new object?[] { "title", "n1", null, "Key", "t1" }));
        }

        [Test]
        public void ChatのDMは利用者から引けて無ければ404()
        {
            //REQ-01 の 46 (F46a)。2026-12-18 の実測
            var found = Chat("GET", "/v1/spaces:findDirectMessage", null, ("name", "users/100000000000000000001"));
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(Text(found), Is.EqualTo("{\"name\":\"spaces/shape-dm\",\"type\":\"DM\",\"singleUserBotDm\":true,\"spaceType\":\"DIRECT_MESSAGE\"}"));

            var absent = Chat("GET", "/v1/spaces:findDirectMessage", null, ("name", "users/100000000000000000002"));
            Assert.That(_status, Is.EqualTo(404));
            Assert.That(Text(absent!["error"]), Is.EqualTo("{\"code\":404,\"message\":\"The specified direct message doesn't exist.\",\"status\":\"NOT_FOUND\"}"));
        }

        [Test]
        public void Chatのスペースの一覧はDMとスペースを返し空のページにも続きが付く()
        {
            //2026-12-22 の実測 (時刻・spaceUri・customer は、モックは返さない)
            var all = Chat("GET", "/v1/spaces");
            Assert.That(_status, Is.EqualTo(200));
            const string dm = "{\"name\":\"spaces/shape-dm\",\"type\":\"DM\",\"singleUserBotDm\":true,\"spaceThreadingState\":\"THREADED_MESSAGES\",\"spaceType\":\"DIRECT_MESSAGE\",\"spaceHistoryState\":\"HISTORY_ON\",\"membershipCount\":{\"joinedDirectHumanUserCount\":1}}";
            const string team = "{\"name\":\"spaces/shape-team\",\"type\":\"ROOM\",\"displayName\":\"連絡\",\"spaceThreadingState\":\"THREADED_MESSAGES\",\"spaceType\":\"SPACE\",\"spaceHistoryState\":\"HISTORY_ON\",\"membershipCount\":{\"joinedDirectHumanUserCount\":1}}";
            Assert.That(Text(all), Is.EqualTo("{\"spaces\":[" + dm + "," + team + "]}"));

            //返さないもの (実物では、抜けたスペースなど) もページの枠を使う: pageSize=1 では、中身のあるページと、空で nextPageToken だけのページが交互に返る
            _mock.ChatHiddenSlotsAfterEachSpace = 1;
            var page1 = Chat("GET", "/v1/spaces", null, ("pageSize", "1"))!;
            Assert.That(Text(page1), Is.EqualTo("{\"spaces\":[" + dm + "],\"nextPageToken\":\"mock-page-1\"}"));
            var page2 = Chat("GET", "/v1/spaces", null, ("pageSize", "1"), ("pageToken", "mock-page-1"))!;
            Assert.That(Text(page2), Is.EqualTo("{\"nextPageToken\":\"mock-page-2\"}"));
            var page3 = Chat("GET", "/v1/spaces", null, ("pageSize", "1"), ("pageToken", "mock-page-2"))!;
            Assert.That(Text(page3), Is.EqualTo("{\"spaces\":[" + team + "],\"nextPageToken\":\"mock-page-3\"}"));
            var page4 = Chat("GET", "/v1/spaces", null, ("pageSize", "1"), ("pageToken", "mock-page-3"))!;
            Assert.That(Text(page4), Is.EqualTo("{}"));
        }

        [Test]
        public void Chatのメンバーの一覧は人だけを返しアプリ自身の枠は空のページになる()
        {
            //2026-12-22 の実測 (createTime・domainId・affiliation は、モックは返さない。role は、実物ではスペースを作った人が ROLE_MANAGER)
            const string member = "{\"name\":\"spaces/shape-dm/members/100000000000000000001\",\"state\":\"JOINED\",\"member\":{\"name\":\"users/100000000000000000001\",\"displayName\":\"利用者 A\",\"type\":\"HUMAN\"},\"role\":\"ROLE_MEMBER\"}";
            var all = Chat("GET", "/v1/spaces/shape-dm/members");
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(Text(all), Is.EqualTo("{\"memberships\":[" + member + "]}"));

            var page1 = Chat("GET", "/v1/spaces/shape-dm/members", null, ("pageSize", "1"))!;
            Assert.That(Text(page1), Is.EqualTo("{\"memberships\":[" + member + "],\"nextPageToken\":\"mock-page-1\"}"));
            var page2 = Chat("GET", "/v1/spaces/shape-dm/members", null, ("pageSize", "1"), ("pageToken", "mock-page-1"))!;
            Assert.That(Text(page2), Is.EqualTo("{}"));
        }

        [Test]
        public void Chatの投稿は同じrequestIdなら初めの投稿が返り別のrequestIdで同じmessageIdなら400()
        {
            //REQ-01 の 49・50 (F49a〜F49c・F50a・F50b)
            var first = Post("spaces/shape-dm", "one", "r1", "client-shape-1", "MARKUP_SYNTAX_CHAT")!;
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(first["clientAssignedMessageId"]!.GetValue<string>(), Is.EqualTo("client-shape-1"));
            Assert.That(first["sender"]!["type"]!.GetValue<string>(), Is.EqualTo("BOT"));

            //同じ requestId: 本文を変えても、初めの投稿がそのまま返る
            var again = Post("spaces/shape-dm", "changed", "r1", "client-shape-1", "MARKUP_SYNTAX_CHAT")!;
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(Text(again), Is.EqualTo(Text(first)));

            //別の requestId で同じ messageId: 409 でなく 400
            var conflict = Post("spaces/shape-dm", "other", "r2", "client-shape-1", "MARKUP_SYNTAX_CHAT")!;
            Assert.That(_status, Is.EqualTo(400));
            Assert.That(conflict["error"]!["status"]!.GetValue<string>(), Is.EqualTo("INVALID_ARGUMENT"));
            Assert.That(conflict["error"]!["message"]!.GetValue<string>(), Does.StartWith("Failed to create a message with the specified request id r2 and thread key ."));
            Assert.That(_mock.Messages, Has.Count.EqualTo(1));

            //client-… の ID で読める。応答の name はサーバーの ID
            var read = Chat("GET", "/v1/spaces/shape-dm/messages/client-shape-1")!;
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(read["name"]!.GetValue<string>(), Is.EqualTo(first["name"]!.GetValue<string>()));
        }

        [Test]
        public void Chatの無い投稿を読むと403でmessageIdの形の誤りは400()
        {
            //REQ-01 の 50 (F50b の無い ID・F50d・F50e)
            var absent = Chat("GET", "/v1/spaces/shape-dm/messages/client-absent")!;
            Assert.That(_status, Is.EqualTo(403));
            Assert.That(Text(absent["error"]), Is.EqualTo("{\"code\":403,\"message\":\"Permission denied to perform the requested action on the specified resource, or the resource doesn't exist.\",\"status\":\"PERMISSION_DENIED\"}"));

            var invalid = Post("spaces/shape-dm", "x", "r1", "client-Upper_1")!;
            Assert.That(_status, Is.EqualTo(400));
            Assert.That(invalid["error"]!["message"]!.GetValue<string>(), Does.StartWith("Client assigned message IDs must be less than 64 characters"));
            Post("spaces/shape-dm", "x", "r2", "client-" + new string('a', 57));
            Assert.That(_status, Is.EqualTo(400));
            Post("spaces/shape-dm", "x", "r3", "client-" + new string('a', 56));
            Assert.That(_status, Is.EqualTo(200));
        }

        [Test]
        public void 配列数式の流し込み先は入力が無く値や空の文字を書くと起点がREFになる()
        {
            //REQ-01 の 13 (B13c) と、キットに無い要求。2026-12-18 の実測: 起点のセルだけに formulaValue があり、流し込み先は effectiveValue だけ (userEnteredValue が無い)
            JsonArray Column() => (JsonArray)Send("GET", Root, null, ("ranges", "'Arr'!C1:C5"), ("fields", "sheets(data(rowData(values(effectiveValue,userEnteredValue))))"))!["sheets"]![0]!["data"]![0]!["rowData"]!;
            Assert.That(Text(Column()), Is.EqualTo("[{\"values\":[{\"userEnteredValue\":{\"stringValue\":\"Twice\"},\"effectiveValue\":{\"stringValue\":\"Twice\"}}]}," +
                "{\"values\":[{\"userEnteredValue\":{\"formulaValue\":\"=ARRAYFORMULA(IF(A2:A=\\\"\\\",,B2:B*2))\"},\"effectiveValue\":{\"numberValue\":2}}]}," +
                "{\"values\":[{\"effectiveValue\":{\"numberValue\":4}}]}]"));

            //流し込み先の列を null にして足すと、壊れない
            Append("Arr", "[\"r3\", 3, null]");
            Assert.That(Column()[1]!["values"]![0]!["effectiveValue"]!["numberValue"]!.GetValue<decimal>(), Is.EqualTo(2));
            //"" を入れて足すと、起点が #REF! になり、流し込んだ値が消える ("" のセルは、読んでも見えない)
            Append("Arr", "[\"r4\", 4, \"\"]");
            var broken = Column();
            Assert.That(broken[1]!["values"]![0]!["effectiveValue"]!["errorValue"]!["type"]!.GetValue<string>(), Is.EqualTo("REF"));
            Assert.That(broken, Has.Count.EqualTo(2));
        }

        [Test]
        public void Chatの無いスペースは形が合えば403で合わなければ400()
        {
            //REQ-01 の 52 (F52b)。2026-12-18 の実測: 実在の ID の 1 文字を替えた ID は 403、キットの作り物の ID は 400。404 ではない。投稿でも読み出しでも同じ
            const string denied = "{\"code\":403,\"message\":\"Permission denied to perform the requested action on the specified resource, or the resource doesn't exist.\",\"status\":\"PERMISSION_DENIED\"}";
            const string malformed = "{\"code\":400,\"message\":\"Missing or malformed space resource name in the request. Make sure the space resource name follows this format: spaces/{space}\",\"status\":\"INVALID_ARGUMENT\"}";
            Assert.That(Text(Post("spaces/AAAAshapeZZ", "x", "r1", null, "MARKUP_SYNTAX_CHAT")!["error"]), Is.EqualTo(denied));
            Assert.That(Text(Chat("GET", "/v1/spaces/AAAAshapeZZ/messages/client-absent")!["error"]), Is.EqualTo(denied));
            Assert.That(Text(Post("spaces/AAAAclbreq01absent", "x", "r2", null, "MARKUP_SYNTAX_CHAT")!["error"]), Is.EqualTo(malformed));
            Assert.That(Text(Chat("GET", "/v1/spaces/AAAAclbreq01absent/messages/client-absent")!["error"]), Is.EqualTo(malformed));
        }

        [Test]
        public void Chatの本文は32000バイトまで通る()
        {
            //REQ-01 の 51 (F51c)。2026-12-18 の実測: 半角だけでも日本語でも、UTF-8 で 32,000 バイトまで通り、32,001 バイトで 400 (文字数でなくバイト数)
            Post("spaces/shape-dm", new string('a', 32000), "r1", null, "MARKUP_SYNTAX_CHAT");
            Assert.That(_status, Is.EqualTo(200));
            Post("spaces/shape-dm", new string('あ', 10666) + "aa", "r2", null, "MARKUP_SYNTAX_CHAT");
            Assert.That(_status, Is.EqualTo(200));
            var large = Post("spaces/shape-dm", new string('あ', 10667), "r3", null, "MARKUP_SYNTAX_CHAT")!;
            Assert.That(Text(large["error"]), Is.EqualTo("{\"code\":400,\"message\":\"After markup processing, the total message size (text and cards) is too large.\",\"status\":\"INVALID_ARGUMENT\"}"));
        }

        [Test]
        public void Chatの本文は書式を指定しなければMarkdownで読まれて1つの改行が空白になる()
        {
            //キットに無い要求 (2026-12-18 の実測。新しく作った Chat アプリの既定)。Markdown のほかの解釈は、モックは再現しない
            var markdown = Post("spaces/shape-team", "題\nhttps://example.com/a", "r1")!;
            Assert.That(markdown["markupSyntax"]!.GetValue<string>(), Is.EqualTo("MARKUP_SYNTAX_MARKDOWN"));
            Assert.That(markdown["text"]!.GetValue<string>(), Is.EqualTo("題 https://example.com/a"));
            Assert.That(Post("spaces/shape-team", "題\n\nhttps://example.com/a", "r2")!["text"]!.GetValue<string>(), Is.EqualTo("題\n\nhttps://example.com/a"));
            Assert.That(Post("spaces/shape-team", "題  \nhttps://example.com/a", "r3")!["text"]!.GetValue<string>(), Is.EqualTo("題\nhttps://example.com/a"));

            //要求ごとに Chat 構文を指定すると、送ったままになる
            var chat = Post("spaces/shape-team", "題 *a* [b](https://example.com/c)\nhttps://example.com/a", "r4", null, "MARKUP_SYNTAX_CHAT")!;
            Assert.That(chat["markupSyntax"]!.GetValue<string>(), Is.EqualTo("MARKUP_SYNTAX_CHAT"));
            Assert.That(chat["text"]!.GetValue<string>(), Is.EqualTo("題 *a* [b](https://example.com/c)\nhttps://example.com/a"));
        }

        // ---------------------------------------------------------------- エラーとトークンの口 (2026-12-18 の実測。Docs/Details/TestResults.md の順 11)

        const string ShapeAccount = "shape@mock-project.iam.gserviceaccount.com";

        //トークンの口に JWT を送る (署名は作り物。鍵を登録していないモックは署名を見ない)
        JsonNode? RequestToken(string scope, string iss = ShapeAccount)
        {
            static string Part(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var jwt = Part("{\"alg\":\"RS256\",\"typ\":\"JWT\"}") + "." +
                Part("{\"iss\":\"" + iss + "\",\"scope\":\"" + scope + "\",\"aud\":\"http://localhost/token\",\"iat\":" + now + ",\"exp\":" + (now + 3600) + "}") + ".c2ln";
            var form = "grant_type=" + Uri.EscapeDataString("urn:ietf:params:oauth:grant-type:jwt-bearer") + "&assertion=" + jwt;
            var (response, _) = _mock.Handle("POST", "/token", "/token", new(), new(), form, null);
            _status = response.Status;
            return response.Body;
        }

        JsonNode? SendAs(string authorization, string method, string rawPath, JsonNode? body = null, params (string Key, string Value)[] query)
        {
            var (response, _) = _mock.Handle(method, rawPath, Uri.UnescapeDataString(rawPath), query.ToDictionary(e => e.Key, e => e.Value),
                query.Where(e => e.Key == "ranges").Select(e => e.Value).ToList(), body?.ToJsonString() ?? string.Empty, authorization);
            _status = response.Status;
            return response.Body;
        }

        //API のエラーは error.code・error.message・error.status の形 (ここで見る 4 つの応答に error.details は無いか、あってもコードは使わない)
        void AssertError(JsonNode? body, int status, string statusName, string message)
        {
            Assert.That(_status, Is.EqualTo(status));
            var error = body!["error"]!.AsObject();
            Assert.That(error["code"]!.GetValue<int>(), Is.EqualTo(status));
            Assert.That(error["status"]!.GetValue<string>(), Is.EqualTo(statusName));
            Assert.That(error["message"]!.GetValue<string>(), Does.StartWith(message));
        }

        [Test]
        public void トークンの応答は3つの項目だけで期限は3599秒()
        {
            //REQ-01 の 40 (E40a)。kid の無い JWT で通る
            var body = RequestToken(MockGoogleWorkspace.ReadOnlyScope)!.AsObject();

            Assert.That(_status, Is.EqualTo(200));
            Assert.That(body.Select(e => e.Key), Is.EquivalentTo(new[] { "access_token", "expires_in", "token_type" }));
            Assert.That(body["expires_in"]!.GetValue<int>(), Is.EqualTo(3599));
            Assert.That(body["token_type"]!.GetValue<string>(), Is.EqualTo("Bearer"));
        }

        [Test]
        public void 別の鍵で署名したJWTは400のinvalid_grantでerrorは文字()
        {
            //REQ-01 の 41 (E41a)。トークンの口の失敗は API のエラーと形が違う: error は文字で、文言は error_description
            using var key = RSA.Create(2048);
            _mock.ServiceAccountKeys[ShapeAccount] = key;

            var body = RequestToken(MockGoogleWorkspace.ReadOnlyScope)!.AsObject();

            Assert.That(_status, Is.EqualTo(400));
            Assert.That(body["error"]!.GetValue<string>(), Is.EqualTo("invalid_grant"));
            Assert.That(body["error_description"]!.GetValue<string>(), Is.EqualTo("Invalid JWT Signature."));
        }

        [Test]
        public void Sheetsの割り当ての429はdetailsに割り当ての情報が入りRetryAfterは無い()
        {
            //REQ-01 の 56 (2026-12-22)。プロジェクトの番号と窓の始まりの時刻は作り物
            static string Expected(string metric, string limit, string id, string name) =>
                "{\"error\":{\"code\":429,\"message\":\"Quota exceeded for quota metric '" + metric + "' and limit '" + limit + "' of service 'sheets.googleapis.com' for consumer 'project_number:100000000001'.\"," +
                "\"status\":\"RESOURCE_EXHAUSTED\",\"details\":[{\"@type\":\"type.googleapis.com/google.rpc.ErrorInfo\",\"reason\":\"RATE_LIMIT_EXCEEDED\",\"domain\":\"googleapis.com\"," +
                "\"metadata\":{\"quota_metric\":\"sheets.googleapis.com/" + id + "\",\"quota_unit\":\"1/min/{project}/{user}\",\"quota_location\":\"global\",\"consumer\":\"projects/100000000001\"," +
                "\"quota_limit\":\"" + name + "\",\"window_start_time\":\"1797900000\",\"quota_limit_value\":\"60\",\"service\":\"sheets.googleapis.com\"}}," +
                "{\"@type\":\"type.googleapis.com/google.rpc.Help\",\"links\":[{\"description\":\"Request a higher quota limit.\",\"url\":\"https://cloud.google.com/docs/quotas/help/request_increase\"}]}]}}";
            _mock.AddFault(new MockFault { PathContains = "/v4/spreadsheets/", Status = 429, Count = 2 });

            var (read, _) = _mock.Handle("GET", Root, Root, new(), new(), string.Empty, "Bearer " + _token);
            Assert.That(read.Status, Is.EqualTo(429));
            Assert.That(read.RetryAfterSeconds, Is.Null);
            Assert.That(Text(read.Body), Is.EqualTo(Expected("Read requests", "Read requests per minute per user", "read_requests", "ReadRequestsPerMinutePerUser")));

            var (write, _) = _mock.Handle("POST", Root + ":batchUpdate", Root + ":batchUpdate", new(), new(), "{\"requests\":[]}", "Bearer " + _token);
            Assert.That(write.RetryAfterSeconds, Is.Null);
            Assert.That(Text(write.Body), Is.EqualTo(Expected("Write requests", "Write requests per minute per user", "write_requests", "WriteRequestsPerMinutePerUser")));
        }

        [Test]
        public void 存在しないブックは404で範囲の誤りと無いタブは400()
        {
            //REQ-01 の 6 (A06b)。ID は文言に入らない
            var missing = Send("GET", "/v4/spreadsheets/no-such-book");
            AssertError(missing, 404, "NOT_FOUND", "Requested entity was not found.");
            Assert.That(Text(missing), Does.Not.Contain("no-such-book"));

            //REQ-01 の 56 (G56a・G56b)。コードの読み出しの形 (グリッドの ranges) でも同じ。文言にタブの名前と範囲が入る (ブックの ID は入らない)
            var noTab = Send("GET", Root, null, ("ranges", "'NoSuchTab'!1:10"), ("fields", "sheets(data(rowData(values(effectiveValue))))"));
            AssertError(noTab, 400, "INVALID_ARGUMENT", "Unable to parse range: 'NoSuchTab'!1:10");
            Assert.That(Text(noTab), Does.Not.Contain(Book));
            var badRange = Send("GET", Root, null, ("ranges", "'Zero'!A1:"), ("fields", "sheets(data(rowData(values(effectiveValue))))"));
            AssertError(badRange, 400, "INVALID_ARGUMENT", "Unable to parse range: 'Zero'!A1:");
        }

        [Test]
        public void 壊れたトークンは401で読むだけのトークンでの書き込みは403()
        {
            //REQ-01 の 42。コードは 401 で 1 回だけトークンを取り直す
            AssertError(SendAs("Bearer broken-token", "GET", Root), 401, "UNAUTHENTICATED", "Request had invalid authentication credentials.");

            //REQ-01 の 35。読むだけのスコープで書くと 403 (読み出しは通る)
            var readOnly = "Bearer " + RequestToken(MockGoogleWorkspace.ReadOnlyScope)!["access_token"]!.GetValue<string>();
            SendAs(readOnly, "GET", Root);
            Assert.That(_status, Is.EqualTo(200));
            var write = SendAs(readOnly, "POST", Root + "/values/" + Uri.EscapeDataString("'Add'!A1:F1") + ":append",
                new JsonObject { ["range"] = "'Add'!A1:F1", ["majorDimension"] = "ROWS", ["values"] = new JsonArray(JsonNode.Parse("[\"x\"]")) },
                ("valueInputOption", "RAW"), ("insertDataOption", "INSERT_ROWS"));
            AssertError(write, 403, "PERMISSION_DENIED", "Request had insufficient authentication scopes.");
            Assert.That(Keys(9), Is.EqualTo(new object?[] { "Key", "a1", "a2" }));
        }

        [Test]
        public void batchUpdateは途中の要求が断られたら前の要求も行わない()
        {
            //2026-12-22 に実測: 行の削除と、断られる要求 (2 行を指す目印) を、この順で送ると 400 で、行は消えていない
            var before = Keys(7);
            Send("POST", Root + ":batchUpdate", JsonNode.Parse("{\"requests\":[" +
                "{\"deleteDimension\":{\"range\":{\"sheetId\":7,\"dimension\":\"ROWS\",\"startIndex\":1,\"endIndex\":2}}}," +
                "{\"createDeveloperMetadata\":{\"developerMetadata\":{\"metadataKey\":\"codeer.lowcode.row\",\"metadataValue\":\"v1\"," +
                "\"location\":{\"dimensionRange\":{\"sheetId\":7,\"dimension\":\"ROWS\",\"startIndex\":1,\"endIndex\":3}},\"visibility\":\"PROJECT\"}}}]}"));

            Assert.That(_status, Is.EqualTo(400));
            Assert.That(Keys(7), Is.EqualTo(before));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(0));
        }

        [Test]
        public void batchUpdateは途中の要求が断られたら外した目印とタブの名前も戻す()
        {
            //この形は、実測していない。上の実測 (断られたら、要求の全体が行われない) を、モックが batchUpdate で変えるほかのもの (目印の一覧・タブの名前) にも当てはめていることの確かめ
            var id = Mark(7, 2).Id;
            var title = _mock.GetSheet(Book, 7).Title;
            Send("POST", Root + ":batchUpdate", JsonNode.Parse("{\"requests\":[" +
                "{\"deleteDeveloperMetadata\":{\"dataFilter\":{\"developerMetadataLookup\":{\"metadataId\":" + id + "}}}}," +
                "{\"updateSheetProperties\":{\"properties\":{\"sheetId\":7,\"title\":\"Renamed\"},\"fields\":\"title\"}}," +
                "{\"createDeveloperMetadata\":{\"developerMetadata\":{\"metadataKey\":\"codeer.lowcode.row\",\"metadataValue\":\"v1\"," +
                "\"location\":{\"dimensionRange\":{\"sheetId\":7,\"dimension\":\"ROWS\",\"startIndex\":1,\"endIndex\":3}},\"visibility\":\"PROJECT\"}}}]}"));

            Assert.That(_status, Is.EqualTo(400));
            Assert.That(_mock.GetSheet(Book, 7).Title, Is.EqualTo(title));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(1));
            //同じ ID の目印が、同じ行に付いたまま (合う目印が無いと、応答は spreadsheetId だけ)
            Assert.That(ReadMarked(id)!["valueRanges"]![0]!["valueRange"]!["range"]!.GetValue<string>(), Does.EndWith("!A2:Z2"));
        }

        [Test]
        public void 保護した列のあるタブは書き込みと行の追加と削除が400で目印は付け外しできる()
        {
            //REQ-01 の 38 (D38c と、列を保護したタブ。2026-12-21・22 に実測)。403 でなく 400 で、要求の形によって文言に前置きが付く
            const string protectedMessage = "You are trying to edit a protected cell or object. Please contact the spreadsheet owner to remove protection if you need to edit.";
            _mock.EditSheet(Book, 9, s => s.ProtectedColumns.Add(2));

            //目印を付ける・目印の行を読む要求は通る
            var id = Mark(9, 2).Id;
            Assert.That(_status, Is.EqualTo(200));
            ReadMarked(id);
            Assert.That(_status, Is.EqualTo(200));

            //保護していない列だけなら書ける。保護した列のセルに書くと断られる
            WriteMarked(id, "[null,\"x\"]");
            Assert.That(_status, Is.EqualTo(200));
            var write = WriteMarked(id, "[null,null,5]");
            Assert.That(Text(write!["error"]), Is.EqualTo("{\"code\":400,\"message\":\"Invalid dataFilterValueRange[0]: " + protectedMessage + "\",\"status\":\"INVALID_ARGUMENT\"}"));

            //行の追加は、保護した列が null でも断られる (前置きなし)。行の削除も断られる
            var append = Append("Add", "[\"a3\",\"b\",null,2,3,4]");
            Assert.That(Text(append!["error"]), Is.EqualTo("{\"code\":400,\"message\":\"" + protectedMessage + "\",\"status\":\"INVALID_ARGUMENT\"}"));
            var delete = Send("POST", Root + ":batchUpdate", JsonNode.Parse("{\"requests\":[{\"deleteDimension\":{\"range\":{\"sheetId\":9,\"dimension\":\"ROWS\",\"startIndex\":1,\"endIndex\":2}}}]}"));
            Assert.That(Text(delete!["error"]), Is.EqualTo("{\"code\":400,\"message\":\"Invalid requests[0].deleteDimension: " + protectedMessage + "\",\"status\":\"INVALID_ARGUMENT\"}"));
            Assert.That(Keys(9), Is.EqualTo(new object?[] { "Key", "a1", "a2" }));

            //目印を外す要求も通る
            Send("POST", Root + ":batchUpdate", new JsonObject { ["requests"] = new JsonArray(new JsonObject { ["deleteDeveloperMetadata"] = new JsonObject { ["dataFilter"] = Lookup(id) } }) });
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(0));
        }

        [TestCase("N", 600)]
        [TestCase("D", 555)]
        public void 目印はタブごとにキーと値で30000文字まで(string format, int limit)
        {
            //REQ-01 の 33 (2026-12-22 に実測)。コードの形 (キー 18 文字 + 値 32 文字) は 600 個、値が 36 文字の形は 555 個まで。同じ行でも別の行でも同じ
            JsonNode? MarkMany(int sheetId, int count) => Send("POST", Root + ":batchUpdate", new JsonObject
            {
                ["requests"] = new JsonArray(Enumerable.Range(0, count).Select(i => JsonNode.Parse("{\"createDeveloperMetadata\":{\"developerMetadata\":{\"metadataKey\":\"codeer.lowcode.row\",\"metadataValue\":\"" +
                    Guid.NewGuid().ToString(format) + "\",\"location\":{\"dimensionRange\":{\"sheetId\":" + sheetId + ",\"dimension\":\"ROWS\",\"startIndex\":" + (i % 2) + ",\"endIndex\":" + (i % 2 + 1) +
                    "}},\"visibility\":\"PROJECT\"}}}")).ToArray()),
            });

            MarkMany(9, limit);
            Assert.That(_status, Is.EqualTo(200));
            var over = MarkMany(9, 1);
            Assert.That(Text(over!["error"]), Is.EqualTo("{\"code\":400,\"message\":\"Invalid requests[0].createDeveloperMetadata: Adding the requested developer metadata would exceed the allowed storage limit.\"," +
                "\"status\":\"INVALID_ARGUMENT\"}"));

            //上限はタブごと (いっぱいのタブがあっても、別のタブには付く)
            MarkMany(10, 1);
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(_mock.DeveloperMetadataCount(Book), Is.EqualTo(limit + 1));
        }

        [Test]
        public void 数式のまま読むとイコールで始まる文字は数式と同じ形で返る()
        {
            //2026-12-23 に実測。RAW で書いた「=1+1」は文字のまま入り、数式のまま読む要求 (FORMULA) には、本物の数式と同じ文字で返る (見分けられない)。
            //グリッドでは、文字は effectiveValue.stringValue、数式は計算した後の値
            Append("Add", "[\"n1\",\"=1+1\"]");
            _mock.EditSheet(Book, 9, s => s.Rows[1][1] = MockCell.FromJson(JsonNode.Parse("{\"formula\":\"=1+1\",\"value\":2}")));

            Assert.That(Text(ReadMarked(Mark(9, 4).Id)!["valueRanges"]![0]!["valueRange"]!["values"]), Is.EqualTo("[[\"n1\",\"=1+1\"]]"));
            Assert.That(ReadMarked(Mark(9, 2).Id)!["valueRanges"]![0]!["valueRange"]!["values"]![0]![1]!.GetValue<string>(), Is.EqualTo("=1+1"));

            var rows = Grid("'Add'!1:10", "values(effectiveValue)")["data"]![0]!["rowData"]!.AsArray();
            Assert.That(Text(rows[3]!["values"]![1]), Is.EqualTo("{\"effectiveValue\":{\"stringValue\":\"=1+1\"}}"));
            Assert.That(Text(rows[1]!["values"]![1]), Is.EqualTo("{\"effectiveValue\":{\"numberValue\":2}}"));
        }

        [Test]
        public void 範囲つきのグリッドの応答にタブの全体の行数が入り大きい範囲は切り詰められる()
        {
            //2026-12-25 に実測。行が 5 つのタブ (見出し・空の行・3 件) を、範囲 1:4・1:5・1:9 で読んだ:
            //properties.gridProperties.rowCount は、どれもタブの全体の行数 (5)。1:4 は最後の行が欠け、1:9 は 5 行に切り詰めて返る (エラーにならない)。
            //固定した行が無ければ frozenRowCount は項目ごと無く、見出しを固定すると入る
            _mock.EditSheet(Book, 9, s =>
            {
                s.Rows.Insert(1, new());
                s.Rows.Add(new() { MockCell.FromJson("a3") });
                s.RowCount = 5;
            });
            JsonNode Read(string range)
                => Send("GET", Root, null, ("ranges", range), ("fields", "sheets(properties(sheetId,title,gridProperties(rowCount,frozenRowCount)),data(startRow,startColumn,rowData(values(effectiveValue))))"))!["sheets"]![0]!;
            static string[] Keys(JsonNode sheet)
                => sheet["data"]![0]!["rowData"]!.AsArray().Select(e => e!["values"]?[0]?["effectiveValue"]?["stringValue"]?.GetValue<string>() ?? "(空)").ToArray();

            var cut = Read("'Add'!1:4");
            Assert.That(Text(cut["properties"]), Is.EqualTo("{\"sheetId\":9,\"title\":\"Add\",\"gridProperties\":{\"rowCount\":5}}"));
            Assert.That(Keys(cut), Is.EqualTo(new[] { "Key", "(空)", "a1", "a2" }));
            Assert.That(Keys(Read("'Add'!1:5")), Is.EqualTo(new[] { "Key", "(空)", "a1", "a2", "a3" }));

            var wide = Read("'Add'!1:9");
            Assert.That(_status, Is.EqualTo(200));
            Assert.That(Text(wide["properties"]!["gridProperties"]), Is.EqualTo("{\"rowCount\":5}"));
            Assert.That(Keys(wide), Is.EqualTo(new[] { "Key", "(空)", "a1", "a2", "a3" }));

            _mock.EditSheet(Book, 9, s => s.FrozenRowCount = 1);
            Assert.That(Text(Read("'Add'!1:5")["properties"]!["gridProperties"]), Is.EqualTo("{\"rowCount\":5,\"frozenRowCount\":1}"));

            //fields に無ければ返さない (前からの形)
            Assert.That(Text(Grid("'Add'!1:5", "values(effectiveValue)")["properties"]), Is.EqualTo("{\"sheetId\":9,\"title\":\"Add\"}"));
        }

        [Test]
        public void 先頭ゼロの文字は数式のまま読んでも同じ文字で返る()
        {
            //2026-12-25 に実測。画面で「'001」「'=abc」と打ったセルは、グリッドでも、数式のまま読む要求 (FORMULA) でも、アポストロフィの無い文字 (001・=abc) で返る
            //(書式なしテキストのセルに 001 と打ったもの・USER_ENTERED で '001 を書いたもの・RAW で 001 を書いたものも同じ)。モックでは、文字のセルがその形
            Append("Add", "[\"001\",\"=abc\"]");

            Assert.That(Text(ReadMarked(Mark(9, 4).Id)!["valueRanges"]![0]!["valueRange"]!["values"]), Is.EqualTo("[[\"001\",\"=abc\"]]"));
            var row = Grid("'Add'!1:10", "values(effectiveValue)")["data"]![0]!["rowData"]![3]!["values"]!;
            Assert.That(Text(row), Is.EqualTo("[{\"effectiveValue\":{\"stringValue\":\"001\"}},{\"effectiveValue\":{\"stringValue\":\"=abc\"}}]"));
        }

        [Test]
        public void 目印の行と見出しの行は1つの要求で読めてフィルターが写る()
        {
            //2026-12-23 に実測。目印のフィルターと範囲のフィルター (gridRange) を一緒に送ると、要素ごとに、合ったフィルターが dataFilters に写る。
            //要素の順は、要求の順と決まっていない (実物で、どちらの順も見た)。合う目印が無ければ、範囲の要素だけが返る
            var id = Mark(9, 3).Id;
            var header = JsonNode.Parse("{\"gridRange\":{\"sheetId\":9,\"startRowIndex\":0,\"endRowIndex\":1}}")!;
            JsonNode? Read(JsonNode lookup) => Send("POST", Root + "/values:batchGetByDataFilter",
                new JsonObject { ["dataFilters"] = new JsonArray(lookup, header.DeepClone()), ["majorDimension"] = "ROWS", ["valueRenderOption"] = "FORMULA" });

            var ranges = Read(Lookup(id))!["valueRanges"]!.AsArray();
            Assert.That(ranges.Select(e => Text(e)).OrderBy(e => e, StringComparer.Ordinal), Is.EqualTo(new[]
            {
                "{\"valueRange\":{\"range\":\"Add!A1:Z1\",\"majorDimension\":\"ROWS\",\"values\":[[\"Key\",\"B\",\"C\",\"D\",\"E\",\"F\"]]},\"dataFilters\":[{\"gridRange\":{\"sheetId\":9,\"startRowIndex\":0,\"endRowIndex\":1}}]}",
                "{\"valueRange\":{\"range\":\"Add!A3:Z3\",\"majorDimension\":\"ROWS\",\"values\":[[\"a2\",\"b\",1,2,3,4]]},\"dataFilters\":[{\"developerMetadataLookup\":{\"metadataId\":" + id + "}}]}",
            }));

            var missing = Read(Lookup(987654))!["valueRanges"]!.AsArray();
            Assert.That(missing, Has.Count.EqualTo(1));
            Assert.That(missing[0]!["dataFilters"]![0]!["gridRange"], Is.Not.Null);
        }

        [Test]
        public void 読むだけのトークンでは目印で指す読み出しと目印のGETは403()
        {
            //REQ-01 の 35 (D35b・D35d。2026-12-21 に実測)。グリッドの読み出し (D35a) は通る。コードがこの 2 つを送るのは AllowWrite=true (読み書きのスコープ) のときだけ
            var id = Mark(9, 2).Id;
            var readOnly = "Bearer " + RequestToken(MockGoogleWorkspace.ReadOnlyScope)!["access_token"]!.GetValue<string>();

            SendAs(readOnly, "GET", Root, null, ("ranges", "'Add'!1:10"), ("fields", "sheets(data(rowData(values(effectiveValue))))"));
            Assert.That(_status, Is.EqualTo(200));
            var byFilter = SendAs(readOnly, "POST", Root + "/values:batchGetByDataFilter", JsonNode.Parse(
                "{\"dataFilters\":[{\"developerMetadataLookup\":{\"metadataId\":" + id + "}}],\"majorDimension\":\"ROWS\",\"valueRenderOption\":\"FORMULA\"}"));
            AssertError(byFilter, 403, "PERMISSION_DENIED", "Request had insufficient authentication scopes.");
            var get = SendAs(readOnly, "GET", Root + "/developerMetadata/" + id);
            AssertError(get, 403, "PERMISSION_DENIED", "Request had insufficient authentication scopes.");

            //読み書きのスコープでは、どちらも通る
            Send("GET", Root + "/developerMetadata/" + id);
            Assert.That(_status, Is.EqualTo(200));
        }
    }
}
