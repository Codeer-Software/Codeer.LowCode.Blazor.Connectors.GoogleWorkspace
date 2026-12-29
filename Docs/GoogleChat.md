# Google Chat の通知 (`GoogleChatNotifier`)

Google Chat に、定型文とアプリへのリンクを投稿する部品です。ホスト (Web アプリのサーバー) が自分のコードから呼びます。
Extras の RichTextField のメンションの通知も、この部品で Google Chat に出せます (下の「メンションの通知を Google Chat に送る」。別のパッケージ `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras`)。

- 宛先は、利用者 1 人と Chat アプリのダイレクト メッセージ (DM) か、許可したスペースです
- Google のサービスアカウントの鍵で、Google Chat の API を呼びます
- Google スプレッドシートのコネクターとは別に使えます (スプレッドシートの設定は要りません)

この文書は、アプリを組み込む人 (Elaphos のアプリを作る人) 向けです。
Google の側の準備 (Chat アプリの構成・鍵・通知を受け取る人のインストール・利用者の情報) は、導入する人の作業で、[Admin-GoogleChat.md](Admin-GoogleChat.md) にあります。

## 使い方の流れ

1. Google の側の準備 (導入する人の作業。手順は [Admin-GoogleChat.md](Admin-GoogleChat.md))
2. 設定を書いて、`GoogleChatNotifier` を作る
3. 通知を送り、結果を見る
4. メンションの通知に使うなら、Extras の届け方に差し込む

## Google の側の準備

導入する人の作業です (Chat アプリの構成・サービスアカウントの鍵・通知を受け取る人のインストール)。手順は [Admin-GoogleChat.md](Admin-GoogleChat.md) にあります。
導入する人から、次の値を受け取ります。

| 受け取る値 | 使う所 |
|---|---|
| サービスアカウントの JSON の鍵のファイル | 設定の `ServiceAccountKeyFile` (か、`ServiceAccountEmail` と `PrivateKey`) |
| 通知を受け取る人の `users/数字` | 宛先 (`ChatDirect`)。メンションの通知では、利用者のマスタの宛先の項目 |

導入する人と決めておくこと:

- DM だけに送るか、スペースにも投稿するか (スペースに投稿するなら、Chat アプリの構成と、スペースへの追加が要ります)。
  スペースの名前 (`spaces/...`) は、受け取った鍵で調べて、設定の `AllowedSpaces` に書きます (下の「利用者とスペースの一覧を読む」)
- メンションの通知を使うか (使うなら、利用者ごとの `users/数字` を、利用者のマスタに入れてもらいます)
- 利用者の一覧の道具 (`Tools/ListChatUsers`) を、だれが流すか (.NET の SDK と、このリポジトリが要ります)
- 投稿のリンクで開く、アプリの URL (https)。通知を受け取る人のブラウザーから開ける URL にします

通知が届かないときに、導入する人の側で見る所は、[Admin-GoogleChat.md](Admin-GoogleChat.md) の「届かないとき」にあります。

## 設定 (`GoogleChatSettings`)

| プロパティ | 内容 |
|---|---|
| `ServiceAccountKeyFile` か `ServiceAccountEmail` + `PrivateKey` | サービスアカウントの鍵 (どちらか 1 つ)。`ServiceAccountKeyFile` は JSON の鍵のファイルのパスで、鍵の中身は書けません (エラーになります) |
| `AllowedLinkOrigins` | リンクに使ってよいオリジン (`https://app.example.com` の形。https のオリジンだけ。1 つ以上要る) |
| `AllowedSpaces` | 投稿してよいスペース (`spaces/AAAA...` の形)。DM だけなら空 |
| `TimeoutSeconds` | 1 回の通信の待ち時間 (秒)。既定 30 |
| `ApiUrl` / `TokenUrl` | Google の API とトークンの URL を差し替えるとき (モックで試すとき) |

`new GoogleChatNotifier(settings)` で設定を確かめます。誤りは `GoogleWorkspaceException` (文言に鍵は出ません)。トークンのスコープは `chat.bot` です。
鍵は、設定ファイルやリポジトリに書かず、ホストの秘密の置き場所 (環境変数など) で渡します。

