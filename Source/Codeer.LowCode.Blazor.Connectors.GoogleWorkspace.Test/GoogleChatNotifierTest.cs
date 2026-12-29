using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using GoogleWorkspace.Mock;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>モックの Chat API を相手に、通知の送り方・断り方・応答が届かないときの確かめ方を確かめる。</summary>
    public class GoogleChatNotifierTest
    {
        const string User1 = "users/100000000000000000001";
        const string NoDmUser = "users/100000000000000000009";
        const string Team = "spaces/mock-team-0001";

        MockHarness _h = null!;
        GoogleChatNotifier _notifier = null!;

        [SetUp]
        public async Task SetUp()
        {
            _h = await MockHarness.StartAsync();
            _notifier = _h.CreateNotifier();
        }

        [TearDown]
        public async Task TearDown() => await _h.DisposeAsync();

        static GoogleChatNotification Notification(ChatDestination destination, string topic = "点検記録でメンションされました", string link = "https://app.example.com/Main/Project/000031",
            string messageId = "client-mention-0001", Guid? requestId = null)
            => new(destination, topic, new Uri(link), requestId ?? Guid.Parse("11111111-2222-3333-4444-555555555555"), messageId);

        List<MockRequest> ChatRequests => _h.Mock.Requests.Where(e => e.Path.StartsWith("/v1/", StringComparison.Ordinal)).ToList();

        [Test]
        public async Task DMは既存のDMを引いて投稿する()
        {
            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(result.MessageName, Does.StartWith("spaces/mock-dm-0001/messages/"));
            var message = _h.Mock.Messages.Single();
            Assert.That(message.Space, Is.EqualTo("spaces/mock-dm-0001"));
            //書式は Chat 構文を指定する。指定しないと、Chat アプリの既定 (Markdown) で題とリンクの間の改行が空白になる (実測。モックも同じ)
            Assert.That(message.MarkupSyntax, Is.EqualTo("MARKUP_SYNTAX_CHAT"));
            Assert.That(message.Text, Is.EqualTo("点検記録でメンションされました\nhttps://app.example.com/Main/Project/000031"));
            var find = ChatRequests[0];
            Assert.That(find.Path, Is.EqualTo("/v1/spaces:findDirectMessage"));
            Assert.That(find.Query["name"], Is.EqualTo(User1));
            var post = ChatRequests[1];
            Assert.That(post.Method, Is.EqualTo("POST"));
            Assert.That(post.Query["requestId"], Is.EqualTo("11111111-2222-3333-4444-555555555555"));
            Assert.That(post.Query["messageId"], Is.EqualTo("client-mention-0001"));
            Assert.That(post.Body, Does.Contain("\"markupSyntax\":\"MARKUP_SYNTAX_CHAT\""));
            //トークンは Chat アプリのスコープで取る
            Assert.That(_h.Mock.Requests.Single(e => e.Path == "/token").Body, Does.Contain("assertion="));
        }

        [Test]
        public async Task DMが無ければ送らずにFailed()
        {
            var result = await _notifier.SendAsync(Notification(new ChatDirect(NoDmUser)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.DirectMessageNotFound));
            Assert.That(result.Retryable, Is.False);
            Assert.That(ChatRequests.Where(e => e.Method == "POST"), Is.Empty);
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task 許可したスペースにはメンションを付けて投稿する()
        {
            var result = await _notifier.SendAsync(Notification(new ChatSpace(Team, User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(_h.Mock.Messages.Single().Text, Does.StartWith("<" + User1 + "> 点検記録"));
        }

        [Test]
        public async Task 許可していないスペースには送らない()
        {
            var result = await _notifier.SendAsync(Notification(new ChatSpace("spaces/mock-team-0002")));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.SpaceNotAllowed));
            Assert.That(_h.Mock.Requests, Is.Empty);
        }

        [TestCase("user@example.com")]
        [TestCase("users/abc")]
        [TestCase("spaces/mock-dm-0001")]
        [TestCase("")]
        [TestCase("users/100000000000000000001\n")]
        public async Task usersの形でない宛先は送らない(string user)
        {
            var result = await _notifier.SendAsync(Notification(new ChatDirect(user)));

            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.InvalidDestination));
            Assert.That(_h.Mock.Requests, Is.Empty);
        }

        [TestCase("http://app.example.com/Main/Project/1")]
        [TestCase("https://evil.example.net/Main/Project/1")]
        [TestCase("https://app.example.com:8443/Main/Project/1")]
        [TestCase("https://user@app.example.com/Main/Project/1")]
        public async Task 許可していないリンクは送らない(string link)
        {
            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1), link: link));

            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.LinkNotAllowed));
            Assert.That(_h.Mock.Requests, Is.Empty);
        }

        [TestCase("<users/all> 全員")]
        [TestCase("")]
        [TestCase("タブ\tを含む")]
        public async Task 使えない文字の題は送らない(string topic)
        {
            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1), topic: topic));

            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.InvalidTopic));
            Assert.That(_h.Mock.Requests, Is.Empty);
        }

        [TestCase("mention-0001")]
        [TestCase("client-Upper")]
        [TestCase("client-")]
        [TestCase("client-abc\n")]
        public async Task 形の違うmessageIdは送らない(string messageId)
        {
            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1), messageId: messageId));

            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.InvalidMessageId));
            Assert.That(_h.Mock.Requests, Is.Empty);
        }

        [Test]
        public async Task 大きすぎる本文は送らない()
        {
            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1), topic: new string('あ', 11000)));

            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.MessageTooLarge));
            Assert.That(_h.Mock.Requests, Is.Empty);
        }

        [Test]
        public async Task 投稿の429は待って送り直す()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Status = 429, RetryAfterSeconds = 3 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(ChatRequests.Count(e => e.Method == "POST"), Is.EqualTo(2));
            Assert.That(_h.Delays, Does.Contain(TimeSpan.FromSeconds(3)));
            Assert.That(_h.Mock.Messages, Has.Count.EqualTo(1));
        }

        [TestCase("/token", 503, GoogleChatNotificationStatus.Failed)]
        [TestCase("findDirectMessage", 503, GoogleChatNotificationStatus.Failed)]
        [TestCase("/messages", 429, GoogleChatNotificationStatus.Unknown)]
        public async Task やり直しを待つ間も取り消せる(string path, int status, GoogleChatNotificationStatus expected)
        {
            _h.Mock.AddFault(new MockFault { Method = path == "findDirectMessage" ? "GET" : "POST", PathContains = path, Status = status });
            using var source = new CancellationTokenSource();
            bool? canceled = null;
            var notifier = _h.CreateNotifier();
            notifier.Delay = (_, token) =>
            {
                source.Cancel();
                canceled = token.IsCancellationRequested;
                return Task.Delay(1, token);
            };

            var result = await notifier.SendAsync(Notification(new ChatDirect(User1)), source.Token);

            Assert.That(canceled, Is.True);
            Assert.That((result.Status, result.ReasonCode), Is.EqualTo((expected, GoogleChatReasonCodes.Canceled)));
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task 投稿の429が続けばFailedで送り直せる()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Status = 429, Count = 10 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.Throttled));
            Assert.That(result.Retryable, Is.True);
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task 応答が届かなくても投稿があればSent()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Mode = "DropAfter" });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(result.MessageName, Does.StartWith("spaces/mock-dm-0001/messages/"));
            //送り直さずに、messageId で読んで確かめる
            Assert.That(ChatRequests.Count(e => e.Method == "POST"), Is.EqualTo(1));
            Assert.That(ChatRequests.Last().Path, Is.EqualTo("/v1/spaces/mock-dm-0001/messages/client-mention-0001"));
            Assert.That(_h.Mock.Messages, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 応答が届かず投稿も無ければUnknownで同じIDで送り直せる()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Mode = "DropBefore" });

            var first = await _notifier.SendAsync(Notification(new ChatDirect(User1)));
            Assert.That(first.Status, Is.EqualTo(GoogleChatNotificationStatus.Unknown));
            Assert.That(first.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.NotConfirmed));
            Assert.That(first.Retryable, Is.True);
            Assert.That(_h.Mock.Messages, Is.Empty);

            var second = await _notifier.SendAsync(Notification(new ChatDirect(User1)));
            Assert.That(second.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(_h.Mock.Messages, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 応答が届かず確かめられなければUnknown()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Mode = "DropAfter" });
            _h.Mock.AddFault(new MockFault { Method = "GET", PathContains = "/messages/client-", Status = 503, Count = 10 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Unknown));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.NotConfirmed));
        }

        [Test]
        public async Task 同じ通知を送り直しても投稿は1つ()
        {
            var first = await _notifier.SendAsync(Notification(new ChatDirect(User1)));
            var second = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(second.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(second.MessageName, Is.EqualTo(first.MessageName));
            Assert.That(_h.Mock.Messages, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 通知ごとにIDを作れば同じ宛先への2通目も投稿される()
        {
            //README と Docs/GoogleChat.md の見本の形 (通知 1 通につき Guid を 1 つ作り、MessageId は client- + その Guid)。
            //MessageId を固定の文字にすると、2 通目は送り直しとして扱われて、投稿されない (上と下のテスト)
            var results = new List<GoogleChatNotificationResult>();
            foreach (var key in new[] { "000031", "000032" })
            {
                var id = Guid.NewGuid();
                results.Add(await _notifier.SendAsync(Notification(new ChatDirect(User1), link: "https://app.example.com/Main/Project/" + key, messageId: $"client-{id:N}", requestId: id)));
            }

            Assert.That(results.Select(e => e.Status), Is.All.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(results.Select(e => e.MessageName), Is.Unique);
            Assert.That(_h.Mock.Messages.Select(e => e.Text), Is.EqualTo(new[]
            {
                "点検記録でメンションされました\nhttps://app.example.com/Main/Project/000031",
                "点検記録でメンションされました\nhttps://app.example.com/Main/Project/000032",
            }));
        }

        [Test]
        public async Task 同じmessageIdで別の要求なら投稿を確かめてSent()
        {
            var first = await _notifier.SendAsync(Notification(new ChatDirect(User1)));
            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1), requestId: Guid.NewGuid()));

            //実物は 409 でなく 400 を返す (実測。モックも同じ)。投稿を読んで、あれば Sent
            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(result.MessageName, Is.EqualTo(first.MessageName));
            Assert.That(ChatRequests.Last().Path, Is.EqualTo("/v1/spaces/mock-dm-0001/messages/client-mention-0001"));
            Assert.That(_h.Mock.Messages, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 投稿が400で断られて投稿も無ければFailed()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Status = 400 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            //投稿を読むと、無い投稿は 403 (実測)。この要求は断られていて、送り直しても同じ
            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.Rejected));
            Assert.That(result.Retryable, Is.False);
            Assert.That(ChatRequests.Count(e => e.Method == "POST"), Is.EqualTo(1));
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task 投稿が400で断られて確かめられなければUnknown()
        {
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Status = 400 });
            _h.Mock.AddFault(new MockFault { Method = "GET", PathContains = "/messages/client-", Status = 503, Count = 10 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Unknown));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.NotConfirmed));
        }

        [Test]
        public async Task 投稿が400で断られて確かめの要求が404でもFailed()
        {
            //実物は、無い投稿を読むと 403 を返す (実測)。404 が返る形になっても、同じ「投稿は無い」として扱う
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Status = 400 });
            _h.Mock.AddFault(new MockFault { Method = "GET", PathContains = "/messages/client-", Status = 404 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.Rejected));
            Assert.That(result.Retryable, Is.False);
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task 投稿が409なら投稿を確かめてSent()
        {
            //実物は、同じ messageId の重なりに 409 でなく 400 を返す (実測)。409 が返る形 (公開資料の読み) も、投稿を読んで確かめる
            var first = await _notifier.SendAsync(Notification(new ChatDirect(User1)));
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Status = 409 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1), requestId: Guid.NewGuid()));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(result.MessageName, Is.EqualTo(first.MessageName));
            Assert.That(ChatRequests.Last().Path, Is.EqualTo("/v1/spaces/mock-dm-0001/messages/client-mention-0001"));
            Assert.That(_h.Mock.Messages, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task 投稿が409で投稿を読めなければUnknown()
        {
            //409 は「同じ ID の投稿がある」のはずなので、読めない (無い投稿は 403) ときは Failed にせず、確かめられなかったとして返す
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Status = 409 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Unknown));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.NotConfirmed));
            Assert.That(result.Retryable, Is.True);
            Assert.That(ChatRequests.Count(e => e.Method == "POST"), Is.EqualTo(1));
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task 投稿が404ならスペースが無いとしてFailed()
        {
            //実物の無いスペースは 403 (実測)。404 が返る形 (公開資料の読み) のときの理由は SpaceNotFound。投稿は読まない
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Status = 404 });

            var result = await _notifier.SendAsync(Notification(new ChatSpace(Team)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.SpaceNotFound));
            Assert.That(result.Retryable, Is.False);
            Assert.That(ChatRequests.Count(e => e.Method == "GET"), Is.EqualTo(0));
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task DMを引く要求が400で断られたら送らずにFailed()
        {
            //実物は、居ない利用者の ID の値によっては、404 でなく 400 を返す (実測)。DM が無いとは言えないので、理由は Rejected
            _h.Mock.AddFault(new MockFault { Method = "GET", PathContains = "findDirectMessage", Status = 400 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.Rejected));
            Assert.That(result.Retryable, Is.False);
            Assert.That(ChatRequests.Where(e => e.Method == "POST"), Is.Empty);
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task 形の合わないスペースのIDは確かめの要求も断られてFailed()
        {
            //設定の書き誤り。実物は投稿も投稿の読み出しも 400 で断る (実測。モックも同じ)。断られた宛先に投稿はできていないので、Unknown にしない
            var notifier = _h.CreateNotifier(e => e.AllowedSpaces = ["spaces/mock-team-typo"]);

            var result = await notifier.SendAsync(Notification(new ChatSpace("spaces/mock-team-typo")));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.Rejected));
            Assert.That(result.Retryable, Is.False);
            Assert.That(ChatRequests.Select(e => e.Method), Is.EqualTo(new[] { "POST", "GET" }));
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task 無いスペースは権限が無いときと同じFailed()
        {
            //実物は、形の合う無いスペースに 404 でなく 403 を返す (実測。モックも同じ)。無いスペースと、Chat アプリのいないスペースは見分けられない
            var notifier = _h.CreateNotifier(e => e.AllowedSpaces = ["spaces/AAAAmockZZZ"]);

            var result = await notifier.SendAsync(Notification(new ChatSpace("spaces/AAAAmockZZZ")));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.Forbidden));
            Assert.That(result.Retryable, Is.False);
            Assert.That(ChatRequests.Select(e => e.Method), Is.EqualTo(new[] { "POST" }));
        }

        [Test]
        public async Task 権限が無ければFailed()
        {
            _h.Mock.AddFault(new MockFault { Method = "GET", PathContains = "findDirectMessage", Status = 403 });

            var result = await _notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.Forbidden));
        }

        [Test]
        public void 設定の誤りはnewで例外にして鍵を文言に入れない()
        {
            GoogleWorkspaceException Create(Action<GoogleChatSettings> edit) => Assert.Throws<GoogleWorkspaceException>(() => _h.CreateNotifier(edit))!;

            Assert.That(Create(e => e.AllowedLinkOrigins = []).Message, Does.Contain("AllowedLinkOrigins"));
            Assert.That(Create(e => e.AllowedLinkOrigins = ["http://app.example.com"]).Message, Does.Contain("AllowedLinkOrigins"));
            Assert.That(Create(e => e.AllowedLinkOrigins = ["https://app.example.com/path"]).Message, Does.Contain("AllowedLinkOrigins"));
            Assert.That(Create(e => e.AllowedSpaces = ["team-0001"]).Message, Does.Contain("AllowedSpaces"));
            Assert.That(Create(e => e.ApiUrl = "http://chat.example.com/").Message, Does.Contain("ApiUrl").And.Not.Contain("chat.example.com"));
            var broken = Create(e => e.PrivateKey = TestKeys.PrivateKeyPem.Replace(TestKeys.KeyFragment, TestKeys.KeyFragment[..10]));
            Assert.That(broken.Message, Does.Not.Contain(TestKeys.KeyFragment[..10]));
            Assert.That(broken.InnerException, Is.Null);
        }

        // ---------------------------------------------------------------- 偽物の HTTP (モックが返さない形)

        //手前のプロキシやフィルターが、200 で別の本文 (遮断のページ) を返す形。届いていない通知を「送れた」にしない
        static GoogleChatNotifier Fake(Func<FakeRequest, HttpResponseMessage> api, out FakeHandler handler)
        {
            handler = new FakeHandler((request, _) => request.Uri.Host == "token.example.test" ? FakeHandler.Token() : api(request));
            var settings = new GoogleChatSettings
            {
                ServiceAccountEmail = TestKeys.Email,
                PrivateKey = TestKeys.PrivateKeyPem,
                AllowedSpaces = ["spaces/mock-team-0001"],
                AllowedLinkOrigins = ["https://app.example.com"],
                ApiUrl = "https://chat.example.test/",
                TokenUrl = "https://token.example.test/token",
            };
            return new GoogleChatNotifier(settings, handler) { Delay = (_, _) => Task.CompletedTask };
        }

        static HttpResponseMessage Html() => new(System.Net.HttpStatusCode.OK) { Content = new StringContent("<html><body>Blocked</body></html>", System.Text.Encoding.UTF8, "text/html") };

        [Test]
        public async Task 投稿の二百の応答に投稿の名前が無ければ送れたことにしない()
        {
            var notifier = Fake(_ => Html(), out var handler);

            var result = await notifier.SendAsync(Notification(new ChatSpace("spaces/mock-team-0001")));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Unknown));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.NotConfirmed));
            Assert.That(result.MessageName, Is.Null);
            //投稿は 1 回だけ送り、その後に、投稿を読んで確かめている
            var chat = handler.Requests.Where(e => e.Uri.Host == "chat.example.test").ToList();
            Assert.That(chat.Select(e => e.Method.Method), Is.EqualTo(new[] { "POST", "GET" }));
            Assert.That(chat[1].Uri.AbsolutePath, Is.EqualTo("/v1/spaces/mock-team-0001/messages/client-mention-0001"));
        }

        [Test]
        public async Task 投稿の応答に名前が無くても読んで投稿があればSent()
        {
            var notifier = Fake(request => request.Method == HttpMethod.Post
                ? FakeHandler.Json(System.Net.HttpStatusCode.OK, "{}")
                : FakeHandler.Json(System.Net.HttpStatusCode.OK, "{\"name\":\"spaces/mock-team-0001/messages/client-mention-0001\"}"), out _);

            var result = await notifier.SendAsync(Notification(new ChatSpace("spaces/mock-team-0001")));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent));
            Assert.That(result.MessageName, Is.EqualTo("spaces/mock-team-0001/messages/client-mention-0001"));
        }

        [Test]
        public async Task DMを引く二百の応答に名前が無ければDMが無いことにしない()
        {
            var notifier = Fake(_ => Html(), out var handler);

            var result = await notifier.SendAsync(Notification(new ChatDirect(User1)));

            Assert.That(result.Status, Is.EqualTo(GoogleChatNotificationStatus.Failed));
            Assert.That(result.ReasonCode, Is.EqualTo(GoogleChatReasonCodes.ServiceUnavailable));
            //投稿は送っていない
            Assert.That(handler.Requests.Count(e => e.Method == HttpMethod.Post && e.Uri.Host == "chat.example.test"), Is.EqualTo(0));
        }
    }
}
