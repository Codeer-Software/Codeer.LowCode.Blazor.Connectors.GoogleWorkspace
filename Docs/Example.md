# サンプルアプリ (Source/Example) を手元で動かす

`Source/Example` は、コネクターを組み込んだ Web アプリ (Starter の Cookie 認証のテンプレート) とデザイナ、サンプルのデザインです。
Google スプレッドシートの 3 つのタブ (案件 `Projects`・依頼 `Requests`・連絡 `Notes`) につないで、一覧・検索・詳細・保存・集計と、メンションの通知 (Google Chat) を試せます。
Google のアカウントが無くても、このリポジトリのモック (`Source/GoogleWorkspace.Mock`) につないで動かせます。

**2026-12-14 時点: モックにつないで、この手順 (メタ情報の更新・DB の作成・デプロイ (デザイナの CLI)・起動) を行い、ブラウザの画面で一覧と集計を確かめました。
一覧・検索・並び・詳細・追加・更新・削除・保存の失敗の文言は SeleniumTest (モック相手) で確かめています。**

**2026-12-22: 連絡 (`Notes` のタブ) と、メンションの通知を Google Chat に出す結線を足しました (下の「メンションの通知を Google Chat に送る」)。
モックにつないだ通し (画面でメンションして保存 → モックの Chat に投稿が入る) を SeleniumTest で確かめています。同じ日に、実物の Google Chat でも通しました (DM に投稿が出て、リンクで連絡の画面が開く)。
同じ日に、本体を 1.4.1、Extras を 0.40.0 (Extras.Server は 0.42.0) に上げました (届け方の口の入った版)。**

**2026-12-18: 実物の Google スプレッドシート (検証用のスプレッドシート) につないで、ブラウザの画面で確かめました。** 一覧 (先頭ゼロ・0 円・日本語・日付)・案件名の部分一致の検索・金額の順の並べ替え・
詳細 (案件と、その依頼の一覧)・依頼の一覧 (案件へのリンクの表示)・案件ごとの依頼の金額 (クロス集計)・追加・更新・削除と、セルのエラーがあるときの文言です。
DB と App.zip は、SeleniumTest と同じ作り方で一時フォルダに作り、アプリのビルド出力を環境変数で起動しました。
**2026-12-22: 下の 2〜6 の手順 (デザイナの設定・`sql`・メニューのメタ情報の更新・デプロイ・`start-example.ps1 -Https`) も、書いてあるとおりに実物で通しました** (止まる所は出ませんでした。[Details/TestResults.md](Details/TestResults.md) の「手順書のとおりの通し」)。

| フォルダ | 内容 |
|---|---|
| `LowCodeApp.Server` / `LowCodeApp.Client` / `LowCodeApp.Client.Shared` | Web アプリ (.NET 10)。コネクターの組み込みは `LowCodeApp.Server/Infrastructure/DataService.cs`。保存の失敗の文言は `Infrastructure/ExceptionHandlerUtils.cs` |
| `LowCodeApp.Server/Extras/MentionNotifierTable.cs` | メンションの通知を Google Chat に出す届け方の対応表 (下の「メンションの通知を Google Chat に送る」) |
| `LowCodeApp.Designer` | コネクターを組み込んだデザイナ (WPF・.NET 8)。結線は `App.xaml.cs` と `DbAccessorFactory.cs` |
| `Design` | サンプルのデザイン (案件・依頼・連絡・案件ごとの依頼の金額・ユーザー・ユーザーの管理・メンションの候補用のユーザー)。データソース名は `GoogleSheets` |
| `Design/ServerFiles/googlesheets.GoogleSheets.metadata.json` | 表の定義 (モックの初期データから作ったもの。タブの ID は 101・102・103) |
| `Data/main.sql` | ログインするユーザーの表 (メンションの通知の宛先の列 `chat_user` を含む) と、最初のユーザー (admin / admin。管理者) |
| `Data/start-example.ps1` | アプリを起動するスクリプト |
| `Tools/UpdateMetadata` | メタ情報のファイルを、画面なしでスプレッドシートから取り直す道具 |
| `Tools/ListChatUsers` | メンションの通知の宛先 (Chat の利用者の `users/数字`) を、Chat アプリの鍵で一覧にする道具 |

