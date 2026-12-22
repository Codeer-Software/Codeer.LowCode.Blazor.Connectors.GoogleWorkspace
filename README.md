# Codeer.LowCode.Blazor.Connectors.GoogleWorkspace

Elaphos (Codeer.LowCode.Blazor) を Google Workspace につなぐコネクターです。2 つの機能を持ちます (片方だけでも使えます)。

- **Google スプレッドシート**: モジュールを Google スプレッドシートのタブ (シート) に結び付けます。DB のテーブルのモジュールと同じ作りで、一覧・検索・集計・リンク・追加・更新・削除ができます
- **Google Chat の通知**: Google Chat の利用者 1 人の DM か、許可したスペースに、定型文とアプリへのリンクを投稿する部品です (`GoogleChatNotifier`)

どちらも Google のサービスアカウントの鍵で Google の API を呼びます。Google の SDK は使いません。

> **実物の Google で確かめたのは、スプレッドシートの一部と Google Chat の投稿です** (スプレッドシートは 2026-12-17・18・21。Google Workspace の組織の中の検証用のブックで、トークンの取得・列の型の推定・読み出し・追加 / 更新 / 削除)。
> Google Chat の通知は、Chat アプリの準備と、DM・スペースへの投稿を実物で確かめました (2026-12-18)。Google が返すエラーは、応答の形と、コネクターを通した例外の種類 (存在しないブック・共有していないブック・閲覧者の書き込み・保護された範囲など) を実物で見ました (2026-12-18・21。429 と 5xx は見ていません)。サンプルアプリは、実物につないだ画面で、読み出しと追加 / 更新 / 削除を確かめました (2026-12-18)。保護された範囲への書き込みと、共有ドライブに置いたブックも実物で確かめました (2026-12-21)。Google が 429 / 5xx を返したときの動き・Chat の投稿のリンクを押した後の動きなどは、まだ実物で確かめていません。ほかは、このリポジトリのモック (`Source/GoogleWorkspace.Mock`) とテストの中の偽物の HTTP で確かめただけです。
> 確かめた範囲は [CLAUDE.md](CLAUDE.md) の「確認済み・未確認・未実装」、残りは [Docs/TODO.md](Docs/TODO.md) にあります。

## 使い方

| パッケージ | 入れる所 |
|---|---|
| `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server` | Web アプリのサーバー (ホスト) |
| `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer` | デザイナのアプリ |
| `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras` | Web アプリのサーバー (Codeer.LowCode.Blazor.Extras のメンションの通知を Google Chat に出すときだけ) |

(NuGet にはまだ公開していません。)

### Google スプレッドシート

データソースの設定 (`appsettings.json` と、デザイナの設定):

```json
{
  "Name": "Ledger",
  "DataSourceType": "Connector",
  "ConnectionString": "Provider=GoogleSheets;SpreadsheetId=<スプレッドシートの ID>;Sheets=Projects:101:ProjectId,Requests:102:OperationId;ServiceAccountKeyFile=C:\\secrets\\sa.json;AllowWrite=false"
}
```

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

詳しくは [Docs/GoogleSheets.md](Docs/GoogleSheets.md)。

### Google Chat の通知

```csharp
var notifier = new GoogleChatNotifier(new GoogleChatSettings
{
    ServiceAccountKeyFile = @"C:\secrets\chat-sa.json",
    AllowedLinkOrigins = ["https://app.example.com"],
});
var result = await notifier.SendAsync(new GoogleChatNotification(
    new ChatDirect("users/123456789012345678901"), "点検記録でメンションされました",
    new Uri("https://app.example.com/Main/Project/000031"), Guid.NewGuid(), "client-mention-0001"));
//result.Status は Sent / Failed / Unknown (例外は投げません)
```

詳しくは [Docs/GoogleChat.md](Docs/GoogleChat.md)。

Codeer.LowCode.Blazor.Extras の RichTextField でメンションされた人に通知を出すなら、パッケージ `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras` の `GoogleChatMentionNotifier` を、Extras の届け方の対応表に並べます
(同じ文書の「メンションの通知を Google Chat に送る」。2026-12-22 に、実物の Google Chat で、利用者 1 人を相手に通しました)。

## サンプルアプリとテスト

- `Source/Example`: コネクターを組み込んだ Web アプリ・デザイナ・サンプルのデザイン (案件と依頼の台帳)。Google のアカウントが無くても、モックにつないで動かせます。手順は [Docs/Example.md](Docs/Example.md)
- `Source/GoogleWorkspace.Mock`: Google の API のモック ([Docs/GoogleWorkspaceMock.md](Docs/GoogleWorkspaceMock.md))
- テスト: 単体 (`.Test`。実物の Google を相手にする `Live/` は環境変数が無ければ飛ばします)・ブラウザ (`.SeleniumTest`)・デザイナ (`.DesignerTest`)

## ライセンス

MIT ([LICENSE](LICENSE))。