## 送る (`SendAsync`)

```csharp
//通知 1 通につき 1 回だけ作り、送り直しに備えて保存しておく
var id = Guid.NewGuid();
var result = await notifier.SendAsync(new GoogleChatNotification(
    new ChatDirect("users/123456789012345678901"),   //宛先
    "点検記録でメンションされました",                   //本文 (定型文)
    new Uri("https://app.example.com/Main/Project/000031"),   //リンク
    id,                                               //RequestId (Guid)。同じ通知を送り直すときは同じ値
    $"client-{id:N}"));                               //MessageId (client- で始まる ID)。同じ通知を送り直すときは同じ値
```

**2 つの ID は、通知ごとに変えます。** 同じ ID は「同じ通知の送り直し」の印で、Google は 2 通目を投稿しません (結果は、前の投稿が見つかるので `Sent` になります)。
固定の文字 (`"client-mention-0001"` など) を書くと、同じスペースへの 2 通目からが届きません。別の通知には新しい ID を作り、結果が `Unknown` の通知を送り直すときだけ、保存しておいた ID を使います。

宛先は 2 種類です。

| 宛先 | 内容 |
|---|---|
| `ChatDirect(UserResourceName)` | 利用者 1 人の DM。`users/数字` の形だけ (メールアドレスは使えません)。Chat アプリと本人の DM を探して投稿します。DM が無ければ送りません (共有のスペースへ回しません) |
| `ChatSpace(SpaceName, MentionUserName)` | `AllowedSpaces` にあるスペースだけ。`MentionUserName` (`users/数字`) を書くと、本文の先頭にその人へのメンションを付けます |

- 本文は `Topic` + 改行 + リンク。`Topic` に制御文字 (改行を除く) と `<` `>` は使えません (勝手なメンションを作らせないため)。全体が UTF-8 で 32,000 バイトを超えたら送りません (Google の上限と同じです)
- 本文の書式は、投稿のたびにコネクターが指定します。Chat アプリの構成の「マークアップ構文」の設定には左右されません
- リンクは `AllowedLinkOrigins` のオリジンの https だけ (利用者名・別のポートのリンクは送りません)。URL をエンコードした形のまま 1 行で送ります。
  URL の中の `_` `*` `~` は書式にならず、クエリの最後までが 1 つのリンクになります。
  リンクを押した後の動き (ブラウザーでアプリが開く・ログイン・目的の画面) は、コネクターの外のことです (スマートフォンでは、ふつうの Web のリンクを開くのと同じ見込みです)
- `MessageId` は `client-` + 小文字の英数字と `-` (`client-` の後は 56 文字まで)。`RequestId` と一緒に、同じ通知を送り直しても投稿が重ならないようにするために使います

## 結果 (`GoogleChatNotificationResult`)

`SendAsync` は例外を投げません (作るときの設定の誤りだけが例外)。

| `Status` | 意味 |
|---|---|
| `Sent` | 投稿できた (`MessageName` に投稿の名前) |
| `Failed` | 投稿されていない (送る前の確かめで止めた・送る前に失敗した・Google が断った)。`ReasonCode` が理由。`Retryable` が true なら、後で同じ値で送り直してよい |
| `Unknown` | 投稿されたか分からない (`ReasonCode` は `NotConfirmed` か `Canceled`)。同じ `RequestId`・`MessageId` で送り直せば重なりません |

- 送りすぎで断られたとき (HTTP 429) は、待ってから送り直します (4 回まで。Google が待つ時間を指定すれば、それを待ちます。60 秒を超える指定は、待たずに `Failed`・`Throttled`)。
  指定が無いときは、合わせて 7 秒ほど、1 分ごとの割り当てで断られたときは、合わせて 30 秒ほど待ちます (その間、`SendAsync` は戻りません)。
  DM を探す要求と、投稿があるかを確かめる要求は、読むだけなので、Google の側の障害と通信の失敗でもやり直します
