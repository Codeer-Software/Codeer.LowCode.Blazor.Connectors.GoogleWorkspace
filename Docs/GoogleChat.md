# Google Chat の通知 (`GoogleChatNotifier`)

Google Chat に、定型文とアプリへのリンクを投稿する部品です。ホスト (Web アプリのサーバー) が自分のコードから呼びます。
Extras の RichTextField のメンションの通知も、この部品で Google Chat に出せます (下の「メンションの通知を Google Chat に送る」。別のパッケージ `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras`)。

> 実物の Google Chat で、Chat アプリの準備・DM とスペースへの投稿・送り直しの重なり・投稿の確かめを確かめました (2026-12-18。Google Workspace の組織の中の、利用者 1 人とテスト用のスペース)。
> アプリを入れていないスペース・アプリを外したスペースへの投稿が 403 で断られること、メールアドレスでは宛先を指定できないこと、受け取る人が通知を止めていても投稿の応答は変わらないことも、実物で見ました (同じ日。要求を直接送って応答を見たもの)。
> Chat アプリを入れていない実在の利用者との DM を引く要求 (DM が無いときと同じ 404)・メンバーでない利用者へのメンション・インタラクティブ機能をオフにしたままのアプリの見え方・スマートフォンでミュートしたときの通知の出方は、2026-12-21 に実物で見ました (利用者をもう 1 人足して)。
> Google が 429 / 5xx を返したときの動きは、まだ実物で確かめていません (モックで確かめただけ)。

## 先に管理者に確かめること

下の「準備」の操作に、Google Workspace の特権管理者でなければできないものは、見つかっていません (確かめた組織 1 つでの結果。操作した人は特権管理者の権限を持っていたので、権限の無い人で同じ操作が通るかは確かめていません)。
1 と 2 は Google Cloud のプロジェクトのオーナーの操作 (Workspace の管理者の権限とは別の仕組み)、3 は通知を受け取る本人の操作です。
投稿に使うトークン (スコープ `chat.bot`) は、サービスアカウントのロールも、管理者の承認も無しで取れました。

ただし、組織の設定によっては途中で止まります。先に管理者に確かめておくと、止まらずに済みます。

| 確かめること | 止まる手順 | 確かめた組織では |
|---|---|---|
| 利用者が Chat アプリを追加できるか (管理コンソールの設定) | 3 のインストール | 許していて、インストールできました。止めている組織では、管理者にアプリを使えるようにしてもらう必要がある見込みです (公開資料の読み。確かめていません) |
| サービスアカウントの鍵の作成を、組織のポリシー (`iam.disableServiceAccountKeyCreation`) で止めていないか (Google Cloud の「組織のポリシー」。プロジェクトを選んで開くと見られます) | 2 の鍵の作成 | 止めていませんでした。止めている組織では、鍵を作れない見込みです (公開資料の読み)。このコネクターは鍵での認証しか持っていないので、検証や本番のプロジェクトを例外にしてもらう相談が要ります |
| 利用者が Google Cloud のプロジェクトを作れるか | 1 の前 (使えるプロジェクトが無いとき) | 作る権限は外されていませんでした |

- アプリは、通知を受け取る人が 1 人ずつ自分でインストールします。管理者が組織の利用者にまとめて入れる方法があるかは、確かめていません
- 管理者が Marketplace のアプリを許可リストに限っている組織では、公開設定に書けるのは個人のメールアドレス 5 つまで、と Google の資料にあります (確かめていません)

## 準備 (Google の側)

画面の項目の名前は、2026-12-18 に見たものです (Google が変えることがあります)。

1. Google Cloud のプロジェクトで **Google Chat API** を有効にし、その「構成」のタブで Chat アプリを構成する
   - アプリ名と説明は必須です (アバターの URL は任意)
   - 「この Chat アプリを Workspace アドオンとしてビルドします」のチェックは、既定のオンのままにしました (オフにすると元に戻せない、と画面に書かれています。オフにしたときの動きは確かめていません)
   - **「インタラクティブ機能を有効にする」はオンのままにします。** オフにすると、公開する相手 (公開設定) を指定する項目ごと画面から消え、**新しい利用者がアプリを見つけられなくなります** (実物で確かめました。オンのときに開いた DM・アプリを入れたスペースへは、オフにした後も投稿できます)
   - スペースに投稿するなら、機能の「スペースとグループの会話に参加する」をオンにします (オフのままでは、スペースの入力欄の `@` の候補にアプリが出ず、スペースに足せません。インタラクティブ機能をオフにしてオンに戻すと、この項目はオフに戻っています)
   - 接続設定 (利用者がアプリに送ったメッセージの受け口) は必須です。このコネクターは投稿するだけで、受け口を使いません。
     受け口を作らないなら「HTTP エンドポイント URL」に、どこにもつながらない URL (例: `https://example.invalid/`) を入れます (保存できます)。
     **実在する他人のサーバーの URL を入れないでください** (利用者がアプリに送ったメッセージが、その宛先へ送られます)。
     受け口が無いと、利用者がアプリに話しかけたとき・メンションしたときに「(アプリ名) から応答がありません」と表示されます (投稿には影響しません)
   - 公開設定に、通知を受け取る人 (か、そのグループ) を入れます
   - 「マークアップ構文」は、どちらを選んでも結果は同じです。このコネクターは、この設定に合わせるのでなく、投稿のたびに Chat 構文を指定します (設定は、指定の無い投稿にだけ効きます。実物で確かめたのは、既定の Markdown のままの構成)