.NET 8 と .NET 10 の SDK (モック・道具・デザイナは .NET 8)・Visual Studio (WPF のビルド)・PowerShell 7 が要ります。Elaphos のライセンスを登録したマシンで動かします。以下のパス・ポートは例です。

## 1. つなぐ先を決める

### モックにつなぐ (Google のアカウントなし)

```powershell
dotnet run --project Source/GoogleWorkspace.Mock
```

`http://localhost:5091` で待ち受けます。データはプロセスの中だけにあり、止めると初期データに戻ります ([GoogleWorkspaceMock.md](GoogleWorkspaceMock.md))。
モックは鍵の署名を確かめないので、サービス アカウントの鍵は形の正しい RSA の鍵なら何でも通ります。デザイナの設定に書く鍵のファイルは、例えば次で作ります。

```powershell
New-Item -ItemType Directory -Force C:\Codeer.LowCode.Blazor.Local | Out-Null
$rsa = [System.Security.Cryptography.RSA]::Create(2048)
@{ type = 'service_account'; client_email = 'example@mock-project.iam.gserviceaccount.com'; private_key = $rsa.ExportPkcs8PrivateKeyPem() } |
    ConvertTo-Json | Set-Content C:\Codeer.LowCode.Blazor.Local\mock-service-account.json
```

接続文字列:

```
Provider=GoogleSheets;SpreadsheetId=mock-spreadsheet-0001;Sheets=Projects:101:ProjectId,Requests:102:OperationId,Notes:103:NoteId;ServiceAccountKeyFile=C:/Codeer.LowCode.Blazor.Local/mock-service-account.json;AllowWrite=true;ApiUrl=http://localhost:5091/;TokenUrl=http://localhost:5091/token
```

### 実物の Google スプレッドシートにつなぐ

1. Google Cloud のプロジェクトで Sheets API を有効にし、サービス アカウントと JSON の鍵を作る (鍵はリポジトリの外に置く)
2. スプレッドシートを作り、タブを用意して 1 行目に見出しを入れる (連絡のタブは、連絡の画面を使うときだけ)。データはモックの初期データ (`Source/GoogleWorkspace.Mock/mock-data.json`) と同じ形にする

   | タブ | 見出し (1 行目) |
   |---|---|
   | 案件 (名前は自由) | ProjectId・Name・Owner・Status・Amount・DueDate (ProjectId は書式「書式なしテキスト」にすると先頭ゼロが残る。Amount は数値・DueDate は日付の書式) |
   | 依頼 (名前は自由) | OperationId・ProjectId・Title・Status・Amount・RequestDate |
   | 連絡 (名前は自由) | NoteId・ProjectId・Title・Body (ProjectId は案件と同じ書式。Body には、本文の HTML の文字が入る) |

3. スプレッドシートをサービス アカウントのメールアドレスに共有する (書き込みも試すなら編集者)
4. タブの ID (URL の `#gid=` の数字) を調べ、接続文字列を作る

```
Provider=GoogleSheets;SpreadsheetId=<URL の /d/ と /edit の間>;Sheets=Projects:<案件のタブの ID>:ProjectId,Requests:<依頼のタブの ID>:OperationId;ServiceAccountKeyFile=<鍵のパス>;AllowWrite=true
```

表名 (`Projects`・`Requests`) はデザインの `DbTable` の名前なので変えません。
連絡の画面も使うなら、`Sheets` に `,Notes:<連絡のタブの ID>:NoteId` を足します。足さなければ、連絡の画面だけが「table 'Notes' is not in Sheets of the connection string」のエラーになり、ほかの画面は動きます (SeleniumTest がモック相手に確かめています)。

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

2026-12-22 より前の `main.sql` で作った DB には、ユーザーの表に列 `chat_user` がありません (ユーザーの管理と、連絡の本文のメンションの候補がエラーになります)。作り直すか、`ALTER TABLE app_users ADD COLUMN chat_user TEXT;` を流します。