- 投稿の応答が届かない・Google がサーバーのエラーを返したときは、送り直さずに、`MessageId` で投稿を読んで確かめます。あれば `Sent`、無い・確かめられなければ `Unknown` (`NotConfirmed`)。
  成功の応答でも、投稿の名前が入っていないとき (途中のプロキシやフィルターが、別のページを返したとき) は、同じように確かめます (送れたことにしません)
- 同じ `MessageId` の投稿が既にあるとき (`RequestId` だけが違う送り直し) も、読んで確かめて `Sent` を返します。断られて、投稿も無ければ `Failed` (`Rejected`)。
  `RequestId` も同じ送り直しは、Google が初めの投稿をそのまま返します (本文を変えても、初めの投稿のまま)
- 無いスペースへ送ると `Failed` (`Forbidden`)。Chat アプリのいないスペースと、理由のコードでは見分けられません (Google が、どちらにも「権限が無い」と答えるためです。`SpaceNotFound` は、Google が「無い」と答えたときの理由です)。
  スペースの ID の形が合わないとき (設定の書き誤り) は `Failed` (`Rejected`)
- 呼ぶ側が取り消したとき (`CancellationToken`) は、`ReasonCode` が `Canceled` で、どこで取り消したかで `Status` が変わります。DM を探している間なら `Failed` (投稿は送っていない)、
  投稿の要求の途中なら `Unknown` (投稿されたか分からない)。どちらも `Retryable` は true です

`ReasonCode` (`GoogleChatReasonCodes`): `InvalidDestination`・`SpaceNotAllowed`・`LinkNotAllowed`・`InvalidTopic`・`InvalidMessageId`・`MessageTooLarge`・`DirectMessageNotFound`・`SpaceNotFound`・`Authentication`・`Forbidden`・`Rejected`・`Throttled`・`ServiceUnavailable`・`NotConfirmed`・`Canceled`。

## 利用者とスペースの一覧を読む (`GoogleChatMembers`)

宛先に使う `users/数字` と、スペースの名前 (`spaces/...`) は、Chat アプリの鍵で読めます (メールアドレスや、管理コンソールの利用者の ID からは引けません)。

```csharp
var members = await new GoogleChatMembers(settings).ListAsync();
```

- 返るのは、スペース 1 つにつき 1 件の `GoogleChatMember` (`UserResourceName`・`DisplayName`・`SpaceName`・`IsDirectMessage`・`SpaceDisplayName`) です。
  Chat アプリの入っている DM と、Chat アプリのいるスペースの、人のメンバーが出ます。メールアドレスは出ません (Google が返しません)
- 設定で使うのは、鍵・`TimeoutSeconds`・`ApiUrl`・`TokenUrl` だけです (`AllowedSpaces`・`AllowedLinkOrigins` は要りません)。読むだけで、投稿はしません
- 失敗は `GoogleWorkspaceException` です
- 画面なしの道具が、Example にあります (`Source/Example/Tools/ListChatUsers`。利用者ごとに 1 行にまとめた、タブ区切りの一覧を出します。スペースの列には、表示名と、`AllowedSpaces` に書く名前 `spaces/...` が出ます)。
  使い方と、一覧に出る人・出ない人は、[Admin-GoogleChat.md](Admin-GoogleChat.md) の「利用者の `users/数字` を調べる」にあります

## 制限

- **`Topic` の中の記号は、書式になります。** `*文字*` が太字、`_文字_` が斜体になります (`1*2*3` は 2 が太字になり、`*` は見えなくなります。`~文字~` の取り消し線と、`` `文字` `` の等幅は、Google の資料によります)。
  打ち消す書き方は、Google の公開資料にありません
- **`Topic` の中の URL らしい文字は、リンクになります** (宛先は見えます)。`AllowedLinkOrigins` で確かめるのは、リンク (`DeepLink`) だけです。
  `Topic` に利用者が入力した文字 (案件の名前など) を入れるホストは、URL を含む文字がそのまま押せるリンクになることを踏まえてください
- 通知を受け取る人が、先に自分で Chat アプリをインストールして DM を開いておく必要があります (Chat アプリの側から DM を作れません)。DM が無い人には `Failed` (`DirectMessageNotFound`)
- 投稿は、API から消せません・書き換えません
- **`Sent` は「投稿できた」で、「通知が出た」ではありません。** 受け取る人が Chat アプリとの DM をミュートしているとき・自分の通知を止めているときも、結果は `Sent` です
  (ミュートしている人には、通知も未読の印も出ません。[Admin-GoogleChat.md](Admin-GoogleChat.md) の 3)
