# Google Chat の通知 (`GoogleChatNotifier`)

Google Chat に、定型文とアプリへのリンクを投稿する部品です。ホスト (Web アプリのサーバー) が自分のコードから呼びます。
メンション (Extras の RichText) にはまだつないでいません (下の「Extras のメンションとの関係」)。

> 実物の Google Chat ではまだ動かしていません (確かめたのはモックだけ)。この文書の Google の側の動き (`findDirectMessage` の 404・`requestId` と `messageId` の重なりの扱い) は、Google の公開資料の読みです。

## 準備 (Google の側)

1. Google Cloud のプロジェクトで **Google Chat API** を有効にし、Chat アプリを構成する (アプリの名前・アイコン。サービスアカウントで認証する Chat アプリ)
2. サービスアカウントの JSON の鍵を作る (鍵のファイルはリポジトリの外に置く)
3. 通知を受け取る人は、Chat でそのアプリを追加して DM を作っておく。スペースに投稿するなら、アプリをそのスペースに追加する

## 設定 (`GoogleChatSettings`)

| プロパティ | 内容 |
|---|---|
| `ServiceAccountKeyFile` か `ServiceAccountEmail` + `PrivateKey` | サービスアカウントの鍵 (どちらか 1 つ) |
| `AllowedLinkOrigins` | リンクに使ってよいオリジン (`https://app.example.com` の形。https のオリジンだけ。1 つ以上要る) |
| `AllowedSpaces` | 投稿してよいスペース (`spaces/AAAA...` の形)。DM だけなら空 |
| `TimeoutSeconds` | 1 回の通信の待ち時間 (秒)。既定 30 |
| `ApiUrl` / `TokenUrl` | Google の API とトークンの URL を差し替えるとき (モックで試すとき) |

`new GoogleChatNotifier(settings)` で設定を確かめます。誤りは `GoogleWorkspaceException` (文言に鍵は出ません)。トークンのスコープは `chat.bot` です。

## 送る (`SendAsync`)

```csharp
var result = await notifier.SendAsync(new GoogleChatNotification(
    new ChatDirect("users/123456789012345678901"),   //宛先
    "点検記録でメンションされました",                   //本文 (定型文)
    new Uri("https://app.example.com/Main/Project/000031"),   //リンク
    requestId,                                        //Guid。送り直しても同じ値
    "client-mention-0001"));                          //client- で始まる ID。送り直しても同じ値
```

宛先は 2 種類です。

| 宛先 | 内容 |
|---|---|
| `ChatDirect(UserResourceName)` | 利用者 1 人の DM。`users/数字` の形だけ (メールアドレスは使いません)。アプリと本人の DM を探して投稿します。DM が無ければ送りません (共有のスペースへ回しません) |
| `ChatSpace(SpaceName, MentionUserName)` | `AllowedSpaces` にあるスペースだけ。`MentionUserName` (`users/数字`) を書くと、本文の先頭にその人へのメンションを付けます |

- 本文は `Topic` + 改行 + リンク。`Topic` に制御文字 (改行を除く) と `<` `>` は使えません (勝手なメンション・書式を作らせないため)。全体が 32,000 バイトを超えたら送りません
- リンクは `AllowedLinkOrigins` のオリジンの https だけ (利用者名・別のポートのリンクは送りません)
- `MessageId` は `client-` + 小文字の英数字と `-` (`client-` の後は 56 文字まで)。`RequestId` と一緒に、同じ通知を送り直しても投稿が重ならないようにするために使います

## 結果 (`GoogleChatNotificationResult`)

`SendAsync` は例外を投げません (作るときの設定の誤りだけが例外)。

| `Status` | 意味 |
|---|---|
| `Sent` | 投稿できた (`MessageName` に投稿の名前) |
| `Failed` | 送っていない。`ReasonCode` が理由。`Retryable` が true なら、後で同じ値で送り直してよい |
| `Unknown` | 投稿されたか分からない。同じ `RequestId`・`MessageId` で送り直せば重なりません |

- やり直すのは 429 (送りすぎ) だけで、`Retry-After` を待ちます (60 秒を超える指定は待たずに `Failed`・`Throttled`)
- 投稿の応答が届かない・サーバーのエラー (5xx) のときは、送り直さずに `MessageId` で投稿を読んで確かめます。あれば `Sent`、無い・確かめられなければ `Unknown` (`NotConfirmed`)
- 同じ `MessageId` の投稿が既にあるとき (送り直し) も、読んで確かめて `Sent` を返します

`ReasonCode` (`GoogleChatReasonCodes`): `InvalidDestination`・`SpaceNotAllowed`・`LinkNotAllowed`・`InvalidTopic`・`InvalidMessageId`・`MessageTooLarge`・`DirectMessageNotFound`・`SpaceNotFound`・`Authentication`・`Forbidden`・`Rejected`・`Throttled`・`ServiceUnavailable`・`NotConfirmed`・`Canceled`。

## Extras のメンションとの関係

Extras の RichText のメンションの通知は、いまはメールだけです。Google Chat へ送るには、Extras に「メール以外の届け方」を差し込む口が要ります。
Microsoft 365 のコネクター (Connectors.M365) の Teams の通知と同じ状況で、そちらで Extras に依頼した口 (`IPersonalNotifier` など。未公開) が公開されたら、
このリポに `GoogleChatNotifier` を使う届け方を作ります。それまでは、ホストが自分のコードから `SendAsync` を呼んでください。進め方は `Docs/TODO.md`。