2. サービスアカウントを作り、JSON の鍵を作る (鍵のファイルはリポジトリの外に置く)。サービスアカウントにロールは要りません
3. 通知を受け取る人は、Chat の「新しいチャット」の宛先の欄にアプリ名を入れて、候補のアプリを選び、インストールして DM を開く。
   公開していない (組織の中だけの) アプリは、「アプリを検索」(Marketplace の検索) には出ません。DM は、本人がこの操作をするまでありません
4. スペースに投稿するなら、そのスペースの入力欄で `@アプリ名` を候補から選んで送る (アプリがスペースに追加されます)

### 利用者の `users/数字` を調べる

宛先に使う `users/数字` は、Chat アプリの鍵で Chat API を読むと分かります (メールアドレスや、管理コンソールの利用者の ID からは引けません)。
画面なしの道具が、Example にあります (このリポジトリを取ってきて動かします。読むだけで、投稿はしません):

```powershell
dotnet run --project Source/Example/Tools/ListChatUsers -- <サービス アカウントの JSON の鍵のファイル>
```

```text
利用者	表示名	DM	スペース
users/100000000000000000001	利用者 A	あり	案件の連絡
users/100000000000000000003	利用者 C	なし	案件の連絡
```

- 出るのは、Chat アプリをインストールして DM を開いた人 (DM が「あり」) と、Chat アプリのいるスペースのメンバーです。どちらでもない人は出ません
  **Chat アプリの構成の「公開設定」に入れただけの人は出ません** (公開設定は、アプリを見つけてインストールしてよい人を決めるだけです。アプリと本人の DM は、本人がインストールして DM を開くまでありません。公開設定の名簿を読む口は、Chat アプリの鍵にはありません)。
  公開設定に入れた後、各自がアプリをインストールして DM を開いてから、この道具を流します
- DM が「なし」の人には、DM の通知 (メンションの通知) は届きません。本人がアプリをインストールして DM を開くと「あり」になります
- 出るのは表示名だけです。**メールアドレスは出ません** (Google が返しません)。同じ表示名の人は、この一覧では見分けられません
- 出力はタブ区切りです (一覧は標準出力、件数と注意は標準エラー)。ファイルに落として、スプレッドシートに貼り付けられます
- 鍵のファイルを書かなければ、環境変数 `GoogleChat__ServiceAccountKeyFile` を使います
- 自分のコードから呼ぶなら `await new GoogleChatMembers(settings).ListAsync()` です (設定で使うのは、鍵・`TimeoutSeconds`・`ApiUrl`・`TokenUrl` だけ。失敗は `GoogleWorkspaceException`)。
  返るのは、スペース 1 つにつき 1 件の `GoogleChatMember` (`UserResourceName`・`DisplayName`・`SpaceName`・`IsDirectMessage`・`SpaceDisplayName`) で、スペースの `spaces/...` もここから分かります

> 実物の Google Chat で流しました (相手は、利用者 2 人との DM と、その 2 人がメンバーのスペース)。公開設定に入れただけの人は出ず、その人がアプリをインストールすると出ること、アプリをアンインストールしても、スペースのメンバーなら「DM なし」で出ることも見ました。
> 見ていないこと: 組織の外の利用者・スペースが多いときの続きのページ。
> 鍵は、Chat アプリのプロジェクトのサービス アカウントのものなら、どれでも同じ一覧が出ました (Chat アプリ用に作ったものでなくても。下の「制限」の「Chat アプリの身元」)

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
  リンクを押した後の動き (ブラウザーでアプリが開く・ログイン・目的の画面) は、コネクターの外のことです。サンプルアプリのメンションの通知で、PC のブラウザーで目的の画面が開くことは確かめました (2026-12-22)。スマートフォンでの開き方は見ていません (ふつうの Web のリンクを開くのと同じ見込みです)