- **スペースのメンバーでない人へのメンションも、断られずに投稿されます** (画面での見え方はメンバーへのメンションと同じですが、その人はスペースに足されず、**通知も届きません**。送った側からは、届いたように見えます)。
  コネクターは、メンションの相手がメンバーかを確かめません
- Chat アプリを構成したプロジェクトのサービスアカウントの鍵は、どれも Chat アプリとして投稿できます (スプレッドシート用に作った鍵でも。[Admin-GoogleChat.md](Admin-GoogleChat.md) の 2)

## メンションの通知を Google Chat に送る

Codeer.LowCode.Blazor.Extras の RichTextField でメンションされた人に、Google Chat の通知を出せます。パッケージ `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras` の `GoogleChatMentionNotifier` を、Extras の届け方の口 (`IPersonalNotifier`) に差し込みます。
メンションされた人と Chat アプリのダイレクト メッセージに、題 (送った人の名前の入った 1 行) と、元のレコードの画面へのリンクを投稿します。通知メールと一緒にも、Google Chat だけでも使えます。

> Codeer.LowCode.Blazor.Extras.Server 0.42.0 以上が要ります (届け方の口 `IPersonalNotifier` の入った版。本体は 1.4.1 以上)。
> 組み込んだ例は Example にあります ([Example.md](Example.md) の「メンションの通知を Google Chat に送る」)。

届け方の口の動き (いつ送るか・だれに届かないか・失敗の扱い) は、Extras の文書 (`Docs/RichTextField.md` の「メール以外の届け方 (Teams など)」) にあります。ここには Google Chat の側のことを書きます。

### 用意するもの

- Google の側の準備 (上の「Google の側の準備」。Chat アプリとサービスアカウントの鍵)
- 利用者のマスタ (メンションの候補の一覧が読むモジュール) に、**Google Chat の宛先の項目**。値は、その人の Chat の利用者のリソース名 (`users/数字`) です。
  **メールアドレスは使えません。** 値を調べて入れるのは、導入する人の作業です ([Admin-GoogleChat.md](Admin-GoogleChat.md) の「4. 利用者の情報を用意する」)
- メンションされる人が、先に Chat アプリとの DM を開いておくこと (開いていない人には送れません。共有のスペースへは回しません)
- リンクで開く、アプリの画面の URL (https。オリジンを設定の `AllowedLinkOrigins` に入れます)

### デザイン

RichTextField の `MentionNotifiers` (デザイナのプロパティ「メンションの届け方 (メール以外)」) に、届け方を 1 つ足します。

| 項目 | 値 |
|---|---|
| 名前 (`Name`) | ホストの対応表に並べた名前 (下の例では `GoogleChat`) |
| 宛先の項目 (`AddressField`) | 利用者のマスタの、Google Chat の宛先の項目の名前 |

### ホストの結線 (サーバー)

Extras の `MentionApi` の 4 つ目の引数に、届け方の対応表を渡します。`GoogleChatMentionNotifier` はアプリの中で 1 つを作って使い回します (中の `GoogleChatNotifier` がトークンを持ちます)。

```csharp
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Extras.Server.Mention;
using Codeer.LowCode.Blazor.Extras.Server.Notification;

//Extras の API を並べている所 (Example は ExtrasApiTable の Handlers) の 1 行。
//3 つ目 (通知ごとの DB のスコープ) は、ホストに合わせる (Example は null)
new MentionApi(SystemConfig.Instance.Mail, MailSenderTable.Create, null, MentionNotifierTable.Create),

//届け方の対応表 (別のファイル。Example は Extras/MentionNotifierTable.cs)
public static class MentionNotifierTable
{
    //作るのに失敗したとき (鍵のファイルが読めないなど) は、失敗を持ち続けずに、次に呼ばれたときに作り直す (PublicationOnly)
    static readonly Lazy<IPersonalNotifier> _googleChat = new(() => new GoogleChatMentionNotifier(
        new GoogleChatNotifier(/* GoogleChatSettings。上の「設定」 */),
        new GoogleChatMentionNotifierSettings { LinkFormat = "https://app.example.com/Main/{ModuleName}/{RecordId}" }),
        LazyThreadSafetyMode.PublicationOnly);

    public static IPersonalNotifier? Create(string name) => name switch
    {
        "GoogleChat" => _googleChat.Value,
        _ => null,
    };
}
```

