# Codeer.LowCode.Blazor.Connectors.GoogleWorkspace

[Elaphos](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual) (NuGet: `Codeer.LowCode.Blazor`) を Google Workspace につなぐコネクターです。2 つの機能を持ちます (片方だけでも使えます)。

- **Google スプレッドシート**: モジュールを Google スプレッドシートのタブ (シート) に結び付けます。DB のテーブルのモジュールと同じ作りで、一覧・検索・集計・リンク・追加・更新・削除ができます
- **Google Chat の通知**: Google Chat の利用者 1 人の DM か、許可したスペースに、定型文とアプリへのリンクを投稿する部品です (`GoogleChatNotifier`)

どちらも Google のサービスアカウントの鍵で Google の API を呼びます。Google の SDK は使いません。

Microsoft 365 版 (SharePoint のリスト・Teams の通知) との違いと使い分けは、[Docs/ComparisonWithM365.md](Docs/ComparisonWithM365.md) にあります。

> **実物の Google で確かめた範囲** (2026-12-17〜28。Google Workspace の組織 1 つの中の、検証用のスプレッドシートと、利用者 2 人・テスト用のスペース):
>
> - **スプレッドシート**: トークンの取得・列の型の推定・読み出し・追加 / 更新 / 削除。保護された範囲・閲覧者で共有したスプレッドシート・共有ドライブに置いたスプレッドシート・Sheets API を有効にしていないプロジェクトで出る、例外の種類と文言
> - **Google Chat の通知**: Chat アプリの準備・DM とスペースへの投稿・送り直しても投稿が重ならないこと
> - **メンションの通知**: サンプルアプリの画面でメンションして保存すると、その人の DM に投稿が出て、投稿のリンクで元の画面が開くこと
> - **サンプルアプリ**: 実物につないだ画面での、読み出しと追加 / 更新 / 削除
>
> **実物で確かめていないこと**: Google が 5xx を返したときの動き (429 は、スプレッドシートの API で見ました)・設定の違う組織 (組織の外との共有を止めている、など) での動き・スマートフォンで投稿のリンクを開いたときの動き (ふつうの Web のリンクを開くのと同じ見込みです)。
> ここに無い動きは、このリポジトリのモック (`Source/GoogleWorkspace.Mock`) とテストの中の偽物の HTTP で確かめただけです。
> 確かめた範囲の一覧は [Docs/VerifiedBehavior.md](Docs/VerifiedBehavior.md)、残りは [Docs/TODO.md](Docs/TODO.md) にあります。手順書ごとの記録は、それぞれの文書の終わりの「確認の履歴」にあります。

## 読む人ごとの文書

| 読む人 | 読む文書 |
|---|---|
| 導入する人 (Google Cloud のプロジェクトを用意する人・スプレッドシートの持ち主) | [Docs/Admin-GoogleSheets.md](Docs/Admin-GoogleSheets.md)・[Docs/Admin-GoogleChat.md](Docs/Admin-GoogleChat.md)。作業の一覧は、下の「導入する人がすること」 |
| アプリを組み込む人 (開発者) | [Docs/GoogleSheets.md](Docs/GoogleSheets.md)・[Docs/GoogleChat.md](Docs/GoogleChat.md)。あらましは、下の「使い方」 |
| このリポジトリのコードを直す・機能を足す人 | [Docs/Handover.md](Docs/Handover.md) |

## 導入する人がすること

使い始める前に、導入する人 (情報システムの担当・スプレッドシートの持ち主) が手でする作業があります。コネクターが代わりにする作業はありません。
アプリを組み込む人 (開発者) は、ここで控えた値 (鍵のファイル・ID) を受け取って、設定に書きます。
Google Workspace の特権管理者でなければできない操作は、見つかっていません (組織の設定によっては、先に管理者への確認が要ります。それぞれの手順の「先に管理者に確かめること」)。

**Google スプレッドシートを使うとき** (手順は [Docs/Admin-GoogleSheets.md](Docs/Admin-GoogleSheets.md))

| 作業 | どこでするか |
|---|---|
| Google Sheets API を有効にする | Google Cloud コンソール |
| サービスアカウントを作り、JSON の鍵を作る | 同じ |
| 使うスプレッドシートを、サービスアカウントのメールアドレスに共有する (読むだけなら閲覧者、書き込むなら編集者) | スプレッドシートの共有 |
| スプレッドシートの ID と、使うタブの ID を控える | スプレッドシートの URL |
| 使うタブを、表として読める形に直す (見出しは 1 行・1 つのタブに表は 1 つ・列に型を混ぜない、など) | スプレッドシート |

**Google Chat の通知を使うとき** (手順は [Docs/Admin-GoogleChat.md](Docs/Admin-GoogleChat.md))

