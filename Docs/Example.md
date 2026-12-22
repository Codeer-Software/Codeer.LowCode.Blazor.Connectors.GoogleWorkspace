# サンプルアプリ (Source/Example) を手元で動かす

`Source/Example` は、コネクターを組み込んだ Web アプリ (Starter の Cookie 認証のテンプレート) とデザイナ、サンプルのデザインです。
Google スプレッドシートの 2 つのタブ (案件 `Projects`・依頼 `Requests`) につないで、一覧・検索・詳細・保存・集計を試せます。
Google のアカウントが無くても、このリポジトリのモック (`Source/GoogleWorkspace.Mock`) につないで動かせます。

**2026-12-14 時点: モックにつないで、この手順 (メタ情報の更新・DB の作成・デプロイ (デザイナの CLI)・起動) を行い、ブラウザの画面で一覧と集計を確かめました。
一覧・検索・並び・詳細・追加・更新・削除・保存の失敗の文言は SeleniumTest (モック相手) で確かめています。**

**2026-12-18: 実物の Google スプレッドシート (検証用のブック) につないで、ブラウザの画面で確かめました。** 一覧 (先頭ゼロ・0 円・日本語・日付)・案件名の部分一致の検索・金額の順の並べ替え・
詳細 (案件と、その依頼の一覧)・依頼の一覧 (案件へのリンクの表示)・案件ごとの依頼の金額 (クロス集計)・追加・更新・削除と、セルのエラーがあるときの文言です。
DB と App.zip は、SeleniumTest と同じ作り方で一時フォルダに作り、アプリのビルド出力を環境変数で起動しました (下の 2・4・5 のデザイナの手順と `start-example.ps1` は、実物では通していません)。

| フォルダ | 内容 |
|---|---|
| `LowCodeApp.Server` / `LowCodeApp.Client` / `LowCodeApp.Client.Shared` | Web アプリ (.NET 10)。コネクターの組み込みは `LowCodeApp.Server/Infrastructure/DataService.cs`。保存の失敗の文言は `Infrastructure/ExceptionHandlerUtils.cs` |
| `LowCodeApp.Designer` | コネクターを組み込んだデザイナ (WPF・.NET 8)。結線は `App.xaml.cs` と `DbAccessorFactory.cs` |
| `Design` | サンプルのデザイン (案件・依頼・案件ごとの依頼の金額・ユーザー・ユーザーの管理)。データソース名は `GoogleSheets` |
| `Design/ServerFiles/googlesheets.GoogleSheets.metadata.json` | 表の定義 (モックの初期データから作ったもの。タブの ID は 101・102) |
| `Data/main.sql` | ログインするユーザーの表と、最初のユーザー (admin / admin。管理者) |
| `Data/start-example.ps1` | アプリを起動するスクリプト |
| `Tools/UpdateMetadata` | メタ情報のファイルを、画面なしでスプレッドシートから取り直す道具 |

.NET 10 の SDK・Visual Studio (WPF のビルド)・PowerShell 7 が要ります。Elaphos のライセンスを登録したマシンで動かします。以下のパス・ポートは例です。

## 1. つなぐ先を決める

### モックにつなぐ (Google のアカウントなし)

```powershell
dotnet run --project Source/GoogleWorkspace.Mock
```

`http://localhost:5091` で待ち受けます。データはプロセスの中だけにあり、止めると初期データに戻ります ([GoogleWorkspaceMock.md](GoogleWorkspaceMock.md))。
モックは鍵の署名を確かめないので、サービス アカウントの鍵は形の正しい RSA の鍵なら何でも通ります。デザイナの設定に書く鍵のファイルは、例えば次で作ります。

```powershell
$rsa = [System.Security.Cryptography.RSA]::Create(2048)
@{ type = 'service_account'; client_email = 'example@mock-project.iam.gserviceaccount.com'; private_key = $rsa.ExportPkcs8PrivateKeyPem() } |
    ConvertTo-Json | Set-Content C:\Codeer.LowCode.Blazor.Local\mock-service-account.json
```