### 通知の作り方 (`GoogleChatMentionNotifierSettings`)

| 項目 | 既定 | 内容 |
|---|---|---|
| `TopicTextFormat` | `{SenderName} mentioned you in {ModuleName}.` | 題 (投稿の 1 行目) のひな型。`{SenderName}`・`{ModuleName}`・`{RecordId}`・`{FieldName}` が、送った人の表示名・元のレコードのモジュール名・レコードの Id・フィールド名に置き換わります。ひな型の決まった文には、`<` `>` と、改行 (`\n`) 以外の制御文字 (`\r` も) を書けません (作るときに例外。送るときに `GoogleChatNotifier` が断る文字なので、書けると、どの通知も `InvalidTopic` で失敗します) |
| `UnknownSenderName` | `?` | 送った人の表示名が空のときに、代わりに入れる名前 |
| `LinkFormat` | (なし。必須) | 投稿に付けるリンク (元のレコードの画面の URL) のひな型。例: `https://app.example.com/Main/{ModuleName}/{RecordId}`。`{ModuleName}`・`{RecordId}`・`{FieldName}` が、URL のパスの 1 区切りとしてエンコードした値に置き換わります |
| `CreateTopicText` | (なし) | 題を自分で作る関数 (モジュールごとに言い方を変えるなど)。あれば `TopicTextFormat` の代わりに使います |
| `CreateLink` | (なし) | リンクを自分で作る関数 (モジュールごとに開くページが違うなど)。あれば `LinkFormat` の代わりに使います |

- **通知に載るのは、送った人の名前の入った題と、リンクだけです。** 本文と、レコードのほかの項目の値は載りません (Extras は、届け方に渡しません)
- 既定の題は英語で、モジュールの名前 (デザインの名前) が入ります。利用者に見せる言い方にするには、`TopicTextFormat` に決まった文を書くか、`CreateTopicText` を使います
- 題のひな型に入る値は、文字として出します: 値の中の `<` `>` は全角に、制御文字 (改行も) は空白に変えます (表示名に `<users/数字>` や `<URL|文字>` を入れても、メンションやリンクになりません)。
  `*` `_` などの書式の記号は、そのまま書式になります (上の「制限」。表示名が `*星* _線_ <users/1>` の人が送ると、題は「**星** *線* ＜users/1＞ さんが…」と出ます)。`CreateTopicText` で作った題は変えずに渡すので、`<` `>` を含むと送らずに失敗で返します
- リンクは https で、オリジンが `GoogleChatSettings.AllowedLinkOrigins` にあるものだけです (無ければ、送らずに失敗で返します)。`http://localhost` のアプリへのリンクは送れません
- 設定の誤り (題のひな型が空・リンクのひな型が https の URL にならない) は、作るとき (`new`) に例外になります

### 送れなかったとき

`GoogleChatMentionNotifier` は、失敗しても例外を投げずに結果で返します。Extras は、送れなかった通知をサーバーのログに出すだけで、送り直しません (画面には出ません。保存は成功します)。

| 結果 | 内容 |
|---|---|
| `Sent` | Google Chat が投稿を受け付けた (通知が出たか・読まれたかではありません。上の「制限」) |
| `Failed` | 送れなかった。宛先が `users/数字` でない (`InvalidDestination`)・その人が Chat アプリとの DM を開いていない (`DirectMessageNotFound`)・リンクが許可したオリジンでない (`LinkNotAllowed`)・メンション以外の種類の通知、など |
| `Unknown` | 送ったが応答を受け取れず、投稿があるかも確かめられなかった (`NotConfirmed`)。投稿の要求の途中で取り消された (`Canceled`) |

