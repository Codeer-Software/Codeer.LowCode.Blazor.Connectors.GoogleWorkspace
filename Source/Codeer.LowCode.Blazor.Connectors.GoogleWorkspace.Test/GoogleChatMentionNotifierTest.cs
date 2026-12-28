using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.Extras.Server.Notification;
using GoogleWorkspace.Mock;
using System.Text.RegularExpressions;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>メンションの通知 (Extras の届け方の口 IPersonalNotifier) を Google Chat の DM に出す届け方。相手はモックの Chat API。</summary>
    public class GoogleChatMentionNotifierTest
    {
        const string User1 = "users/100000000000000000001";
        const string NoDmUser = "users/100000000000000000009";
        const string Dm1 = "spaces/mock-dm-0001";

        MockHarness _h = null!;
        GoogleChatNotifier _chat = null!;

        [SetUp]
        public async Task SetUp()
        {
            _h = await MockHarness.StartAsync();
            _chat = _h.CreateNotifier();
        }

        [TearDown]
        public async Task TearDown() => await _h.DisposeAsync();

        //Example と同じ形: リンクは、アプリの中の元のレコードの画面
        IPersonalNotifier Notifier(Action<GoogleChatMentionNotifierSettings>? edit = null)
        {
            var settings = new GoogleChatMentionNotifierSettings
            {
                TopicTextFormat = "{SenderName} さんがあなたをメンションしました",
                LinkFormat = "https://app.example.com/Main/{ModuleName}/{RecordId}",
            };
            edit?.Invoke(settings);
            return new GoogleChatMentionNotifier(_chat, settings);
        }

        //Extras の MentionApi が渡す形 (宛先は、デザインで指定した宛先の項目の値)
        static PersonalNotification Mention(string recipientAddress = User1, string recordId = "12", string senderName = "山田", string kind = PersonalNotificationKinds.Mention) => new()
        {
            Kind = kind,
            RecipientAddress = recipientAddress,
            RecipientUserId = "2",
            RecipientDisplayName = "佐藤",
            SenderUserId = "1",
            SenderDisplayName = senderName,
            ModuleName = "Note",
            RecordId = recordId,
            FieldName = "Body",
        };

        List<MockRequest> ChatRequests => _h.Mock.Requests.Where(e => e.Path.StartsWith("/v1/", StringComparison.Ordinal)).ToList();

        [Test]
        public async Task メンションの通知は宛先の人のDMに題とリンクを投稿する()
        {
            var result = await Notifier().SendAsync(Mention(), CancellationToken.None);

            Assert.That((result.Status, result.Message), Is.EqualTo((PersonalNotifyStatus.Sent, string.Empty)));
            //宛先は、宛先の項目の値 (Chat の利用者のリソース名) の人と Chat アプリの DM
            var find = ChatRequests[0];
            Assert.That((find.Path, find.Query["name"]), Is.EqualTo(("/v1/spaces:findDirectMessage", User1)));
            var message = _h.Mock.Messages.Single();
            Assert.That(message.Space, Is.EqualTo(Dm1));
            //本文は、送った人の名前の入った題と、元のレコードの画面のリンクだけ (書式は Chat 構文)
            Assert.That(message.Text, Is.EqualTo("山田 さんがあなたをメンションしました\nhttps://app.example.com/Main/Note/12"));
            Assert.That(message.MarkupSyntax, Is.EqualTo("MARKUP_SYNTAX_CHAT"));
            //投稿の ID は、要求の ID と同じ GUID から作る (応答が届かなかったときに、この ID で投稿を確かめる)
            var post = ChatRequests[1];
            Assert.That(post.Query["messageId"], Does.Match("^client-[0-9a-f]{32}$"));
            Assert.That(Guid.Parse(post.Query["requestId"]).ToString("N"), Is.EqualTo(post.Query["messageId"]["client-".Length..]));
        }

        [Test]
        public async Task 呼ばれるたびに別の投稿になる()
        {
            var notifier = Notifier();
            await notifier.SendAsync(Mention(), CancellationToken.None);
            await notifier.SendAsync(Mention(), CancellationToken.None);

            //Extras は、新しくメンションされた人にだけ 1 回ずつ呼ぶ。同じ人への 2 回目 (別の保存) を、送り直しとして捨てない
            Assert.That(_h.Mock.Messages, Has.Count.EqualTo(2));
            Assert.That(_h.Mock.Messages.Select(e => e.ClientId).Distinct().Count(), Is.EqualTo(2));
        }

        [Test]
        public async Task 既定の題は送った人の名前とモジュール名()
        {
            await Notifier(e => e.TopicTextFormat = new GoogleChatMentionNotifierSettings().TopicTextFormat).SendAsync(Mention(), CancellationToken.None);

            Assert.That(_h.Mock.Messages.Single().Text, Is.EqualTo("山田 mentioned you in Note.\nhttps://app.example.com/Main/Note/12"));
        }

        [TestCase("")]
        [TestCase("  ")]
        public async Task 送った人の名前が空なら代わりの名前を入れる(string senderName)
        {
            await Notifier(e => e.UnknownSenderName = "だれか").SendAsync(Mention(senderName: senderName), CancellationToken.None);

            Assert.That(_h.Mock.Messages.Single().Text, Does.StartWith("だれか さんがあなたをメンションしました\n"));
        }

        [Test]
        public async Task 題のひな型には値が文字として入る()
        {
            //表示名に Chat の記法 (メンション・リンク) や改行を入れても、記法として働かない
            var notifier = Notifier(e => e.TopicTextFormat = "{SenderName}|{ModuleName}|{RecordId}|{FieldName}|{Other}");
            var result = await notifier.SendAsync(Mention(recordId: "a<b>{SenderName}", senderName: "<users/100000000000000000002>\r\n<https://evil.example|here>\t!"), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Sent));
            var topic = _h.Mock.Messages.Single().Text.Split('\n')[0];
            //入れた値の中の {名前} は置き換えない。知らない {名前} はそのまま
            Assert.That(topic, Is.EqualTo("＜users/100000000000000000002＞  ＜https://evil.example|here＞ !|Note|a＜b＞{SenderName}|Body|{Other}"));
        }

        [Test]
        public async Task リンクのひな型にはパスの区切りとしてエンコードした値が入る()
        {
            var notifier = Notifier(e => e.LinkFormat = "https://app.example.com/Main/{ModuleName}/{RecordId}?field={FieldName}&by={SenderName}");
            await notifier.SendAsync(Mention(recordId: "a/b?c 1{ModuleName}"), CancellationToken.None);

            //送った人の名前はリンクに入れない ({SenderName} は置き換えない。残った { } は、URL にするときにエンコードされる)
            Assert.That(_h.Mock.Messages.Single().Text.Split('\n')[1], Is.EqualTo("https://app.example.com/Main/Note/a%2Fb%3Fc%201%7BModuleName%7D?field=Body&by=%7BSenderName%7D"));
        }

        [Test]
        public async Task 題とリンクはホストが自分で作れる()
        {
            var notifier = Notifier(e =>
            {
                e.TopicTextFormat = string.Empty;
                e.LinkFormat = string.Empty;
                e.CreateTopicText = n => n.ModuleName == "Note" ? $"連絡 {n.RecordId} で {n.SenderDisplayName} さんからメンション" : n.ModuleName;
                e.CreateLink = n => new Uri($"https://app.example.com/Sales/{n.ModuleName}/{n.RecordId}");
            });
            var result = await notifier.SendAsync(Mention(), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Sent));
            Assert.That(_h.Mock.Messages.Single().Text, Is.EqualTo("連絡 12 で 山田 さんからメンション\nhttps://app.example.com/Sales/Note/12"));
        }

        [Test]
        public async Task 題やリンクを作る処理が失敗したら送らずにFailed()
        {
            var cases = new (string Name, Action<GoogleChatMentionNotifierSettings> Edit, string Message)[]
            {
                ("題の例外", e => e.CreateTopicText = _ => throw new InvalidOperationException("boom-topic"), "boom-topic"),
                ("リンクの例外", e => e.CreateLink = _ => throw new InvalidOperationException("boom-link"), "boom-link"),
                ("リンクが null", e => e.CreateLink = _ => null, "The link could not be created."),
                //自分で作った題は変えずに渡すので、記法の文字があれば Chat へ送る部品が断る
                ("題に記法の文字", e => e.CreateTopicText = _ => "<users/100000000000000000002>", GoogleChatReasonCodes.InvalidTopic),
                ("題が null", e => e.CreateTopicText = _ => null!, GoogleChatReasonCodes.InvalidTopic),
            };
            foreach (var (name, edit, message) in cases)
            {
                var result = await Notifier(edit).SendAsync(Mention(), CancellationToken.None);

                Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed), name);
                Assert.That(result.Message, Does.StartWith("Google Chat: ").And.Contain(message), name);
            }
            Assert.That(ChatRequests, Is.Empty);
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [Test]
        public async Task DMを開いていない人には送らずにFailed()
        {
            var result = await Notifier().SendAsync(Mention(NoDmUser), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            //理由はサーバーのログに出る。宛先の値は入れない
            Assert.That(result.Message, Does.StartWith("Google Chat: DirectMessageNotFound (").And.Contain("open the Chat app"));
            Assert.That(result.Message, Does.Not.Contain(NoDmUser));
            Assert.That(_h.Mock.Messages, Is.Empty);
        }

        [TestCase("sato@example.com")]
        [TestCase("100000000000000000001")]
        [TestCase("")]
        public async Task 宛先がChatの利用者のリソース名でなければ送らずにFailed(string recipientAddress)
        {
            var result = await Notifier().SendAsync(Mention(recipientAddress), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(result.Message, Does.StartWith("Google Chat: InvalidDestination (").And.Contain("users/<number>"));
            //Google へは何も送らない (トークンも取らない)
            Assert.That(_h.Mock.Requests, Is.Empty);
        }

        [Test]
        public async Task 許可していないオリジンのリンクは送らずにFailed()
        {
            var result = await Notifier(e => e.LinkFormat = "https://other.example.com/Main/{ModuleName}/{RecordId}").SendAsync(Mention(), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(result.Message, Does.StartWith("Google Chat: LinkNotAllowed (").And.Contain("AllowedLinkOrigins"));
            Assert.That(_h.Mock.Requests, Is.Empty);
        }

        [Test]
        public async Task メンション以外の種類の通知は送らない()
        {
            var result = await Notifier().SendAsync(Mention(kind: "Approval"), CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(PersonalNotifyStatus.Failed));
            Assert.That(result.Message, Is.EqualTo("Google Chat: The notification kind 'Approval' is not supported (only 'Mention')."));
            Assert.That(_h.Mock.Requests, Is.Empty);

            result = await Notifier().SendAsync(null!, CancellationToken.None);
            Assert.That((result.Status, result.Message), Is.EqualTo((PersonalNotifyStatus.Failed, "Google Chat: The notification is required.")));
        }

        [Test]
        public async Task 投稿の応答が届かなくても投稿があればSent()
        {
            //投稿は入ったが、応答が届かなかった形。Chat へ送る部品が、投稿の ID で読んで確かめる
            _h.Mock.AddFault(new MockFault { Method = "POST", PathContains = "/messages", Mode = "DropAfter" });

            var result = await Notifier().SendAsync(Mention(), CancellationToken.None);

            Assert.That((result.Status, result.Message), Is.EqualTo((PersonalNotifyStatus.Sent, string.Empty)));
            Assert.That(_h.Mock.Messages, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Chatへ送る部品の結果をExtrasの結果に写す()
        {
            var cases = new (GoogleChatNotificationResult Result, PersonalNotifyStatus Status, string Message)[]
            {
                (new(GoogleChatNotificationStatus.Sent, "spaces/x/messages/y", null, false), PersonalNotifyStatus.Sent, string.Empty),
                (new(GoogleChatNotificationStatus.Unknown, null, GoogleChatReasonCodes.NotConfirmed, true), PersonalNotifyStatus.Unknown, "Google Chat: NotConfirmed"),
                (new(GoogleChatNotificationStatus.Failed, null, GoogleChatReasonCodes.Throttled, true), PersonalNotifyStatus.Failed, "Google Chat: Throttled"),
                (new(GoogleChatNotificationStatus.Failed, null, GoogleChatReasonCodes.Forbidden, false), PersonalNotifyStatus.Failed, "Google Chat: Forbidden"),
                (new(GoogleChatNotificationStatus.Failed, null, GoogleChatReasonCodes.Canceled, false), PersonalNotifyStatus.Failed, "Google Chat: Canceled"),
                (new(GoogleChatNotificationStatus.Failed, null, null, false), PersonalNotifyStatus.Failed, "Google Chat: failed."),
            };
            foreach (var (stubResult, status, message) in cases)
            {
                var stub = new StubChat(stubResult);
                using var cancel = new CancellationTokenSource();
                var notifier = new GoogleChatMentionNotifier(stub, new GoogleChatMentionNotifierSettings { LinkFormat = "https://app.example.com/Main/{ModuleName}/{RecordId}" });

                var result = await notifier.SendAsync(Mention(), cancel.Token);

                Assert.That((result.Status, result.Message), Is.EqualTo((status, message)), stubResult.ToString());
                //取り消しの合図は、そのまま渡す
                Assert.That(stub.Token, Is.EqualTo(cancel.Token));
                Assert.That(stub.Notification!.Destination, Is.EqualTo(new ChatDirect(User1)));
            }
        }

        [Test]
        public void 設定の誤りは作るときに例外()
        {
            var cases = new (string Name, Action<GoogleChatMentionNotifierSettings> Edit)[]
            {
                (nameof(GoogleChatMentionNotifierSettings.TopicTextFormat), e => e.TopicTextFormat = " "),
                (nameof(GoogleChatMentionNotifierSettings.TopicTextFormat), e => e.TopicTextFormat = null!),
                //ひな型の決まった文の < > と、改行以外の制御文字 (送るたびに InvalidTopic になる)
                (nameof(GoogleChatMentionNotifierSettings.TopicTextFormat), e => e.TopicTextFormat = "<b>{SenderName}</b> さんがメンションしました"),
                (nameof(GoogleChatMentionNotifierSettings.TopicTextFormat), e => e.TopicTextFormat = "{SenderName} -> あなた"),
                (nameof(GoogleChatMentionNotifierSettings.TopicTextFormat), e => e.TopicTextFormat = "{SenderName} さん\r\nメンションしました"),
                (nameof(GoogleChatMentionNotifierSettings.TopicTextFormat), e => e.TopicTextFormat = "{SenderName}\tさん"),
                (nameof(GoogleChatMentionNotifierSettings.LinkFormat), e => e.LinkFormat = string.Empty),
                (nameof(GoogleChatMentionNotifierSettings.LinkFormat), e => e.LinkFormat = null!),
                (nameof(GoogleChatMentionNotifierSettings.LinkFormat), e => e.LinkFormat = "/Main/{ModuleName}/{RecordId}"),
                (nameof(GoogleChatMentionNotifierSettings.LinkFormat), e => e.LinkFormat = "http://app.example.com/Main/{ModuleName}/{RecordId}"),
                (nameof(GoogleChatMentionNotifierSettings.LinkFormat), e => e.LinkFormat = "{ModuleName}/{RecordId}"),
            };
            foreach (var (name, edit) in cases)
            {
                var e = Assert.Throws<GoogleWorkspaceException>(() => Notifier(edit));
                Assert.That(e!.Message, Does.StartWith("Google Chat mention notifier settings: " + name));
            }
            //改行 (\n) は書ける。題を自分で作るとき (CreateTopicText) は、ひな型を見ない
            Assert.DoesNotThrow(() => Notifier(e => e.TopicTextFormat = "{SenderName} さん\nメンションしました"));
            Assert.DoesNotThrow(() => Notifier(e => { e.TopicTextFormat = "<b>"; e.CreateTopicText = _ => "題"; }));
            Assert.Throws<ArgumentNullException>(() => new GoogleChatMentionNotifier(null!, new GoogleChatMentionNotifierSettings()));
            Assert.Throws<ArgumentNullException>(() => new GoogleChatMentionNotifier(_chat, null!));
        }

        [Test]
        public async Task 設定の値は作るときに写す()
        {
            var settings = new GoogleChatMentionNotifierSettings { TopicTextFormat = "前の題", LinkFormat = "https://app.example.com/Main/{ModuleName}/{RecordId}" };
            var notifier = new GoogleChatMentionNotifier(_chat, settings);
            settings.TopicTextFormat = "後の題";
            settings.LinkFormat = "https://app.example.com/Other";

            await notifier.SendAsync(Mention(), CancellationToken.None);

            Assert.That(_h.Mock.Messages.Single().Text, Is.EqualTo("前の題\nhttps://app.example.com/Main/Note/12"));
        }

        sealed class StubChat(GoogleChatNotificationResult result) : IGoogleChatNotifier
        {
            public GoogleChatNotification? Notification { get; private set; }
            public CancellationToken Token { get; private set; }

            public Task<GoogleChatNotificationResult> SendAsync(GoogleChatNotification notification, CancellationToken cancellationToken = default)
            {
                Notification = notification;
                Token = cancellationToken;
                return Task.FromResult(result);
            }
        }
    }
}