## 5. デザインを送る

デザイナで `Source/Example/Design/app.clprj` を開き、デプロイします (画面なしなら、デザイナの設定の `DeployInfo.local` に `"AllowCliDeploy": true` を足して `LowCodeApp.Designer.exe deploy Source/Example/Design --out deploy-result.json`)。
`C:\Codeer.LowCode.Blazor.Local\Designs\GoogleWorkspace\App.zip` ができます。アプリの `appsettings.Development.json` の `DesignFileDirectory` がこのフォルダを指しています。
デザイナで開いてデプロイすると、デザインのファイル (`Modules/` の JSON と `app.clprj`) が書き直されることがあります (項目の順・`app.clprj` の `Versions`。リポジトリのファイルは、2026-12-22 に本体 1.4.1 のデザイナが保存した形です)。試すだけなら、後で `git checkout` で戻せます。

## 6. アプリを起動する

```powershell
pwsh Source/Example/Data/start-example.ps1          # デザイナの設定の接続文字列でつなぐ
pwsh Source/Example/Data/start-example.ps1 -Mock    # モック (http://localhost:5091) につなぐ。鍵は一時フォルダに作る使い捨て
pwsh Source/Example/Data/start-example.ps1 -Https   # https://localhost:7137 で起動する (Google Chat の投稿のリンクから画面を開くとき。開発用の証明書の信頼が要る)
```

`http://localhost:5085` (`-Https` のときは `https://localhost:7137`) を開き、admin / admin でログインします。

- Google スプレッドシートの接続文字列は `appsettings` に書かず、環境変数 `ConnectionStrings__GoogleSheets` で渡します。スクリプトは、`-Mock` ならモック用の接続文字列を、そうでなければデザイナの設定の接続文字列を環境変数に入れます (設定が無ければ、既にある環境変数を使います)
- データの読み書きは、サービス アカウントの権限で行います。利用者ごとの読み書きの制限は Elaphos のモジュールの権限で決めます
- 案件番号 (`ProjectId`) は手で入れます。新規作成の画面に、依頼のある案件の番号を入れると、その案件の依頼が下の一覧に出て、保存は「不正な入力があります」で止まります (スプレッドシートには何も書かれません。2026-12-18 に、実物とモックの両方につないだ画面で見ました)。
  コネクターまで届く前に、Elaphos の画面の入力の検査が止めています (一覧に出た依頼の行の検査と見ています。行のどの項目で止まるかは確かめていません。同じ依頼の行が出ている既存の案件の更新は通ります)。
  依頼の無い案件の番号を入れたとき (SeleniumTest がモック相手に確かめています)・保存の途中でほかの人が行か列を動かしたときは、「Google スプレッドシートに保存できませんでした。ほかの行とキーが重なっているか、保存の途中でほかの人が行か列を動かしました。…」で止まります
  (文言の終わりの「何度やり直しても同じときは、管理者に連絡してください」は、やり直しても直らない形のためです。書ける列の見出しのセルを数式に変えると、メタ情報を更新するまで、その表の更新は、いつもこの文言で止まります)
- Google が保存を断ったときは「Google スプレッドシートに保存できませんでした。入力した値の形式と、スプレッドシートのタブ (見出し・数式の列・セルの値) を確かめてください。」、Google が応答を返さなかった・サーバーのエラーのときは「Google スプレッドシートへの書き込みの結果を確認できませんでした。…変更履歴で確かめてから、操作し直してください。」が先頭に出ます。その後ろに、開発の環境では Google の文言、本番の環境では「サーバーでエラーが発生しました。(Id: …)」(書き込みの結果を確認できなかったときは `(Id: …)` だけ) が続き、原文はログに出ます
  どの文言にするかは、いちばん外側の `GoogleWorkspaceException` の種類で決めます (コネクターは、種類を言い換えるときに、元の例外を内側に持ちます)。
  削除の途中でほかの人が行を動かしたとき (Google の 400 を内側に持つ `Conflict`) は「…ほかの人が行か列を動かしました…」、行に目印を付ける要求にサーバーのエラーが返ったとき (結果不明を内側に持つ、何も書いていない失敗) は、結果不明の文言を付けません (SeleniumTest がモック相手に確かめています)