- ログの行は `Mention notification by 'GoogleChat' to user '<ユーザーの Id>' failed: Failed: Google Chat: DirectMessageNotFound (…)` の形です。理由は、理由のコード (上の「結果」の表) と短い説明だけで、**宛先の値・鍵・トークン・Google の文言は入りません** (題とリンクを作る所が例外を投げたときだけは、その例外の文言が入ります。自分の関数で作る設定なら、その関数の例外の文言です)
- 投稿の ID は、呼ばれるたびに新しく作ります (Extras は 1 人につき 1 回だけ呼び、送り直しません)。応答が届かなかったときは、`GoogleChatNotifier` がその ID で投稿を読んで確かめます
- 回数の上限で断られたとき (429) は、`GoogleChatNotifier` の中で待って送り直します。Extras は時間の上限を掛けないので、1 人への送信が分の単位で掛かることがあります
- 宛先の項目が空の人には、届け方が呼ばれません (Extras の動き。ログにも出ません)
- 届いていない人は、画面からは分かりません。DM を開いていない人は、サーバーのログと、利用者の一覧 (DM の欄) で分かります。宛先の項目が空の人は、利用者のマスタを見ます
- Chat アプリとの DM を開いていない人には届きません (メールのように、宛先が分かれば届くものではありません)。全員に届けたいときは、導入する人に、Chat アプリを利用者に入れてもらっておきます ([Admin-GoogleChat.md](Admin-GoogleChat.md) の 3)

## 確認の履歴

通知を送る部品の主な動きを、実物の Google Chat (Google Workspace の組織 1 つの中の、利用者 2 人とテスト用のスペース) で確かめた記録です。
導入する人の作業 (Chat アプリの構成・インストール・利用者の一覧) の確認は、[Admin-GoogleChat.md](Admin-GoogleChat.md) の「確認の履歴」にあります。
コネクターを直す人向けの細かい記録 (Google の応答・まだ確かめていないことの全体) は、[Handover.md](Handover.md) の「文書の地図」からたどれます。

| 日付 | 確かめたこと |
|---|---|
| 2026-12-18 | DM とスペースへの投稿。同じ ID で送り直しても投稿が重ならないこと。送った投稿を ID で読んで確かめられること |
| 2026-12-18 | 本文の書式 (題とリンクが 2 行で出ること・題の `*` `_` が書式になること・リンクの URL の全体が 1 つのリンクになること) と、大きさの上限 (32,000 バイトまで通り、32,001 バイトで断られること) |
| 2026-12-18 | Chat アプリを足していないスペース・外したスペース・無いスペースへの投稿が断られること。メールアドレスでは宛先を指定できないこと。受け取る人が通知を止めていても、結果は `Sent` のままであること |
| 2026-12-21 | Chat アプリを入れていない実在の利用者への DM が、DM が無いときと同じ結果になること。スペースのメンバーでない人へのメンションが、断られずに投稿されること。ミュートした人には通知が出ないこと (PC のブラウザーとスマートフォン) |
| 2026-12-22・23 | メンションの通知の通し (サンプルアプリの画面でメンションして保存 → その人と Chat アプリの DM にだけ、題とリンクの投稿が出る → PC のブラウザーで、リンクから元の画面が開く。相手は利用者 2 人)。題の `*` `_` が書式になること・`<` `>` が全角の文字で出ること・DM を開いていない人の理由がサーバーのログに出ること |
| 2026-12-22 | 利用者の一覧 (`GoogleChatMembers` と道具) |

確かめていないこと:

- Google が、送りすぎ (429) とサーバーのエラー (5xx) を返したときの動き (テスト用のモックで確かめただけです)。長く待つ形 (合わせて 30 秒ほど) になる、1 分ごとの割り当ての応答を、Google Chat が返すか
- Google が、無いスペースに「無い」と答える形 (理由のコード `SpaceNotFound`)
- 題の `~文字~` と `` `文字` `` が書式になること (Google の資料によります)
- スマートフォンで、投稿のリンクを開いたときの動き
- 応答が届かないとき・設定の誤りなどの、メンションの通知のほかの動き (テスト用のモックで確かめたものです)