接続文字列:

```
Provider=GoogleSheets;SpreadsheetId=mock-spreadsheet-0001;Sheets=Projects:101:ProjectId,Requests:102:OperationId;ServiceAccountKeyFile=C:/Codeer.LowCode.Blazor.Local/mock-service-account.json;AllowWrite=true;ApiUrl=http://localhost:5091/;TokenUrl=http://localhost:5091/token
```

### 実物の Google スプレッドシートにつなぐ

1. Google Cloud のプロジェクトで Sheets API を有効にし、サービス アカウントと JSON の鍵を作る (鍵はリポジトリの外に置く)
2. スプレッドシートを作り、タブを 2 つ用意して 1 行目に見出しを入れる。データはモックの初期データ (`Source/GoogleWorkspace.Mock/mock-data.json`) と同じ形にする

   | タブ | 見出し (1 行目) |
   |---|---|
   | 案件 (名前は自由) | ProjectId・Name・Owner・Status・Amount・DueDate (ProjectId は書式「書式なしテキスト」にすると先頭ゼロが残る。Amount は数値・DueDate は日付の書式) |
   | 依頼 (名前は自由) | OperationId・ProjectId・Title・Status・Amount・RequestDate |

3. スプレッドシートをサービス アカウントのメールアドレスに共有する (書き込みも試すなら編集者)
4. タブの ID (URL の `#gid=` の数字) を調べ、接続文字列を作る

```
Provider=GoogleSheets;SpreadsheetId=<URL の /d/ と /edit の間>;Sheets=Projects:<案件のタブの ID>:ProjectId,Requests:<依頼のタブの ID>:OperationId;ServiceAccountKeyFile=<鍵のパス>;AllowWrite=true
```

表名 (`Projects`・`Requests`) はデザインの `DbTable` の名前なので変えません。

## 2. デザイナの設定を作る

`Source/Example/Design/designer.settings.Development.json` を作ります (リポジトリには入れません。`.gitignore` に入れてあります)。

```json
{
  "ConnectionStrings": {
    "Main": "Data Source=C:/Codeer.LowCode.Blazor.Local/Data/googleworkspace_example.db;",
    "GoogleSheets": "<1 の接続文字列>"
  },
  "CurrentDeployInfoName": "local",
  "DeployInfo": {
    "local": {
      "DeployMethod": "FileSystem",
      "AppName": "App",
      "Directory": "C:/Codeer.LowCode.Blazor.Local/Designs/GoogleWorkspace"
    }
  }
}
```

## 3. メタ情報を更新する

デザイナも Web アプリも、表の定義を `Design/ServerFiles/googlesheets.GoogleSheets.metadata.json` から読みます (スプレッドシートには取りに行きません)。
リポジトリのファイルはモックの初期データから作ったものです。モックにつなぐならそのままで動きます。
実物につなぐときも、タブの列 (見出しと型) が上の表のとおりなら、そのままで動きます (ファイルのタブの ID・名前は手がかりで、実行には接続文字列の `Sheets` を使います。2026-12-18 に実物で確かめました)。
列を変えたタブにつなぐときは取り直してください。取り直すと、実物のタブの ID と名前がファイルに入ります (公開するリポジトリには入れないでください。デザインのフォルダを写してから取り直すと、元のファイルは変わりません)。

デザイナをビルドして (WPF なので Visual Studio の MSBuild)、`Source/Example/Design/app.clprj` を開き、メニュー Tools > Google スプレッドシートのメタ情報を更新 を実行します。画面なしで行うなら:

```powershell
dotnet run --project Source/Example/Tools/UpdateMetadata -- Source/Example/Design
```

接続文字列は、デザイナの設定の `ConnectionStrings:GoogleSheets`、無ければ環境変数 `ConnectionStrings__GoogleSheets` を使います。

## 4. ログインするユーザーの DB を作る