| 作業 | どこでするか |
|---|---|
| Google Chat API を有効にし、Chat アプリを構成する | Google Cloud コンソール |
| サービスアカウントを作り、JSON の鍵を作る | 同じ |
| 通知を受け取る人に、Chat アプリをインストールして DM を開いてもらう | 利用者それぞれの Google Chat |
| メンションの通知を使うなら、アプリのユーザーに Google Chat の宛先 (`users/数字`) を入れる | アプリのユーザーの画面 (値は、Chat アプリの鍵で一覧にして調べます) |

使い始めた後も続く作業:

- **タブの列・見出し・数式を変える**: 先に、アプリを組み込む人に伝えます (開発者の側で、メタ情報の更新とアプリへの配り直しが要ります。表の中の列を変えると、それまで、その表が読めなくなります)
- **台帳をまとめて直す**: 列を足す・見出しを書き換える・まとめて貼り直す作業は、アプリの利用者が保存していない時間にします
- **通知を受け取る人が増える**: その人に Chat アプリをインストールしてもらい、アプリのユーザーに宛先を入れます (入れていない人には届きません)
- **鍵の管理**: 鍵のファイルを持つ人は、サービスアカウントに共有したスプレッドシートを全部読めます。止めたいときの手順は、それぞれの文書の「止めたいとき・知っておくこと」にあります

## 使い方

| パッケージ | 入れる所 |
|---|---|
| `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server` | Web アプリのサーバー (ホスト) |
| `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer` | デザイナのアプリ |
| `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras` | Web アプリのサーバー (Codeer.LowCode.Blazor.Extras のメンションの通知を Google Chat に出すときだけ) |

(NuGet にはまだ公開していません。)

前提: 本体 `Codeer.LowCode.Blazor` 1.4.1 以上。パッケージは .NET 8 向けです (`.Extras` は `Codeer.LowCode.Blazor.Extras.Server` 0.42.0 以上)。

### Google スプレッドシート

先に、Google の側で 3 つ用意します (導入する人の作業です。手順は [Docs/Admin-GoogleSheets.md](Docs/Admin-GoogleSheets.md)):

1. Google Cloud のプロジェクトで Google Sheets API を有効にする
2. サービスアカウントを作り、JSON の鍵を作る
3. 使うスプレッドシートを、サービスアカウントのメールアドレスに共有する (読むだけなら閲覧者、書き込むなら編集者)

データソースと接続文字列の設定 (`appsettings.json` と、デザイナの設定):

```json
{
  "DataSources": [
    { "Name": "Ledger", "DataSourceType": "Connector" }
  ],
  "ConnectionStrings": {
    "Ledger": "Provider=GoogleSheets;SpreadsheetId=<スプレッドシートの ID>;Sheets=Projects:101:ProjectId,Requests:102:OperationId;ServiceAccountKeyFile=C:\\secrets\\sa.json;AllowWrite=false"
  }
}
```

コネクターが読むのは、データソースの `ConnectionString` です。上は、このリポジトリの Example (Starter のホスト) の形で、ホストが `ConnectionStrings:<データソースの名前>` の値をデータソースの `ConnectionString` に入れます
(データソースの項目の中に `ConnectionString` を書いても、Example のホストは上書きするので、使われません)。接続文字列は、環境変数 `ConnectionStrings__Ledger` でも渡せます。動かせる形は [Docs/Example.md](Docs/Example.md)。

`Sheets` には、使うタブを `表名:タブの ID:キーの列の見出し` で並べます (キーにできるのは 1 列だけです。タブの ID は、タブを開いたときの URL の `#gid=` の後の数字)。
既定は読むだけです。書き込むときは `AllowWrite=true` にします。

ホスト (サーバー):

```csharp
var connectors = GoogleSheetsConnection.FromDataSources(dataSources)
    .Select(e => (IDataSourceConnector)new GoogleSheetsConnector(e, GoogleSheetsMetadataFile.FromDeployedDesign(designFileDirectory)))
    .ToArray();
var dbAccessor = new DbAccessor(dataSources) { Connectors = connectors };
```

デザイナ:

```csharp
//OnStartup
GoogleWorkspaceDesignerInitializer.Initialize(environment);   //base.OnStartup(e) の前
base.OnStartup(e);
GoogleWorkspaceDesignerInitializer.Setup(environment);        //base.OnStartup(e) の後

//IDbAccessorFactory の実装
new DbAccessor(dataSources) { Connectors = GoogleWorkspaceDesignerInitializer.CreateConnectors(dataSources) };
```

表の定義は、デザイナのメニュー **Tools > Google スプレッドシートのメタ情報を更新** でデザインのプロジェクトに保存し、デザインと一緒に配ります。

