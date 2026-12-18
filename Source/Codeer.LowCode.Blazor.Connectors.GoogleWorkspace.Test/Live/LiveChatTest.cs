using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Live
{
    /// <summary>
    /// 実物の Google Chat のスペースに 1 件投稿する。2026-12-18 に実物 (会社の組織のテスト用のスペース) で流して成功した。
    /// 環境変数: GoogleWorkspaceTest__ChatKeyFile (Chat アプリのサービス アカウントの JSON の鍵のパス)・GoogleWorkspaceTest__ChatSpace (spaces/... 。アプリを追加したテスト用のスペース)・
    /// GoogleWorkspaceTest__AllowSend=1 (送るのを許す)。どれかが無ければ Ignore。投稿は Chat API に消す口が無いので、テスト用のスペースに残る。
    /// </summary>
    public class LiveChatTest
    {
        [Test]
        public async Task スペースに投稿できて同じメッセージIDの再送は重ならない()
        {
            var keyFile = Environment.GetEnvironmentVariable("GoogleWorkspaceTest__ChatKeyFile");
            var space = Environment.GetEnvironmentVariable("GoogleWorkspaceTest__ChatSpace");
            if (string.IsNullOrWhiteSpace(keyFile) || string.IsNullOrWhiteSpace(space)) Assert.Ignore("GoogleWorkspaceTest__ChatKeyFile / GoogleWorkspaceTest__ChatSpace is not set. The test with the real Google Chat is skipped.");
            if (Environment.GetEnvironmentVariable("GoogleWorkspaceTest__AllowSend") != "1") Assert.Ignore("GoogleWorkspaceTest__AllowSend is not 1. The test that posts to the real Google Chat is skipped.");

            var notifier = new GoogleChatNotifier(new GoogleChatSettings
            {
                ServiceAccountKeyFile = keyFile,
                AllowedSpaces = [space],
                AllowedLinkOrigins = ["https://app.example.com"],
            });
            var notification = new GoogleChatNotification(new ChatSpace(space), "Elaphos の通知の確認 (テスト)", new Uri("https://app.example.com/Main/Project/000031"),
                Guid.NewGuid(), "client-clb-live-" + Guid.NewGuid().ToString("N")[..12]);

            var first = await notifier.SendAsync(notification);
            Assert.That(first.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent), first.ReasonCode);
            //同じメッセージ ID で送り直すと、新しい投稿を作らない
            var second = await notifier.SendAsync(notification);
            Assert.That(second.MessageName, Is.EqualTo(first.MessageName));
            //RequestId だけを変えて送り直すと、実物は 400 で断る。投稿を読んで確かめるので、同じ投稿が Sent で返る
            var third = await notifier.SendAsync(notification with { RequestId = Guid.NewGuid() });
            Assert.That(third.Status, Is.EqualTo(GoogleChatNotificationStatus.Sent), third.ReasonCode);
            Assert.That(third.MessageName, Is.EqualTo(first.MessageName));
        }
    }
}