- `MessageId` は `client-` + 小文字の英数字と `-` (`client-` の後は 56 文字まで)。`RequestId` と一緒に、同じ通知を送り直しても投稿が重ならないようにするために使います

## 結果 (`GoogleChatNotificationResult`)

`SendAsync` は例外を投げません (作るときの設定の誤りだけが例外)。

| `Status` | 意味 |
|---|---|
| `Sent` | 投稿できた (`MessageName` に投稿の名前) |
| `Failed` | 送っていない。`ReasonCode` が理由。`Retryable` が true なら、後で同じ値で送り直してよい |
| `Unknown` | 投稿されたか分からない。同じ `RequestId`・`MessageId` で送り直せば重なりません |

- やり直すのは 429 (送りすぎ) だけで、`Retry-After` を待ちます (60 秒を超える指定は待たずに `Failed`・`Throttled`)。
  `Retry-After` が無いときの間は 1 秒・2 秒・4 秒です。応答が 1 分ごとの割り当ての形 (スプレッドシートの API で実物に見た形) なら、4 秒・8 秒・16 秒になります (Chat の 429 が、その形で返るかは見ていません)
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
- **Chat アプリの身元は、サービス アカウントでなくプロジェクトです** (実物で見ました。2026-12-22): Chat アプリを構成したプロジェクトにあるサービス アカウントの鍵は、Chat アプリ用に作ったものでなくても、どれも Chat アプリとして読めて、**投稿もできます**
  (スプレッドシート用のサービス アカウントの鍵で、DM を引く・スペースに投稿する・利用者の一覧を読む、が通りました。同じ `requestId` を Chat アプリ用の鍵で送ると、初めの投稿が返ります = 同じアプリとして扱われます)。
  スプレッドシートと Chat を同じプロジェクトにするなら、スプレッドシート用の鍵も、Chat に投稿できる鍵として管理してください。分けたいときは、Chat アプリを別のプロジェクトに作ります (別のプロジェクトの鍵が Chat アプリになれないことは、確かめていません)
- 利用者の `users/数字` は、管理コンソールの利用者のページの URL にある ID (英数字) とは別のものです (その ID を渡すと 400 で断られます)。
  その利用者がアプリを入れた DM か、アプリのいるスペースのメンバーの一覧から引けます (上の「利用者の `users/数字` を調べる」)。Directory API の `id` と同じ値か、は確かめられていません

## メンションの通知を Google Chat に送る

Codeer.LowCode.Blazor.Extras の RichTextField でメンションされた人に、Google Chat の通知を出せます。パッケージ `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras` の `GoogleChatMentionNotifier` を、Extras の届け方の口 (`IPersonalNotifier`) に差し込みます。
メンションされた人と Chat アプリのダイレクト メッセージに、題 (送った人の名前の入った 1 行) と、元のレコードの画面へのリンクを投稿します。通知メールと一緒にも、Google Chat だけでも使えます。

> Codeer.LowCode.Blazor.Extras.Server 0.42.0 以上が要ります (届け方の口 `IPersonalNotifier` の入った版。本体は 1.4.1 以上)。
> **実物の Google Chat で通しました** (相手は利用者 2 人。自分へのメンションと、ほかの利用者へのメンション。Example の画面でメンションして保存 → その人と Chat アプリの DM にだけ題とリンクの投稿が出る → リンクで元の画面が開く。
> 題の `*` `_` が書式になること・`<` `>` が全角の文字で出ること・DM を開いていない人の理由がサーバーのログに出ることも見ました)。
> ほかの動き (応答が届かないとき・設定の誤りなど) は、モックの Chat API を相手に確かめたものです (届け方の単体のテストと、Example の画面からの通しのテスト)。
> 組み込んだ例は Example にあります ([Example.md](Example.md) の「メンションの通知を Google Chat に送る」)。

届け方の口の動き (いつ送るか・だれに届かないか・失敗の扱い) は、Extras の文書 (`Docs/RichTextField.md` の「メール以外の届け方 (Teams など)」) にあります。ここには Google Chat の側のことを書きます。

### 用意するもの

- 上の「準備 (Google の側)」(Chat アプリとサービス アカウントの鍵)
- 利用者のマスタ (メンションの候補の一覧が読むモジュール) に、**Google Chat の宛先の項目**。値は、その人の Chat の利用者のリソース名 (`users/数字`) です。
  **メールアドレスは使えません** (サービス アカウントの認証では、メールアドレスで DM を引けません。実物で見ました)。値の調べ方は、上の「制限」の最後の項目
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
using Codeer.LowCode.Blazor.Extras.Server.Notification;

//ExtrasApiTable の Handlers
new MentionApi(SystemConfig.Instance.Mail, MailSenderTable.Create, openScope, MentionNotifierTable.Create),

