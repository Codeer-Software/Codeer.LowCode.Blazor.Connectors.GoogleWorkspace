# Google Chat の通知 (`GoogleChatNotifier`)

Google Chat に、定型文とアプリへのリンクを投稿する部品です。ホスト (Web アプリのサーバー) が自分のコードから呼びます。
メンション (Extras の RichText) にはまだつないでいません (下の「Extras のメンションとの関係」)。

> 実物の Google Chat で、Chat アプリの準備・DM とスペースへの投稿・送り直しの重なり・投稿の確かめを確かめました (2026-12-18。Google Workspace の組織の中の、利用者 1 人とテスト用のスペース)。
> アプリを入れていないスペース・アプリを外したスペースへの投稿が 403 で断られること、メールアドレスでは宛先を指定できないこと、受け取る人が通知を止めていても投稿の応答は変わらないことも、実物で見ました (同じ日。要求を直接送って応答を見たもの)。
> Chat アプリを入れていない実在の利用者への送信・Google が 429 / 5xx を返したときの動きは、まだ実物で確かめていません (モックで確かめただけ)。

## 準備 (Google の側)

画面の項目の名前は、2026-12-18 に見たものです (Google が変えることがあります)。

1. Google Cloud のプロジェクトで **Google Chat API** を有効にし、その「構成」のタブで Chat アプリを構成する
   - アプリ名と説明は必須です (アバターの URL は任意)
   - **「インタラクティブ機能を有効にする」はオンのままにします。** オフにすると、公開する相手 (公開設定) を指定する項目ごと画面から消え、**新しい利用者がアプリを見つけられなくなります** (実物で確かめました。オンのときに開いた DM・アプリを入れたスペースへは、オフにした後も投稿できます)
   - スペースに投稿するなら、機能の「スペースとグループの会話に参加する」をオンにします
   - 接続設定 (利用者がアプリに送ったメッセージの受け口) は必須です。このコネクターは投稿するだけで、受け口を使いません。
     受け口を作らないなら「HTTP エンドポイント URL」に、どこにもつながらない URL (例: `https://example.invalid/`) を入れます (保存できます)。
     **実在する他人のサーバーの URL を入れないでください** (利用者がアプリに送ったメッセージが、その宛先へ送られます)。
     受け口が無いと、利用者がアプリに話しかけたとき・メンションしたときに「(アプリ名) から応答がありません」と表示されます (投稿には影響しません)
   - 公開設定に、通知を受け取る人 (か、そのグループ) を入れます
   - 「マークアップ構文」は、どちらでも構いません (このコネクターは、投稿ごとに Chat 構文を指定します)
2. サービスアカウントを作り、JSON の鍵を作る (鍵のファイルはリポジトリの外に置く)。サービスアカウントにロールは要りません
3. 通知を受け取る人は、Chat の「新しいチャット」の宛先の欄にアプリ名を入れて、候補のアプリを選び、インストールして DM を開く。
   公開していない (組織の中だけの) アプリは、「アプリを検索」(Marketplace の検索) には出ません。DM は、本人がこの操作をするまでありません
4. スペースに投稿するなら、そのスペースの入力欄で `@アプリ名` を候補から選んで送る (アプリがスペースに追加されます)

宛先に使う `users/数字` と `spaces/...` は、Chat アプリの鍵で API を呼ぶと分かります (スコープは `chat.bot`):
`GET v1/spaces` がアプリの入っている DM とスペースを返し、`GET v1/{space}/members` がその人のメンバーを `users/数字` で返します (アプリを入れた後の人だけ)。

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

- 本文は `Topic` + 改行 + リンク。`Topic` に制御文字 (改行を除く) と `<` `>` は使えません (勝手なメンションを作らせないため)。全体が UTF-8 で 32,000 バイトを超えたら送りません (Google の上限と同じ。実物も 32,000 バイトまで通し、32,001 バイトで断ります)
- 本文の書式は、投稿ごとに Chat 構文 (`markupSyntax: MARKUP_SYNTAX_CHAT`) を指定します。Chat アプリの構成の「マークアップ構文」(新しく作ったアプリの既定は Markdown) には左右されません。
  指定しないと、Markdown では題とリンクが 1 行につながり、題の中の `[文字](URL)` が宛先の見えないリンクになるためです