- Google の API の回数の上限 (429) で、コネクターが待ってやり直しても通らなかったときは、文言の先頭に「Google の API の回数の上限に達しました。1 分ほど待ってから、操作し直してください。」が付きます
  (保存のときは「…この行は書き込んでいません。1 分ほど待ってから、保存し直してください。」)。本番の環境でも付きます。保存のときの文言は、SeleniumTest がモック相手に確かめています (読み出しのときと、本番の環境の画面では、見ていません)
- 本番の環境 (`ASPNETCORE_ENVIRONMENT=Production`) の文言は、2026-12-22 に、発行した出力 (`dotnet publish`) をモックにつないで、画面で見ました (ビルド出力は、本番の環境では画面のファイルを返さないので、発行が要ります)

  | 起こしたこと | 画面に出た文言 |
  |---|---|
  | 一覧の読み出しが失敗 (403) | 「サーバーでエラーが発生しました。(Id: …)」だけ。一覧は 0 件 |
  | 書き込みが 503 | 「Google スプレッドシートへの書き込みの結果を確認できませんでした。…操作し直してください。(Id: …)」 |
  | 書き込みが 403 | 「Google スプレッドシートに書き込む権限がありません。…」+「サーバーでエラーが発生しました。(Id: …)」 |
  | 書き込みが 400 | 「Google スプレッドシートに保存できませんでした。入力した値の形式と、…」+「サーバーでエラーが発生しました。(Id: …)」 |
  | 既にある案件番号での作成 | 「Google スプレッドシートに保存できませんでした。ほかの行とキーが重なっているか、…」+「サーバーでエラーが発生しました。(Id: …)」 |

  どれも、画面に Google の文言・表の名前は出ません。原文 (例外の全文) はサーバーのログに出ます。
  画面の Id で、ログの行を引けます。保存の失敗は「Submit failed. TraceIdentifier=…」、読み出しの失敗は「Request failed. TraceIdentifier=… 例外の型: 例外の文言」の行に、画面の Id と同じ値が出ます。
  読み出しの失敗の行は、このホストが足しているものです (ASP.NET Core が出す例外の全文の行には、ログにスコープを出す設定でないと Id が付きません)。本番の環境で、画面の Id とログの行が合うことを見ました
- 書き込む権限が無いとき (共有が「閲覧者」・保護された範囲の「編集できるユーザー」にサービス アカウントが入っていない) は「Google スプレッドシートに書き込む権限がありません。…」を文言の先頭に付けます
- スプレッドシートへの書き込みはトランザクションに入りません。保存が途中で失敗すると、書き込み済みの行は残ります (画面のエラーの文言に、残った行が出ます)

## メンションの通知を Google Chat に送る (任意)

メニューの「連絡」(スプレッドシートの `Notes` のタブ) の本文 (Extras の RichTextField) で `@` を打って人を選び、保存すると、その人と Chat アプリのダイレクト メッセージに通知が投稿されます。
投稿は「<送った人の表示名> さんが、連絡であなたをメンションしました」と、その連絡の画面へのリンクの 2 行です。

**2026-12-23 時点: モックの Chat API につないだ通しを SeleniumTest (`MentionTest`) で確かめています。実物の Google Chat でも通しました** (利用者 2 人: 画面を操作した担当者自身の Chat のアカウントと、ほかの利用者。画面でメンションして保存 → その人の DM に投稿 → リンクで連絡の画面が開く。結果は `Docs/Details/TestResults.md` の「メンションの通知の通し」と「2 人目の利用者」)。
届け方の仕様は [GoogleChat.md](GoogleChat.md) の「メンションの通知を Google Chat に送る」にあります。

組み込んである所:

| 所 | 内容 |
|---|---|
| `LowCodeApp.Server/Extras/ExtrasApiTable.cs` | Extras の `MentionApi` (4 つ目の引数に、届け方の対応表を渡す) |
| `LowCodeApp.Server/Extras/MentionNotifierTable.cs` | 届け方の対応表。名前 `GoogleChat` → `GoogleChatMentionNotifier` (アプリの中で 1 つを作って使い回す。設定 `GoogleChat` に鍵が無ければ届け方なし) |
| `LowCodeApp.Server/Infrastructure/SystemConfig.cs`・`appsettings.json` | 設定 `GoogleChat` (Chat アプリのサービス アカウントと、リンクに使ってよいオリジン = `GoogleChatSettings`) と `GoogleChatMention` (題のひな型とリンクのひな型 = `GoogleChatMentionNotifierSettings`) |
| `Design/Modules/Member.mod.json` | メンションの候補用のユーザーモジュール (ユーザーの表 `app_users` を見る・書き込めない・項目は Id・表示名・メール・`ChatUser` だけ) |
| `Design/Modules/Note.mod.json` | 連絡: 案件へのリンク・件名・本文 `Body` (RichTextField)・候補の一覧 `MentionCandidates` (レイアウトに置かない ListField。`Member` を表示名の順に読む)・届け方の設定 `MentionNotifiers` (名前 `GoogleChat`・宛先の項目 `ChatUser`) |
| `Design/Modules/UserAdmin.mod.json`・`Data/main.sql` | ユーザーの表の列 `chat_user` と、ユーザーの管理の画面の項目「Chat の利用者 (users/数字)」 |

- 宛先は、その人の Google Chat の利用者のリソース名 (`users/数字`) です。**メールアドレスは使えません** (調べ方は [Admin-GoogleChat.md](Admin-GoogleChat.md) の「利用者の `users/数字` を調べる」)
- 通知メールは設定していません (Google Chat だけに送ります)
- 自分自身をメンションしても、通知は出ません (Extras の動き)。試すには、メンションする人とされる人の 2 人が要ります
- メンションされる人が Chat アプリとの DM を開いていないと送れません。送れなかった通知は、サーバーのログに出るだけです (`Mention notification by 'GoogleChat' to user '<ユーザーの Id>' failed: …`)。保存は成功し、ほかの人への通知も止まりません。「Chat の利用者」が空の人には、何も送りません
- 鍵は `appsettings` に書かず、環境変数 `GoogleChat__ServiceAccountKeyFile` (か `GoogleChat__ServiceAccountEmail` と `GoogleChat__PrivateKey`) で渡します。鍵が無ければ、通知は送りません (連絡の保存は動きます)
- **リンクは https だけです。** `appsettings.json` の既定は `https://localhost:7137` (リンクのひな型 `GoogleChatMention:LinkFormat` と、リンクに使ってよいオリジン `GoogleChat:AllowedLinkOrigins`) なので、リンクから画面を開くには `start-example.ps1 -Https` で起動します。
  既定の `http://localhost:5085` で起動しても投稿はされますが、リンクの先 (7137 番) では何も動いていません

### モックで試す

1. モックを起動し (上の 1)、デザイナの設定・DB・デプロイ (上の 2・4・5) を済ませて、`start-example.ps1 -Mock` で起動する (「メンションの通知 (Google Chat): 送る (モックへ。…)」と出ます)
2. admin でログインし、「ユーザー」で、メンションされる人のユーザーを作る。「Chat の利用者 (users/数字)」に `users/100000000000000000001` を入れます (モックの初期データで、Chat アプリとの DM がある利用者)
3. 「連絡」で新しい連絡を作る。案件を選び、件名を入れ、本文で `@` を打って 2 の人を選び、保存します
4. `http://localhost:5091/mock/messages` を開くと、投稿が見えます (`space` が `spaces/mock-dm-0001`、`text` が題・改行・リンク)

### 実物の Google Chat で試す

2026-12-22 に実物で通したときは、アプリのビルド出力を、一時フォルダの DB と App.zip で `https://localhost:7137` に起動しました (メタ情報はリポジトリのファイルのまま)。
同じ日に、下の手順 (デザイナの設定・メタ情報の更新・デプロイ・`start-example.ps1 -Https`) のとおりにも通しました。

