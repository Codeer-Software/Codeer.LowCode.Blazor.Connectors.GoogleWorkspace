using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using GoogleWorkspace.Mock;
using System.Net;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>Chat アプリの入っている DM・スペースのメンバーの一覧 (通知の宛先の users/数字 を調べる口) を、モックの Chat API と偽物の HTTP で確かめる。</summary>
    public class GoogleChatMembersTest
    {
        const string User1 = "users/100000000000000000001";
        const string User2 = "users/100000000000000000002";
        const string User3 = "users/100000000000000000003";

        MockHarness _h = null!;

        [SetUp]
        public async Task SetUp() => _h = await MockHarness.StartAsync();

        [TearDown]
        public async Task TearDown() => await _h.DisposeAsync();

        static readonly GoogleChatMember[] Expected =
        [
            new(User1, "利用者 A", "spaces/mock-dm-0001", true, ""),
            new(User2, "利用者 B", "spaces/mock-dm-0002", true, ""),
            new(User1, "利用者 A", "spaces/mock-team-0001", false, "案件の連絡"),
            new(User3, "利用者 C", "spaces/mock-team-0001", false, "案件の連絡"),
        ];

        List<MockRequest> ChatRequests => _h.Mock.Requests.Where(e => e.Path.StartsWith("/v1/", StringComparison.Ordinal)).ToList();

        [Test]
        public async Task DMとスペースの人のメンバーを一覧にする()
        {
            var members = await _h.CreateMembers().ListAsync();

            //DM が先、次にスペース。メンバーの居ないスペース (総務) の行は無い
            Assert.That(members, Is.EqualTo(Expected));
            //読むだけ: スペースの一覧と、スペースごとのメンバーの一覧
            Assert.That(ChatRequests.Select(e => e.Method + " " + e.Path), Is.EqualTo(new[]
            {
                "GET /v1/spaces", "GET /v1/spaces/mock-dm-0001/members", "GET /v1/spaces/mock-dm-0002/members",
                "GET /v1/spaces/mock-team-0001/members", "GET /v1/spaces/mock-team-0002/members",
            }));
            Assert.That(ChatRequests.Select(e => e.Query["pageSize"]), Is.All.EqualTo("1000"));
        }

        [Test]
        public void リンクのオリジンと許可するスペースが無い設定でも作れる()
        {
            Assert.DoesNotThrow(() => _h.CreateMembers(e => { e.AllowedLinkOrigins = new(); e.AllowedSpaces = new(); }));
        }

        [Test]
        public void 鍵の無い設定は例外で文言に鍵が出ない()
        {
            var e = Assert.Throws<GoogleWorkspaceException>(() => _h.CreateMembers(s => s.PrivateKey = "-----BEGIN PRIVATE KEY-----\nbroken\n-----END PRIVATE KEY-----"))!;
            Assert.That(e.Message, Does.Not.Contain("broken"));
            Assert.Throws<GoogleWorkspaceException>(() => _h.CreateMembers(s => { s.ServiceAccountEmail = ""; s.PrivateKey = ""; }));
        }

        [Test]
        public async Task 空のページに続きがあっても最後までたどる()
        {
            //実物は、返さないものもページの枠を使うので、空で nextPageToken だけのページを返す (実測)。件数で止めると、後ろのスペースを落とす
            _h.Mock.ChatMaxPageSize = 1;
            _h.Mock.ChatHiddenSlotsAfterEachSpace = 1;

            var members = await _h.CreateMembers().ListAsync();

            Assert.That(members, Is.EqualTo(Expected));
            //スペース 4 つ + 返さない枠 4 つ = 8 ページ
            Assert.That(ChatRequests.Count(e => e.Path == "/v1/spaces"), Is.EqualTo(8));
            //スペースの人のメンバー 2 人 + Chat アプリ自身の枠 = 3 ページ
            Assert.That(ChatRequests.Count(e => e.Path == "/v1/spaces/mock-team-0001/members"), Is.EqualTo(3));
        }

        [Test]
        public async Task 四二九は待ってやり直す()
        {
            _h.Mock.AddFault(new MockFault { Method = "GET", PathContains = "/members", Status = 429, RetryAfterSeconds = 3 });

            var members = await _h.CreateMembers().ListAsync();

            Assert.That(members, Is.EqualTo(Expected));
            Assert.That(_h.Delays, Is.EqualTo(new[] { TimeSpan.FromSeconds(3) }));
        }

        [Test]
        public void 断られたら種類つきの例外()
        {
            _h.Mock.AddFault(new MockFault { Method = "GET", PathContains = "/v1/spaces", Status = 403, Message = "Request had insufficient authentication scopes." });

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => _h.CreateMembers().ListAsync())!;

            Assert.That(e.Kind, Is.EqualTo(GoogleWorkspaceErrorKind.Forbidden));
            Assert.That(e.Message, Does.Contain("Google Chat").And.Contain("HTTP 403"));
        }

        // ---------------------------------------------------------------- 偽物の HTTP (モックが返さない形)

        static GoogleChatMembers Fake(Func<FakeRequest, HttpResponseMessage> api, out FakeHandler handler)
        {
            handler = new FakeHandler((request, _) => request.Uri.Host == "token.example.test" ? FakeHandler.Token() : api(request));
            var settings = new GoogleChatSettings { ServiceAccountEmail = TestKeys.Email, PrivateKey = TestKeys.PrivateKeyPem, ApiUrl = "https://chat.example.test/", TokenUrl = "https://token.example.test/token" };
            return new GoogleChatMembers(settings, handler) { Delay = (_, _) => Task.CompletedTask };
        }

        [Test]
        public async Task アプリと形の合わないメンバーとスペースは入れない()
        {
            const string spaces = """
                { "spaces": [
                  { "name": "spaces/AAAA1111bbb", "spaceType": "SPACE", "displayName": "連絡" },
                  { "name": "spaces/bad name", "spaceType": "SPACE" },
                  { "spaceType": "SPACE" }
                ] }
                """;
            const string memberships = """
                { "memberships": [
                  { "member": { "name": "users/1001", "displayName": "利用者 A", "type": "HUMAN" } },
                  { "member": { "name": "users/app", "displayName": "通知アプリ", "type": "BOT" } },
                  { "member": { "name": "users/1002", "type": "BOT" } },
                  { "member": { "name": "users/someone@example.com", "type": "HUMAN" } },
                  { "member": { "name": "users/1003", "type": "HUMAN" } },
                  { "groupMember": { "name": "groups/1004" } }
                ] }
                """;
            var members = Fake(request => FakeHandler.Json(HttpStatusCode.OK, request.Uri.AbsolutePath == "/v1/spaces" ? spaces : memberships), out var handler);

            var list = await members.ListAsync();

            //人で、users/数字 の形の人だけ。表示名が無ければ空
            Assert.That(list, Is.EqualTo(new GoogleChatMember[]
            {
                new("users/1003", "", "spaces/AAAA1111bbb", false, "連絡"),
                new("users/1001", "利用者 A", "spaces/AAAA1111bbb", false, "連絡"),
            }));
            //形の合わないスペースの名前は、URL に入れない
            Assert.That(handler.Requests.Where(e => e.Uri.Host == "chat.example.test").Select(e => e.Uri.AbsolutePath), Is.EqualTo(new[] { "/v1/spaces", "/v1/spaces/AAAA1111bbb/members" }));
        }

        [Test]
        public async Task 続きのトークンはエンコードして送る()
        {
            var members = Fake(request =>
            {
                if (request.Uri.AbsolutePath != "/v1/spaces") return FakeHandler.Json(HttpStatusCode.OK, "{}");
                return FakeHandler.Json(HttpStatusCode.OK, request.Uri.Query.Contains("pageToken") ? "{}" : "{ \"nextPageToken\": \"a+b/c=&d\" }");
            }, out var handler);

            Assert.That(await members.ListAsync(), Is.Empty);

            Assert.That(handler.Requests.Last().Uri.Query, Is.EqualTo("?pageSize=1000&pageToken=a%2Bb%2Fc%3D%26d"));
        }

        [Test]
        public void 続きが終わらない応答は例外で止まる()
        {
            var members = Fake(_ => FakeHandler.Json(HttpStatusCode.OK, "{ \"nextPageToken\": \"again\" }"), out var handler);

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => members.ListAsync())!;

            Assert.That(e.Message, Does.Contain("did not end within 1000 pages"));
            Assert.That(handler.Requests.Count(r => r.Uri.Host == "chat.example.test"), Is.EqualTo(1000));
        }

        //手前のプロキシやフィルターが、200 で別の本文 (遮断のページ) を返す形。「0 人」にしない
        [Test]
        public void 一覧の二百の応答がJSONでなければ例外()
        {
            var members = Fake(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html><body>Blocked</body></html>", System.Text.Encoding.UTF8, "text/html") }, out _);

            var e = Assert.ThrowsAsync<GoogleWorkspaceException>(() => members.ListAsync())!;

            Assert.That(e.Message, Does.Contain("was not the expected JSON").And.Not.Contain("Blocked"));
        }
    }
}