`C:\Codeer.LowCode.Blazor.Local\Data` のフォルダを作ってから、デザイナの `sql` コマンドで `Data/main.sql` を流します。

```
LowCodeApp.Designer.exe sql Source/Example/Design --datasource Main --file Source/Example/Data/main.sql --out sql-result.json
```

## 5. デザインを送る

デザイナで `Source/Example/Design/app.clprj` を開き、デプロイします (画面なしなら、デザイナの設定の `DeployInfo.local` に `"AllowCliDeploy": true` を足して `LowCodeApp.Designer.exe deploy Source/Example/Design --out deploy-result.json`)。
`C:\Codeer.LowCode.Blazor.Local\Designs\GoogleWorkspace\App.zip` ができます。アプリの `appsettings.Development.json` の `DesignFileDirectory` がこのフォルダを指しています。

## 6. アプリを起動する

```powershell
pwsh Source/Example/Data/start-example.ps1          # デザイナの設定の接続文字列でつなぐ
pwsh Source/Example/Data/start-example.ps1 -Mock    # モック (http://localhost:5091) につなぐ。鍵は一時フォルダに作る使い捨て
```

`http://localhost:5085` を開き、admin / admin でログインします。

- Google スプレッドシートの接続文字列は `appsettings` に書かず、環境変数 `ConnectionStrings__GoogleSheets` で渡します。スクリプトは、`-Mock` ならモック用の接続文字列を、そうでなければデザイナの設定の接続文字列を環境変数に入れます (設定が無ければ、既にある環境変数を使います)
- データの読み書きは、サービス アカウントの権限で行います。利用者ごとの読み書きの制限は Elaphos のモジュールの権限で決めます
- 案件番号 (`ProjectId`) は手で入れます。新規作成の画面に、依頼のある案件の番号を入れると、その案件の依頼が下の一覧に出て、保存は「不正な入力があります」で止まります (スプレッドシートには何も書かれません。2026-12-18 に、実物とモックの両方につないだ画面で見ました)。
  コネクターまで届く前に、Elaphos の画面の入力の検査が止めています (一覧に出た依頼の行の検査と見ています。行のどの項目で止まるかは確かめていません。同じ依頼の行が出ている既存の案件の更新は通ります)。
  依頼の無い案件の番号を入れたとき (SeleniumTest がモック相手に確かめています)・保存の途中でほかの人が行を動かしたときは、「Google スプレッドシートに保存できませんでした。ほかの行とキーが重なっているか、保存の途中でほかの人が行を動かしました。…」で止まります
- Google が保存を断ったときは「Google スプレッドシートに保存できませんでした。入力した値の形式と、スプレッドシートのタブ (見出し・数式の列・セルの値) を確かめてください。」、Google が応答を返さなかった・サーバーのエラーのときは「Google スプレッドシートへの書き込みの結果を確認できませんでした。…変更履歴で確かめてから、操作し直してください。」が先頭に出ます。その後ろに、開発の環境では Google の文言、本番の環境では「サーバーでエラーが発生しました。(Id: …)」が続き、原文はログに出ます
- 書き込む権限が無いとき (共有が「閲覧者」・保護された範囲の「編集できるユーザー」にサービス アカウントが入っていない) は「Google スプレッドシートに書き込む権限がありません。…」を文言の先頭に付けます
- スプレッドシートへの書き込みはトランザクションに入りません。保存が途中で失敗すると、書き込み済みの行は残ります (画面のエラーの文言に、残った行が出ます)

## テスト

- `Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest`: この Example のサーバーとモックをテストの中で起動して、ブラウザで操作します (Chrome が要ります)。`dotnet test` で流せます。
  ログインの DB と App.zip はテストが一時フォルダに作るので、上の 2〜6 の手順は要りません
- `Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest`: この Example のデザイナを起動して、メタ情報の案内と更新を確かめます (VS の MSBuild でビルドしてから `dotnet test --no-build`)