主な制限:

- 読み出しのたびに、タブを丸ごと読みます。1 つのタブは、既定で 5,000 行までです (`MaxRows`。超えるとエラー。約 5,000 行で、1 回の読み出しは 1 秒ほど)
- Google の API の割り当てがあります: サービス アカウント 1 つにつき、読み出しが 1 分に 60 回、書き込みが 1 分に 60 回まで (既定。画面の読み出し 1 回で、タブ 1 つにつき 2 回使います。利用者の全員で分け合います)。超えると、コネクターは 30 秒ほどまで待ってやり直し、それでも通らなければエラーにします
- 書き込めるのは、キーの列を指定した表だけです。トランザクションと楽観ロックはありません (1 行ずつ確定します)
- 認証はサービスアカウントだけです (ログインした本人の権限では読み書きしません)
- 見出しが複数行の表・添付ファイルは扱えません

設定の項目・動き・制限の全部は [Docs/GoogleSheets.md](Docs/GoogleSheets.md)。タブの直し方と、スプレッドシートの持ち主が守ることは [Docs/Admin-GoogleSheets.md](Docs/Admin-GoogleSheets.md)。

### Google Chat の通知

先に、Google の側で 3 つ用意します (導入する人の作業です。手順は [Docs/Admin-GoogleChat.md](Docs/Admin-GoogleChat.md)):

1. Google Cloud のプロジェクトで Google Chat API を有効にし、Chat アプリを構成する
2. サービスアカウントを作り、JSON の鍵を作る
3. 通知を受け取る人が、それぞれ Chat でアプリをインストールして DM を開く (アプリの側からは DM を作れません)

```csharp
var notifier = new GoogleChatNotifier(new GoogleChatSettings
{
    ServiceAccountKeyFile = @"C:\secrets\chat-sa.json",
    AllowedLinkOrigins = ["https://app.example.com"],
});
//通知 1 通につき 1 回だけ作る ID (送り直すときは、保存しておいた同じ ID を使います。同じ ID の 2 通目は、送り直しとして扱われ、投稿されません)
var id = Guid.NewGuid();
var result = await notifier.SendAsync(new GoogleChatNotification(
    new ChatDirect("users/123456789012345678901"), "点検記録でメンションされました",
    new Uri("https://app.example.com/Main/Project/000031"), id, $"client-{id:N}"));
//result.Status は Sent / Failed / Unknown (例外は投げません)
```

- 宛先は、Chat の利用者のリソース名 (`users/数字`) です。**メールアドレスは使えません。**
  `users/数字` は、Chat アプリの鍵で一覧にできます (`GoogleChatMembers`。画面なしの道具が Example の `Tools/ListChatUsers` にあります。
  出るのは、アプリを入れた人とアプリのいるスペースのメンバーの、ID と表示名です。[Docs/Admin-GoogleChat.md](Docs/Admin-GoogleChat.md) の「利用者の `users/数字` を調べる」)
- DM を開いていない人には送りません (結果は `Failed`。共有のスペースへ回しません)
- `Sent` は「投稿できた」で、「通知が出た」ではありません (受け取る人が DM をミュートしていても同じです)
- Chat アプリを作ったプロジェクトのサービス アカウントの鍵は、**どれも Chat アプリとして投稿できます** (スプレッドシート用に作った鍵でも。実物で見ました)。同じプロジェクトにするなら、どの鍵も Chat に投稿できる鍵として管理してください

設定の項目・結果の読み方・制限の全部は [Docs/GoogleChat.md](Docs/GoogleChat.md)。

Codeer.LowCode.Blazor.Extras の RichTextField でメンションされた人に通知を出すなら、パッケージ `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras` の `GoogleChatMentionNotifier` を、Extras の届け方の対応表に並べます
(同じ文書の「メンションの通知を Google Chat に送る」。実物の Google Chat で、利用者 2 人を相手に通しました)。

## サンプルアプリとテスト

- `Source/Example`: コネクターを組み込んだ Web アプリ・デザイナ・サンプルのデザイン (案件と依頼の台帳)。Google のアカウントが無くても、モックにつないで動かせます。手順は [Docs/Example.md](Docs/Example.md)
- `Source/GoogleWorkspace.Mock`: Google の API のモック ([Docs/GoogleWorkspaceMock.md](Docs/GoogleWorkspaceMock.md))
- テスト: 単体 (`.Test`。実物の Google を相手にする `Live/` は環境変数が無ければ飛ばします)・ブラウザ (`.SeleniumTest`)・デザイナ (`.DesignerTest`)

## ライセンス

MIT ([LICENSE](LICENSE))。
