using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.SystemSettings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>偽物の HTTP で、トークン (JWT) の作り方と持ち回り・やり直し・エラーの分類と文言を確かめる。</summary>
    public class ConnectionTest
    {
        const string Host = "sheets.example.test";
        const string TokenHost = "oauth.example.test";
        const string SheetsJson = "{\"sheets\":[{\"properties\":{\"sheetId\":101,\"title\":\"Projects\",\"gridProperties\":{\"rowCount\":10}}}]}";

        List<TimeSpan> _delays = null!;
        DateTimeOffset _now;

        [SetUp]
        public void SetUp()
        {
            _delays = new();
            _now = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
        }

        GoogleSheetsConnection Create(FakeHandler fake, bool allowWrite = false)
        {
            var connectionString = TestKeys.ConnectionString(
                ("Provider", "GoogleSheets"), ("SpreadsheetId", "sheet-1"), ("Sheets", "Projects:101:ProjectId"),
                ("ServiceAccountEmail", TestKeys.Email), ("PrivateKey", TestKeys.PrivateKeyEscaped), ("AllowWrite", allowWrite ? "true" : "false"),
                ("ApiUrl", "https://" + Host + "/"), ("TokenUrl", "https://" + TokenHost + "/token"));
            var settings = GoogleSheetsConnectionSettings.FromDataSource(new DataSource { Name = "GS", ConnectionString = connectionString })!;
            return new GoogleSheetsConnection(settings, fake)
            {
                Delay = (e, _) =>
                {
                    _delays.Add(e);
                    return Task.CompletedTask;
                },
                Now = () => _now,
            };
        }

        static bool IsToken(FakeRequest request) => request.Uri.Host == TokenHost;

        static FakeHandler Fake(Func<FakeRequest, int, HttpResponseMessage> api)
        {
            var apiIndex = 0;
            return new FakeHandler((request, _) => IsToken(request) ? FakeHandler.Token() : api(request, apiIndex++));
        }

        static void AssertNoSecret(Exception e)
        {
            for (Exception? x = e; x != null; x = x.InnerException)
            {
                Assert.That(x.Message, Does.Not.Contain(TestKeys.KeyFragment[..16]));
                Assert.That(x.Message, Does.Not.Contain(Host).And.Not.Contain(TokenHost));
                Assert.That(x.Message, Does.Not.Contain("fake-token"));
            }
        }

        static JsonObject DecodePart(string part)
        {
            var s = part.Replace('-', '+').Replace('_', '/');
            return JsonNode.Parse(Convert.FromBase64String(s + new string('=', (4 - s.Length % 4) % 4)))!.AsObject();
        }

        [TestCase(false, "https://www.googleapis.com/auth/spreadsheets.readonly")]
        [TestCase(true, "https://www.googleapis.com/auth/spreadsheets")]
        public async Task トークンはサービスアカウントのJWTで取る(bool allowWrite, string scope)
        {
            var fake = Fake((_, _) => FakeHandler.Json(HttpStatusCode.OK, SheetsJson));
            await Create(fake, allowWrite).GetSheetsAsync();

            var token = fake.Requests[0];
            Assert.That(token.Method, Is.EqualTo(HttpMethod.Post));
            Assert.That(token.Uri.ToString(), Is.EqualTo("https://" + TokenHost + "/token"));
            Assert.That(token.ContentType, Is.EqualTo("application/x-www-form-urlencoded"));
            var form = token.Body.Split('&').Select(e => e.Split('=')).ToDictionary(e => e[0], e => Uri.UnescapeDataString(e[1]));
            Assert.That(form["grant_type"], Is.EqualTo("urn:ietf:params:oauth:grant-type:jwt-bearer"));
            var parts = form["assertion"].Split('.');
            Assert.That(DecodePart(parts[0]).ToJsonString(), Is.EqualTo("{\"alg\":\"RS256\",\"typ\":\"JWT\"}"));
            var payload = DecodePart(parts[1]);
            Assert.That(payload["iss"]!.GetValue<string>(), Is.EqualTo(TestKeys.Email));
            Assert.That(payload["scope"]!.GetValue<string>(), Is.EqualTo(scope));
            Assert.That(payload["aud"]!.GetValue<string>(), Is.EqualTo("https://" + TokenHost + "/token"));
            Assert.That(payload["iat"]!.GetValue<long>(), Is.EqualTo(_now.ToUnixTimeSeconds()));
            Assert.That(payload["exp"]!.GetValue<long>(), Is.EqualTo(_now.ToUnixTimeSeconds() + 3600));
            var signature = Convert.FromBase64String(parts[2].Replace('-', '+').Replace('_', '/') + new string('=', (4 - parts[2].Length % 4) % 4));
            Assert.That(TestKeys.PublicKey.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), Is.True);

            var api = fake.Requests[1];
            Assert.That(api.Authorization, Is.EqualTo("Bearer fake-token"));
            Assert.That(api.Uri.GetLeftPart(UriPartial.Path), Is.EqualTo("https://" + Host + "/v4/spreadsheets/sheet-1"));
        }

        [Test]
        public async Task トークンは期限の5分前まで持ち回る()
        {
            var fake = Fake((_, _) => FakeHandler.Json(HttpStatusCode.OK, SheetsJson));
            var connection = Create(fake);

            await connection.GetSheetsAsync();
            _now = _now.AddMinutes(54);
            await connection.GetSheetsAsync();
            Assert.That(connection.TokenRequestCount, Is.EqualTo(1));

            _now = _now.AddMinutes(2);
            await connection.GetSheetsAsync();
            Assert.That(connection.TokenRequestCount, Is.EqualTo(2));
        }

        [Test]
        public async Task 認証の401はトークンを取り直して1回だけ送り直す()
        {
            var fake = Fake((_, i) => i == 0 ? FakeHandler.Error(HttpStatusCode.Unauthorized, "expired", "UNAUTHENTICATED") : FakeHandler.Json(HttpStatusCode.OK, SheetsJson));
            var connection = Create(fake);

            Assert.That(await connection.GetSheetsAsync(), Has.Count.EqualTo(1));
            Assert.That(connection.TokenRequestCount, Is.EqualTo(2));

            var always = Fake((_, _) => FakeHandler.Error(HttpStatusCode.Unauthorized, "expired", "UNAUTHENTICATED"));
            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(always).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Authentication));
            Assert.That(always.Requests.Count(r => !IsToken(r)), Is.EqualTo(2));
        }

        [Test]
        public async Task 読み出しの429はRetryAfterを待って送り直す()
        {
            var fake = Fake((_, i) => i == 0 ? FakeHandler.Error((HttpStatusCode)429, "quota", "RESOURCE_EXHAUSTED", 7) : FakeHandler.Json(HttpStatusCode.OK, SheetsJson));

            await Create(fake).GetSheetsAsync();

            Assert.That(_delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(7) }));
        }

        //実物の Sheets API の、割り当ての 429 の本文 (2026-12-22 の実測の形。番号と時刻は作り物)。Retry-After は付かない
        static string QuotaJson(string unit = "1/min/{project}/{user}", string kind = "Read")
            => "{\"error\":{\"code\":429,\"message\":\"Quota exceeded for quota metric '" + kind + " requests' and limit '" + kind + " requests per minute per user' of service 'sheets.googleapis.com' for consumer 'project_number:100000000001'.\"," +
               "\"status\":\"RESOURCE_EXHAUSTED\",\"details\":[{\"@type\":\"type.googleapis.com/google.rpc.ErrorInfo\",\"reason\":\"RATE_LIMIT_EXCEEDED\",\"domain\":\"googleapis.com\"," +
               "\"metadata\":{\"quota_metric\":\"sheets.googleapis.com/read_requests\",\"quota_unit\":\"" + unit + "\",\"quota_limit_value\":\"60\",\"service\":\"sheets.googleapis.com\"}}," +
               "{\"@type\":\"type.googleapis.com/google.rpc.Help\",\"links\":[{\"description\":\"Request a higher quota limit.\",\"url\":\"https://cloud.google.com/docs/quotas/help/request_increase\"}]}]}}";

        static void AssertBetween(TimeSpan actual, double from, double to)
            => Assert.That(actual.TotalSeconds, Is.GreaterThanOrEqualTo(from).And.LessThan(to));

        [Test]
        public async Task 一分ごとの割り当ての429は長めに待って送り直す()
        {
            var fake = Fake((_, i) => i < 2 ? FakeHandler.Json((HttpStatusCode)429, QuotaJson()) : FakeHandler.Json(HttpStatusCode.OK, SheetsJson));

            await Create(fake).GetSheetsAsync();

            //ふつうの間隔 (1・2 秒) でなく、4・8 秒 (+ 1 秒までのゆらぎ)
            Assert.That(_delays, Has.Count.EqualTo(2));
            AssertBetween(_delays[0], 4, 5);
            AssertBetween(_delays[1], 8, 9);
        }

        [Test]
        public void 一分ごとの割り当ての429が続けば4回送って案内つきのエラー()
        {
            var fake = Fake((_, _) => FakeHandler.Json((HttpStatusCode)429, QuotaJson()));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake).GetSheetsAsync())!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            Assert.That((int?)e.StatusCode, Is.EqualTo(429));
            Assert.That(fake.Requests.Count(r => !IsToken(r)), Is.EqualTo(4));
            Assert.That(_delays, Has.Count.EqualTo(3));
            AssertBetween(_delays[2], 16, 17);
            //Google の文言 (どの割り当てか) の後に、待てば直ることの案内。読み出しなので「処理されていない」は言わない
            Assert.That(e.Message, Does.Contain("Quota exceeded for quota metric 'Read requests'").And.Contain("(HTTP 429, RESOURCE_EXHAUSTED)"));
            Assert.That(e.Message, Does.Contain("A per-minute quota of the Google API was exceeded").And.Contain("Wait about a minute and try again"));
            Assert.That(e.Message, Does.Not.Contain("was not processed"));
        }

        [Test]
        public void 書き込みの一分ごとの割り当ての429は処理されていないと伝える()
        {
            var fake = Fake((_, _) => FakeHandler.Json((HttpStatusCode)429, QuotaJson(kind: "Write")));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake, true).DeleteRowAnchorAsync(1))!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            Assert.That(fake.Requests.Count(r => !IsToken(r)), Is.EqualTo(4));
            Assert.That(e.Message, Does.Contain("A per-minute quota of the Google API was exceeded").And.Contain("This request was not processed."));
        }

        [Test]
        public async Task 位置で書く要求の429は待つだけで同じ要求を送り直さない()
        {
            //行を消す・行に書く・行を足す要求は、書く先が、先に読んだ位置で決まる。待っている間にタブが変わると、同じ要求は別の所に書くので、
            //待った後は、呼ぶ側 (コネクター) が確かめ直してから送り直す
            var fake = Fake((_, _) => FakeHandler.Json((HttpStatusCode)429, QuotaJson(kind: "Write")));
            var connection = Create(fake, true);

            Assert.That(await connection.DeleteAnchoredRowAsync(101, 1, 2), Is.Null);
            Assert.That(await connection.UpdateAnchoredRowAsync("Projects", 1, new JsonArray("x")), Is.Null);
            Assert.That(await connection.AppendAsync("Projects", "Projects", new JsonArray("x")), Is.False);

            Assert.That(fake.Requests.Count(r => !IsToken(r)), Is.EqualTo(3));
            Assert.That(_delays.Select(d => (int)d.TotalSeconds), Is.EqualTo(new[] { 4, 4, 4 }));

            //やり直しの回数は、呼ぶ側が数える。2 回目・3 回目は長く待ち、4 回目に断られたら、待たずに、ふつうの書き込みと同じ文言で終わる
            _delays.Clear();
            Assert.That(await connection.DeleteAnchoredRowAsync(101, 1, 2, attempt: 2), Is.Null);
            Assert.That(await connection.DeleteAnchoredRowAsync(101, 1, 2, attempt: 3), Is.Null);
            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connection.DeleteAnchoredRowAsync(101, 1, 2, attempt: 4))!;
            Assert.That(_delays.Select(d => (int)d.TotalSeconds), Is.EqualTo(new[] { 8, 16 }));
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            Assert.That(e.Message, Does.Contain("A per-minute quota of the Google API was exceeded").And.Contain("This request was not processed."));
        }

        //更新の応答 (includeValuesInResponse つき。実測の形): 書いた行の全体が updatedData に入る
        const string UpdatedJson = "{\"spreadsheetId\":\"sheet-1\",\"totalUpdatedRows\":1,\"totalUpdatedColumns\":1,\"totalUpdatedCells\":1,\"totalUpdatedSheets\":1," +
            "\"responses\":[{\"updatedRange\":\"Projects!A2\",\"updatedRows\":1,\"updatedColumns\":1,\"updatedCells\":1,\"dataFilter\":{\"developerMetadataLookup\":{\"metadataId\":1}}," +
            "\"updatedData\":{\"range\":\"Projects!A2:Z2\",\"majorDimension\":\"ROWS\",\"values\":[[\"x\"]]}}]}";

        static bool IsRowWrite(FakeRequest request) => request.Method == HttpMethod.Post && !IsToken(request);

        [Test]
        public async Task 位置で書く要求は持っているトークンが切れていたら取りに行かずに戻る()
        {
            //トークンの口が失敗すると、取り直しで待つ (数秒〜数分)。待った後に、確かめ直さずに送ると、429 で待った後に同じ要求を送り直すのと同じ形になる。
            //切れていたら、取りに行かずに戻り、呼ぶ側 (コネクター) が確かめ直してから送り直す (取り直すのは、その読み出し)
            var fake = Fake((request, _) => FakeHandler.Json(HttpStatusCode.OK, IsRowWrite(request) ? UpdatedJson : SheetsJson));
            var connection = Create(fake, true);
            await connection.GetSheetsAsync();

            //持ち回りの期限 (本当の期限の 5 分前) を過ぎても、本当の期限までは、持っているトークンで送る (取り直さない)
            _now = _now.AddMinutes(57);
            Assert.That((await connection.UpdateAnchoredRowAsync("Projects", 1, new JsonArray("x")))?.Updated, Is.EqualTo(1));
            Assert.That(connection.TokenRequestCount, Is.EqualTo(1));

            //本当の期限を過ぎたら、送らずに戻る
            _now = _now.AddMinutes(4);
            Assert.That(await connection.UpdateAnchoredRowAsync("Projects", 1, new JsonArray("x")), Is.Null);
            Assert.That(await connection.DeleteAnchoredRowAsync(101, 1, 2), Is.Null);
            Assert.That(await connection.AppendAsync("Projects", "Projects", new JsonArray("x")), Is.False);
            Assert.That(fake.Requests.Count(IsRowWrite), Is.EqualTo(1));
            Assert.That(connection.TokenRequestCount, Is.EqualTo(1));
            Assert.That(_delays, Is.Empty);

            //回数を使い切っていたら、送らずに、何も書いていないことを伝える
            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connection.UpdateAnchoredRowAsync("Projects", 1, new JsonArray("x"), attempt: 4))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            Assert.That(e.Message, Does.Contain("the write was not sent").And.Contain("Nothing was written"));
            AssertNoSecret(e);

            //読み出しが取り直した後は、送る
            await connection.GetSheetsAsync();
            Assert.That((await connection.UpdateAnchoredRowAsync("Projects", 1, new JsonArray("x"), attempt: 2))?.Updated, Is.EqualTo(1));
            Assert.That(connection.TokenRequestCount, Is.EqualTo(2));
        }

        [Test]
        public async Task 位置で書く要求の401はトークンを捨てるだけで同じ要求を送り直さない()
        {
            //ふつうの要求は、401 のとき、トークンを取り直して同じ要求を送り直す。位置で書く要求は、取り直しの間にタブが変わると別の所に書くので、送り直さない
            var fake = Fake((request, _) => IsRowWrite(request) ? FakeHandler.Error(HttpStatusCode.Unauthorized, "expired", "UNAUTHENTICATED") : FakeHandler.Json(HttpStatusCode.OK, SheetsJson));
            var connection = Create(fake, true);
            await connection.GetSheetsAsync();
            int Writes() => fake.Requests.Count(IsRowWrite);

            Assert.That(await connection.DeleteAnchoredRowAsync(101, 1, 2), Is.Null);
            //トークンを捨てたので、次の位置で書く要求は、送らずに戻る (取りにも行かない)
            Assert.That(await connection.AppendAsync("Projects", "Projects", new JsonArray("x")), Is.False);
            Assert.That(Writes(), Is.EqualTo(1));
            Assert.That(connection.TokenRequestCount, Is.EqualTo(1));
            Assert.That(_delays, Is.Empty);

            //回数を使い切っていたら、ふつうの 401 のエラー (取り直して送り直すことは、しない)
            await connection.GetSheetsAsync();
            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connection.UpdateAnchoredRowAsync("Projects", 1, new JsonArray("x"), attempt: 4))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Authentication));
            Assert.That(Writes(), Is.EqualTo(2));
            Assert.That(connection.TokenRequestCount, Is.EqualTo(2));
        }

        [Test]
        public void 一分ごとでない割り当ての429はふつうの間隔で案内を付けない()
        {
            //1 日ごとの割り当ては、30 秒待っても戻らない
            var fake = Fake((_, _) => FakeHandler.Json((HttpStatusCode)429, QuotaJson(unit: "1/d/{project}")));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake).GetSheetsAsync())!;

            Assert.That(_delays, Has.Count.EqualTo(3));
            AssertBetween(_delays[0], 1, 1.25);
            AssertBetween(_delays[2], 4, 4.25);
            Assert.That(e.Message, Does.Not.Contain("per-minute quota"));
        }

        [Test]
        public async Task 割り当ての429でもRetryAfterがあればそれを待つ()
        {
            var fake = Fake((_, i) => i == 0 ? FakeHandler.Json((HttpStatusCode)429, QuotaJson(), 7) : FakeHandler.Json(HttpStatusCode.OK, SheetsJson));

            await Create(fake).GetSheetsAsync();

            Assert.That(_delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(7) }));
        }

        [Test]
        public void RetryAfterが長すぎれば待たずにエラー()
        {
            var fake = Fake((_, _) => FakeHandler.Error((HttpStatusCode)429, "quota", "RESOURCE_EXHAUSTED", 120));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            Assert.That(_delays, Is.Empty);
        }

        [Test]
        public void 読み出しの5xxは4回まで送ってエラー()
        {
            var fake = Fake((_, _) => FakeHandler.Error(HttpStatusCode.ServiceUnavailable, "down", "UNAVAILABLE"));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            Assert.That(fake.Requests.Count(r => !IsToken(r)), Is.EqualTo(4));
            AssertNoSecret(e);
        }

        [Test]
        public void 読み出しの通信の失敗は送り直す()
        {
            var fake = Fake((_, i) => i < 2 ? throw new HttpRequestException("reset") : FakeHandler.Json(HttpStatusCode.OK, SheetsJson));

            Assert.DoesNotThrowAsync(() => Create(fake).GetSheetsAsync());
            Assert.That(fake.Requests.Count(r => !IsToken(r)), Is.EqualTo(3));
        }

        [Test]
        public void 書き込みの5xxは結果不明で送り直さない()
        {
            var fake = Fake((_, _) => FakeHandler.Error(HttpStatusCode.ServiceUnavailable, "down", "UNAVAILABLE"));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake, true).DeleteAnchoredRowAsync(101, 1, 2))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
            Assert.That(fake.Requests.Count(r => !IsToken(r)), Is.EqualTo(1));
        }

        [Test]
        public void 書き込みの応答が届かなければ結果不明で送り直さない()
        {
            var fake = Fake((_, _) => throw new HttpRequestException("reset"));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake, true).DeleteAnchoredRowAsync(101, 1, 2))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
            Assert.That(fake.Requests.Count(r => !IsToken(r)), Is.EqualTo(1));
        }

        [Test]
        public void 書き込みでもつながる前の失敗は結果不明にしない()
        {
            var fake = Fake((_, _) => throw new HttpRequestException(HttpRequestError.ConnectionError, "refused"));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake, true).DeleteAnchoredRowAsync(101, 1, 2))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
        }

        //目印の行を消した応答 (1 つ目の要求が、その行にあった目印を外している)
        const string DeletedAnchoredRowJson = "{\"replies\":[{\"deleteDeveloperMetadata\":{\"deletedDeveloperMetadata\":[{\"metadataId\":1}]}},{\"createDeveloperMetadata\":{}},{}]}";

        [Test]
        public async Task 行を消す要求は目印を外して付け直してから消す形で外した目印が無ければfalse()
        {
            var fake = Fake((_, i) => FakeHandler.Json(HttpStatusCode.OK, i == 0 ? DeletedAnchoredRowJson : "{\"replies\":[{\"deleteDeveloperMetadata\":{}},{\"createDeveloperMetadata\":{}},{}]}"));
            var connection = Create(fake, true);

            Assert.That(await connection.DeleteAnchoredRowAsync(101, 77, 6), Is.True);
            //目印がもう無かった (ほかの人が同じ行を消した) ときは、外した目印が無い
            Assert.That(await connection.DeleteAnchoredRowAsync(101, 77, 6), Is.False);

            var requests = System.Text.Json.Nodes.JsonNode.Parse(fake.Requests.First(r => !IsToken(r)).Body)!["requests"]!.AsArray();
            Assert.That(requests, Has.Count.EqualTo(3));
            const string row = "{\"dimensionRange\":{\"sheetId\":101,\"dimension\":\"ROWS\",\"startIndex\":5,\"endIndex\":6}}";
            Assert.That(requests[0]!["deleteDeveloperMetadata"]!["dataFilter"]!["developerMetadataLookup"]!.ToJsonString(),
                Is.EqualTo("{\"metadataId\":77,\"metadataLocation\":" + row + ",\"locationMatchingStrategy\":\"EXACT_LOCATION\"}"));
            var created = requests[1]!["createDeveloperMetadata"]!["developerMetadata"]!;
            Assert.That(created["metadataId"]!.GetValue<long>(), Is.EqualTo(77));
            Assert.That(created["metadataKey"]!.GetValue<string>(), Is.EqualTo("codeer.lowcode.row"));
            Assert.That(created["location"]!.ToJsonString(), Is.EqualTo(row));
            Assert.That(created["visibility"]!.GetValue<string>(), Is.EqualTo("PROJECT"));
            Assert.That(requests[2]!["deleteDimension"]!["range"]!.ToJsonString(), Is.EqualTo("{\"sheetId\":101,\"dimension\":\"ROWS\",\"startIndex\":5,\"endIndex\":6}"));
        }

        [Test]
        public void 行を消した応答から消した行が分からなければ結果不明()
        {
            var fake = Fake((_, _) => FakeHandler.Json(HttpStatusCode.OK, "{}"));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake, true).DeleteAnchoredRowAsync(101, 1, 2))!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
        }

        [TestCase("")]
        [TestCase("{}")]
        [TestCase("{\"totalUpdatedCells\":\"x\"}")]
        public void 更新の応答から書けたかが分からなければ結果不明(string response)
        {
            var fake = Fake((_, _) => FakeHandler.Json(HttpStatusCode.OK, response));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake, true).UpdateAnchoredRowAsync("Projects", 77, new JsonArray("x")))!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
        }

        [Test]
        public async Task 合う目印が無い更新の応答は0()
        {
            //実測の形: 200 で spreadsheetId だけ
            var fake = Fake((_, _) => FakeHandler.Json(HttpStatusCode.OK, "{\"spreadsheetId\":\"sheet-1\"}"));

            Assert.That((await Create(fake, true).UpdateAnchoredRowAsync("Projects", 77, new JsonArray("x")))?.Updated, Is.EqualTo(0));
        }

        [Test]
        public void 同じスプレッドシートへの書き込みは接続が別でも同じ錠で1つずつにする()
        {
            static GoogleSheetsConnection New(string name, string spreadsheetId, string sheets, string apiUrl = "https://" + Host + "/")
                => new(GoogleSheetsConnectionSettings.FromDataSource(new DataSource
                {
                    Name = name,
                    ConnectionString = TestKeys.ConnectionString(("Provider", "GoogleSheets"), ("SpreadsheetId", spreadsheetId), ("Sheets", sheets),
                        ("ServiceAccountEmail", TestKeys.Email), ("PrivateKey", TestKeys.PrivateKeyEscaped), ("AllowWrite", "true"), ("ApiUrl", apiUrl), ("TokenUrl", "https://" + TokenHost + "/token")),
                })!);
            var connection = New("A", "book-1", "Projects:101:ProjectId");

            Assert.That(New("B", "book-1", "Items:101:ProjectId,Requests:102:OperationId").WriteLock, Is.SameAs(connection.WriteLock));
            Assert.That(New("A", "book-2", "Projects:101:ProjectId").WriteLock, Is.Not.SameAs(connection.WriteLock));
            Assert.That(New("A", "book-1", "Projects:101:ProjectId", "https://other.example.test/").WriteLock, Is.Not.SameAs(connection.WriteLock));
        }

        [Test]
        public async Task 書き込みの429は送り直す()
        {
            //書く先が位置で決まらない書き込み (目印を外す要求)。位置で書く要求は、送り直さない (位置で書く要求の429は待つだけで同じ要求を送り直さない)
            var fake = Fake((_, i) => i == 0 ? FakeHandler.Error((HttpStatusCode)429, "quota", "RESOURCE_EXHAUSTED") : FakeHandler.Json(HttpStatusCode.OK, "{\"replies\":[{}]}"));

            await Create(fake, true).DeleteRowAnchorAsync(1);

            var writes = fake.Requests.Where(r => !IsToken(r)).ToList();
            Assert.That(writes, Has.Count.EqualTo(2));
            Assert.That(writes[0].Body, Is.EqualTo(writes[1].Body));
            Assert.That(writes[0].Uri.AbsolutePath, Is.EqualTo("/v4/spreadsheets/sheet-1:batchUpdate"));
            Assert.That(writes[0].ContentType, Is.EqualTo("application/json"));
        }

        [Test]
        public async Task 既定の送信は応答をgzipで求めて展開する()
        {
            //偽物の HTTP (FakeHandler) を渡さずに、既定の送信 (SocketsHttpHandler) で確かめる。相手は、このテストの中で立てるループバックのサーバー (gzip で返す)。
            //実物の Google は、Accept-Encoding: gzip を付けると gzip で返す (2026-12-18 の実測)
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            await using var app = builder.Build();
            var accepted = new System.Collections.Concurrent.ConcurrentQueue<(string Path, string AcceptEncoding)>();
            app.Run(async context =>
            {
                accepted.Enqueue((context.Request.Path, context.Request.Headers.AcceptEncoding.ToString()));
                var json = context.Request.Path == "/token" ? "{\"access_token\":\"fake-token\",\"expires_in\":3599,\"token_type\":\"Bearer\"}" : SheetsJson;
                context.Response.ContentType = "application/json; charset=UTF-8";
                context.Response.Headers.ContentEncoding = "gzip";
                await using var gzip = new GZipStream(context.Response.Body, CompressionLevel.Fastest, leaveOpen: true);
                await gzip.WriteAsync(Encoding.UTF8.GetBytes(json));
            });
            await app.StartAsync();
            var url = app.Urls.Single().TrimEnd('/');
            var connectionString = TestKeys.ConnectionString(
                ("Provider", "GoogleSheets"), ("SpreadsheetId", "sheet-1"), ("Sheets", "Projects:101:ProjectId"),
                ("ServiceAccountEmail", TestKeys.Email), ("PrivateKey", TestKeys.PrivateKeyEscaped),
                ("ApiUrl", url + "/"), ("TokenUrl", url + "/token"));
            var connection = new GoogleSheetsConnection(GoogleSheetsConnectionSettings.FromDataSource(new DataSource { Name = "GS", ConnectionString = connectionString })!, null);

            var sheets = await connection.GetSheetsAsync();

            Assert.That(sheets.Single().Title, Is.EqualTo("Projects"));
            Assert.That(accepted.Select(e => e.Path), Is.EqualTo(new[] { "/token", "/v4/spreadsheets/sheet-1" }));
            Assert.That(accepted.Select(e => e.AcceptEncoding), Has.All.EqualTo("gzip"));
            await app.StopAsync();
        }

        //既定の送信 (SocketsHttpHandler) に、gzip と名乗る展開できない本文を返すループバックのサーバー。トークンの口だけは正しく返す
        static async Task<(WebApplication App, string Url, System.Collections.Concurrent.ConcurrentQueue<string> Paths)> StartBrokenGzipServerAsync()
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            var app = builder.Build();
            var paths = new System.Collections.Concurrent.ConcurrentQueue<string>();
            app.Run(async context =>
            {
                paths.Enqueue(context.Request.Path);
                context.Response.ContentType = "application/json; charset=UTF-8";
                if (context.Request.Path == "/token")
                {
                    await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes("{\"access_token\":\"fake-token\",\"expires_in\":3599,\"token_type\":\"Bearer\"}"));
                    return;
                }
                context.Response.Headers.ContentEncoding = "gzip";
                await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes("this is not a gzip stream, but the header says it is"));
            });
            await app.StartAsync();
            return (app, app.Urls.Single().TrimEnd('/'), paths);
        }

        GoogleSheetsConnection CreateForLoopback(string url, bool allowWrite)
        {
            var connectionString = TestKeys.ConnectionString(
                ("Provider", "GoogleSheets"), ("SpreadsheetId", "sheet-1"), ("Sheets", "Projects:101:ProjectId"),
                ("ServiceAccountEmail", TestKeys.Email), ("PrivateKey", TestKeys.PrivateKeyEscaped), ("AllowWrite", allowWrite ? "true" : "false"),
                ("ApiUrl", url + "/"), ("TokenUrl", url + "/token"));
            return new GoogleSheetsConnection(GoogleSheetsConnectionSettings.FromDataSource(new DataSource { Name = "GS", ConnectionString = connectionString })!, null)
            {
                Delay = (e, _) =>
                {
                    _delays.Add(e);
                    return Task.CompletedTask;
                },
            };
        }

        [Test]
        public async Task 展開できないgzipの応答は読み出しなら送り直してから失敗にする()
        {
            //展開の失敗は InvalidDataException (HttpRequestException でも IOException でもない)。通信の失敗と同じに扱う
            var (app, url, paths) = await StartBrokenGzipServerAsync();
            await using var _ = app;

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => CreateForLoopback(url, false).GetSheetsAsync())!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            Assert.That(paths.Count(p => p != "/token"), Is.EqualTo(4));
            AssertNoSecret(e);
            await app.StopAsync();
        }

        [Test]
        public async Task 展開できないgzipの応答は書き込みなら結果不明で送り直さない()
        {
            //応答が返っているので、Google は要求を受け取っている。書けたかどうかは分からない
            var (app, url, paths) = await StartBrokenGzipServerAsync();
            await using var _ = app;

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => CreateForLoopback(url, true).DeleteAnchoredRowAsync(101, 1, 2))!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
            Assert.That(paths.Count(p => p != "/token"), Is.EqualTo(1));
            AssertNoSecret(e);
            await app.StopAsync();
        }

        //手前のプロキシのエラーのページなど (Google の応答は UTF-8)。.NET は、知らない charset の本文を文字にするときに InvalidOperationException を投げる
        [TestCase("Shift_JIS")]
        [TestCase("no-such-charset")]
        public void 知らないcharsetの応答でもHTTPの状態で分類する(string charset)
        {
            HttpResponseMessage Html(HttpStatusCode status)
            {
                var content = new ByteArrayContent(Encoding.ASCII.GetBytes("<html>proxy error</html>"));
                content.Headers.TryAddWithoutValidation("Content-Type", "text/html; charset=" + charset);
                return new HttpResponseMessage(status) { Content = content };
            }

            //書き込みの 5xx は、送り直さずに結果不明
            var write = Fake((_, _) => Html(HttpStatusCode.BadGateway));
            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(write, true).DeleteRowAnchorAsync(1, false))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.WriteResultUnknown));
            Assert.That(write.Requests.Count(r => !IsToken(r)), Is.EqualTo(1));

            //読み出しの 5xx は、やり直した後に失敗
            var read = Fake((_, _) => Html(HttpStatusCode.BadGateway));
            e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(read).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            Assert.That(read.Requests.Count(r => !IsToken(r)), Is.EqualTo(4));

            //403 は、権限が無い
            var forbidden = Fake((_, _) => Html(HttpStatusCode.Forbidden));
            e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(forbidden).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Forbidden));

            //トークンの口
            var token = new FakeHandler((_, _) => Html(HttpStatusCode.BadGateway));
            e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(token).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.ServiceUnavailable));
            //待てば直る失敗に、鍵を確かめる案内を付けない
            Assert.That(e.Message, Does.Contain("could not sign in").And.Contain("Try again later").And.Not.Contain("private key"));
        }

        //絵文字を途中で切る数式の結果のような、.NET が文字に直せない文字 (片割れのサロゲートのエスケープ) が、応答にあるとき。モックは、この形を返せない
        [Test]
        public async Task 文字に直せないセルのある表は型の推定は通り読み出しは行と列を示して断る()
        {
            //手で入れた値のセル (userEnteredValue がある。無いと、配列数式の流し込み先に見える)
            static string Cell(string text) => "{\"effectiveValue\":{\"stringValue\":\"" + text + "\"},\"userEnteredValue\":{\"stringValue\":\"" + text + "\"}}";
            var grid = "{\"sheets\":[{\"properties\":{\"sheetId\":101,\"title\":\"Projects\",\"gridProperties\":{\"rowCount\":3,\"frozenRowCount\":1}},\"data\":[{\"rowData\":[" +
                "{\"values\":[" + Cell("ProjectId") + "," + Cell("Name") + "]}," +
                "{\"values\":[" + Cell("P1") + "," + Cell("ab\\ud83d") + "]}]}]}]}";
            var connection = Create(Fake((_, _) => FakeHandler.Json(HttpStatusCode.OK, grid)));

            var definition = await connection.GetTableDefinitionAsync("Projects");
            Assert.That(definition.FindColumn("Name")!.Type, Is.EqualTo(SheetsColumnType.String));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => connection.ReadTableAsync(definition))!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.InvalidRequest));
            Assert.That(e.Message, Does.Contain("row 2").And.Contain("column 'Name'").And.Contain("cannot be read"));
        }

        [Test]
        public void リダイレクトには従わない()
        {
            var fake = Fake((_, _) =>
            {
                var response = new HttpResponseMessage(HttpStatusCode.Found);
                response.Headers.Location = new Uri("https://elsewhere.example.test/");
                return response;
            });

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake).GetSheetsAsync())!;
            Assert.That(e.Message, Does.Contain("Redirects are not followed"));
            Assert.That(fake.Requests.Count(r => !IsToken(r)), Is.EqualTo(1));
        }

        [Test]
        public void トークンの取得の失敗は認証のエラーで鍵を文言に出さない()
        {
            var fake = new FakeHandler((request, _) => IsToken(request)
                ? FakeHandler.Json(HttpStatusCode.BadRequest, "{\"error\":\"invalid_grant\",\"error_description\":\"Invalid JWT Signature.\"}")
                : FakeHandler.Json(HttpStatusCode.OK, SheetsJson));

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Authentication));
            Assert.That(e.Message, Does.Contain("Invalid JWT Signature").And.Contain("invalid_grant").And.Contain("Check the service account e-mail address and private key"));
            Assert.That(e.ErrorStatus, Is.EqualTo("invalid_grant"));
            Assert.That(fake.Requests.Where(r => !IsToken(r)), Is.Empty);
            AssertNoSecret(e);
        }

        [Test]
        public void 権限と無い対象のエラーの分類()
        {
            var forbidden = Fake((_, _) => FakeHandler.Error(HttpStatusCode.Forbidden, "The caller does not have permission", "PERMISSION_DENIED"));
            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(forbidden).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Forbidden));
            Assert.That(e.ErrorStatus, Is.EqualTo("PERMISSION_DENIED"));
            Assert.That(e.Message, Does.Contain("The caller does not have permission"));
            AssertNoSecret(e);

            var notFound = Fake((_, _) => FakeHandler.Error(HttpStatusCode.NotFound, "Requested entity was not found.", "NOT_FOUND"));
            Assert.That(Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(notFound).GetSheetsAsync())!.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.NotFound));
        }

        //Google のトークンの口の断りには、error がある。無い応答 (TokenUrl の誤りの 404・途中のプロキシのページ) に、鍵を確かめる案内を付けない
        [Test]
        public void トークンの口の応答がGoogleのものでなければ鍵でなくTokenUrlを案内する()
        {
            var fake = new FakeHandler((_, _) => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("<html>Not Found</html>", Encoding.UTF8, "text/html") });

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake).GetSheetsAsync())!;
            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Authentication));
            Assert.That(e.Message, Does.Contain("could not sign in").And.Contain("HTTP 404").And.Contain("TokenUrl").And.Not.Contain("private key"));
            Assert.That(fake.Requests, Has.Count.EqualTo(1));
            AssertNoSecret(e);
        }

        //API の要求と同じ: 言われた時間より早く送り直さない
        [Test]
        public void トークンの口のRetryAfterが長すぎれば待たずにエラー()
        {
            var fake = new FakeHandler((request, _) => IsToken(request)
                ? FakeHandler.Json((HttpStatusCode)429, "{\"error\":\"rate_limit_exceeded\"}", 120)
                : FakeHandler.Json(HttpStatusCode.OK, SheetsJson));

            Assert.ThrowsAsync<GoogleWorkspaceException>(() => Create(fake).GetSheetsAsync());

            Assert.That(_delays, Is.Empty);
            Assert.That(fake.Requests.Count(IsToken), Is.EqualTo(1));
        }
    }
}