public static class MentionNotifierTable
{
    static readonly Lazy<IPersonalNotifier> _googleChat = new(() => new GoogleChatMentionNotifier(
        new GoogleChatNotifier(/* GoogleChatSettings。上の「設定」 */),
        new GoogleChatMentionNotifierSettings { LinkFormat = "https://app.example.com/Main/{ModuleName}/{RecordId}" }));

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
| `TopicTextFormat` | `{SenderName} mentioned you in {ModuleName}.` | 題 (投稿の 1 行目) のひな型。`{SenderName}`・`{ModuleName}`・`{RecordId}`・`{FieldName}` が、送った人の表示名・元のレコードのモジュール名・レコードの Id・フィールド名に置き換わります |
| `UnknownSenderName` | `?` | 送った人の表示名が空のときに、代わりに入れる名前 |
| `LinkFormat` | (なし。必須) | 投稿に付けるリンク (元のレコードの画面の URL) のひな型。例: `https://app.example.com/Main/{ModuleName}/{RecordId}`。`{ModuleName}`・`{RecordId}`・`{FieldName}` が、URL のパスの 1 区切りとしてエンコードした値に置き換わります |
| `CreateTopicText` | (なし) | 題を自分で作る関数 (モジュールごとに言い方を変えるなど)。あれば `TopicTextFormat` の代わりに使います |
| `CreateLink` | (なし) | リンクを自分で作る関数 (モジュールごとに開くページが違うなど)。あれば `LinkFormat` の代わりに使います |

- **通知に載るのは、送った人の名前の入った題と、リンクだけです。** 本文と、レコードのほかの項目の値は載りません (Extras は、届け方に渡しません)
- 既定の題は英語で、モジュールの名前 (デザインの名前) が入ります。利用者に見せる言い方にするには、`TopicTextFormat` に決まった文を書くか、`CreateTopicText` を使います
- 題のひな型に入る値は、文字として出します: 値の中の `<` `>` は全角に、制御文字 (改行も) は空白に変えます (表示名に `<users/数字>` や `<URL|文字>` を入れても、メンションやリンクになりません)。
  `*` `_` などの書式の記号は、そのまま書式になります (上の「制限」。表示名が `*星* _線_ <users/1>` の人が送ると、題は「**星** *線* ＜users/1＞ さんが…」と出ました)。`CreateTopicText` で作った題は変えずに渡すので、`<` `>` を含むと送らずに失敗で返します
- リンクは https で、オリジンが `GoogleChatSettings.AllowedLinkOrigins` にあるものだけです (無ければ、送らずに失敗で返します)。`http://localhost` のアプリへのリンクは送れません
- 設定の誤り (題のひな型が空・リンクのひな型が https の URL にならない) は、作るとき (`new`) に例外になります

### 送れなかったとき

`GoogleChatMentionNotifier` は、失敗しても例外を投げずに結果で返します。Extras は、送れなかった通知をサーバーのログに出すだけで、送り直しません (画面には出ません。保存は成功します)。

| 結果 | 内容 |
|---|---|
| `Sent` | Google Chat が投稿を受け付けた (通知が出たか・読まれたかではありません。上の「制限」) |
| `Failed` | 送れなかった。宛先が `users/数字` でない (`InvalidDestination`)・その人が Chat アプリとの DM を開いていない (`DirectMessageNotFound`)・リンクが許可したオリジンでない (`LinkNotAllowed`)・メンション以外の種類の通知、など |
| `Unknown` | 送ったが応答を受け取れず、投稿があるかも確かめられなかった (`NotConfirmed`) |

- ログの行は `Mention notification by 'GoogleChat' to user '<ユーザーの Id>' failed: Failed: Google Chat: DirectMessageNotFound (…)` の形です。理由は、理由のコード (上の「結果」の表) と短い説明だけで、**宛先の値・鍵・トークン・Google の文言は入りません**
- 投稿の ID は、呼ばれるたびに新しく作ります (Extras は 1 人につき 1 回だけ呼び、送り直しません)。応答が届かなかったときは、`GoogleChatNotifier` がその ID で投稿を読んで確かめます
- 回数の上限で断られたとき (429) は、`GoogleChatNotifier` の中で待って送り直します。Extras は時間の上限を掛けないので、1 人への送信が分の単位で掛かることがあります
- 宛先の項目が空の人には、届け方が呼ばれません (Extras の動き。ログにも出ません)
- Chat アプリとの DM を開いていない人には届きません (メールのように、宛先が分かれば届くものではありません)。全員に届けたいときは、Chat アプリを利用者に入れてもらっておきます (上の「準備 (Google の側)」)