1. [Admin-GoogleChat.md](Admin-GoogleChat.md) の 1〜3 を済ませる (Chat アプリと、サービス アカウントの鍵)。メンションされる人が、Chat アプリとの DM を開いておく。その人の `users/数字` を調べる (`dotnet run --project Source/Example/Tools/ListChatUsers -- <鍵のファイル>`)
2. スプレッドシートに連絡のタブを足し、接続文字列の `Sheets` に `Notes:<連絡のタブの ID>:NoteId` を足す (上の 1)。メタ情報を更新して (上の 3)、デプロイする (上の 5)
3. 環境変数 `GoogleChat__ServiceAccountKeyFile` に、Chat アプリのプロジェクトのサービス アカウントの鍵のパスを入れる
4. `start-example.ps1 -Https` で起動する (「メンションの通知 (Google Chat): 送る (環境変数 GoogleChat__* の設定を使う)」と出ます)
5. admin でログインし、「ユーザー」で、メンションされる人のユーザーを作る (「Chat の利用者」に 1 の `users/数字`)。「連絡」の本文でその人をメンションして保存する
6. その人の Google Chat の、Chat アプリとの DM に投稿が出ること、リンクで連絡の画面が開くことを見る。出ないときは、サーバーのログの `Mention notification` の行を見ます

## テスト

- `Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest`: この Example のサーバーとモックをテストの中で起動して、ブラウザで操作します (Chrome が要ります)。
  `Source` で、テストのプロジェクトをビルドし (`dotnet build Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest -m:1`)、その後に Example のサーバーを差分なしでビルドし直してから
  (`dotnet build Example/LowCodeApp.Server -m:1 --no-incremental`)、`dotnet test Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest --no-build` で流します
  (ビルドし直さないと、クライアントの出力が食い違って、どのテストも「The client (Blazor WebAssembly) did not start …」で失敗します)。
  ログインの DB と App.zip はテストが一時フォルダに作るので、上の 2〜6 の手順は要りません。
  メンションの通知の通し (`MentionTest`): ユーザーの管理の画面でメンションされる人を作り、連絡の本文でメンションして保存して、モックの Chat に投稿が入ること・DM の無い人がいても保存とほかの人への通知が止まらないこと・連絡のタブも Chat の設定も無いアプリでほかの画面が動くこと
- `Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest`: この Example のデザイナを起動して、メタ情報の案内と更新を確かめます (VS の MSBuild でビルドしてから `dotnet test --no-build`)

## テンプレートとの違い

Web アプリとデザイナは、Starter (https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Starter) の Cookie 認証のホストを元にしています。自分のアプリに組み込むときや、ホストを新しい版に合わせるときは、次のファイルを見てください。

| ファイル | 違い |
|---|---|
| `LowCodeApp.Server/Infrastructure/DataService.cs` | `DbAccessor` の `Connectors` に `GoogleSheetsConnector` を渡す (表の定義は、配られたデザインのメタ情報のファイル) |
| `LowCodeApp.Server/Infrastructure/ExceptionHandlerUtils.cs` | 保存と読み出しの失敗の文言 (書き込み済みで残った行・Google が断ったとき・権限が無いとき・行のずれ・結果不明・API の割り当て) と、読み出しの失敗のログ |
| `LowCodeApp.Server/Extras/ExtrasApiTable.cs`・`Extras/MentionNotifierTable.cs`・`Infrastructure/SystemConfig.cs` | メンションの通知を Google Chat に送る結線 (`MentionApi` と届け方の対応表・設定 `GoogleChat`・`GoogleChatMention`) |
| `LowCodeApp.Server/LowCodeApp.Server.csproj` | `.Server`・`.Extras` の参照 (利用者のアプリでは `PackageReference`) |
| `LowCodeApp.Server/appsettings*.json` | データソース (Main = SQLite・GoogleSheets = Connector)・`GoogleChat`・`GoogleChatMention` |
| `LowCodeApp.Designer/App.xaml.cs`・`DbAccessorFactory.cs`・csproj | `GoogleWorkspaceDesignerInitializer` の 3 つの呼び出しと、`.Designer` の参照 |