- リンクは `AllowedLinkOrigins` のオリジンの https だけ (利用者名・別のポートのリンクは送りません)。URL をエンコードした形のまま 1 行で送ります。
  URL の中の `_` `*` `~` は書式にならず、クエリの最後までが 1 つのリンクになります (実物の画面で確かめました)。
  リンクを押した後の動き (ブラウザーでアプリが開く・ログイン・目的の画面) は、コネクターの外のことで、実物では確かめていません (スマートフォンでの開き方も見ていません)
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
- 同じ `MessageId` の投稿が既にあるとき (`RequestId` だけが違う送り直し) も、読んで確かめて `Sent` を返します (Google は、このとき 400 を返します)。
  400 で断られて投稿も無ければ `Failed` (`Rejected`)。`RequestId` も同じ送り直しは、Google が初めの投稿をそのまま返します (本文を変えても、初めの投稿のまま)
- 無いスペースへ送ると `Failed` (`Forbidden`)。Google は、無いスペースに 404 でなく 403 を返すので、理由コードでは、Chat アプリのいないスペースと見分けられません (どちらも `Forbidden`。Google の文言は違い、アプリのいないスペースは `This Chat app is not a member of this space.` です。`SpaceNotFound` は 404 のときの理由で、実物では見ていません)。
  スペースの ID の形が合わないとき (設定の書き誤り) は `Failed` (`Rejected`)

`ReasonCode` (`GoogleChatReasonCodes`): `InvalidDestination`・`SpaceNotAllowed`・`LinkNotAllowed`・`InvalidTopic`・`InvalidMessageId`・`MessageTooLarge`・`DirectMessageNotFound`・`SpaceNotFound`・`Authentication`・`Forbidden`・`Rejected`・`Throttled`・`ServiceUnavailable`・`NotConfirmed`・`Canceled`。

## 制限

- **`Topic` の中の記号は、書式になります。** Chat 構文では `*文字*` が太字、`_文字_` が斜体、`~文字~` が取り消し線、`` `文字` `` が等幅になります (`1*2*3` は 2 が太字になり、`*` は見えなくなります。実物の画面で見たのは `*` と `_` で、`~` と `` ` `` は公開資料の読みです)。打ち消す書き方は、Google の公開資料にありません
- **`Topic` の中の URL らしい文字は、リンクになります** (宛先は見えます)。`AllowedLinkOrigins` で確かめるのは、リンク (`DeepLink`) だけです。
  `Topic` に利用者が入力した文字 (案件の名前など) を入れるホストは、URL を含む文字がそのまま押せるリンクになることを踏まえてください
- 通知を受け取る人が、先に自分でアプリをインストールして DM を開いておく必要があります (アプリの側から DM を作れません)。DM が無い人には `Failed` (`DirectMessageNotFound`)
- 投稿は、API から消せません・書き換えません
- **`Sent` は「投稿できた」で、「通知が出た」ではありません。** 受け取る人がアプリとの DM をミュートしているとき・自分の通知を止めているときも、Google の応答は同じで、結果は `Sent` です (実物で見ました)。
  DM やスペースをミュートしている人には、通知も未読の印も出ません (一覧の名前が斜体になるだけ。PC のブラウザー・スマートフォンの Gmail アプリ・Chat アプリで見ました)
- **スペースのメンバーでない人へのメンションも、断られずに投稿されます** (実物で見ました。画面での見え方はメンバーへのメンションと同じですが、その人はスペースに足されず、**通知も届きません**。送った側からは、届いたように見えます)。コネクターは、メンションの相手がメンバーかを確かめません
- 利用者の `users/数字` は、管理コンソールの利用者のページの URL にある ID (英数字) とは別のものです (その ID を渡すと 400 で断られます)。
  その利用者がアプリを入れた DM か、アプリのいるスペースのメンバーの一覧 (`GET v1/{space}/members`) から引けます。Directory API の `id` と同じ値か、は確かめられていません

## Extras のメンションとの関係

Extras の RichText のメンションの通知は、いまはメールだけです。Google Chat へ送るには、Extras に「メール以外の届け方」を差し込む口が要ります。
Microsoft 365 のコネクター (Connectors.M365) の Teams の通知と同じ状況で、そちらで Extras に依頼した口 (`IPersonalNotifier` など。未公開) が公開されたら、
このリポに `GoogleChatNotifier` を使う届け方を作ります。それまでは、ホストが自分のコードから `SendAsync` を呼んでください。進め方は `Docs/TODO.md`。
