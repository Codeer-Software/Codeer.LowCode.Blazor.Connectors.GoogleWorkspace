# Codeer.LowCode.Blazor.Connectors.GoogleWorkspace - Project Guide

## プロジェクト概要

製品名は Elaphos (旧称 Codeer.LowCode.Blazor。文中の CLB はその略)。パッケージ ID・名前空間・リポジトリ名は `Codeer.LowCode.Blazor` のまま。

Elaphos を Google Workspace につなぐコネクター。2 つの機能を持つ (片方だけでも使える)。

- **Google スプレッドシート**: CLB のモジュールをスプレッドシートのタブに結び付ける (本体の `IDataSourceConnector` の実装)
- **Google Chat の通知**: 利用者 1 人の DM か許可したスペースに、定型文とリンクを投稿する部品 (`GoogleChatNotifier`)。
  宛先の利用者の ID (`users/数字`) を一覧にする口 (`GoogleChatMembers`) と道具 (Example の `Tools/ListChatUsers`) もある。
  Extras の RichTextField のメンションの通知を、この部品で DM に出す届け方は、別のパッケージ `.Extras` (`GoogleChatMentionNotifier`)

どちらも Google のサービスアカウントの鍵 (JWT・RS256) でトークンを取り、REST の API を HttpClient で呼ぶ (Google の SDK・認証ライブラリは使わない)。
NuGet パッケージ `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server` / `.Designer` / `.Extras` (MIT) として配布する予定 (未公開)。

- **ターゲット**: .NET 8.0 / C# (Nullable 有効, ImplicitUsings 有効)
- **本体**: NuGet パッケージ `Codeer.LowCode.Blazor` 1.4.1 で参照する (メンションの届け方の口の入った Extras.Server 0.42.0 が 1.4.1 を要る。本体のソースは参照用で、編集しない)。
  コネクターの約束 (条件の形・空の値・日時・並び・書き込み) は、マニュアルの「データソースのコネクターを作る」
  (https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual/blob/main/JP/user_code/data_source_connector.md)。
  読み出し・集計・書き込みの組み立てを変える前に読む。本体のソースが手元にあれば `DataIO/Connectors/` の doc コメントが正本
- **作りの手本**: `Codeer.LowCode.Blazor.Connectors.M365` (同じ構成。`QueryPlanner.cs`・`QueryPlans.cs`・`QueryExecutor.cs` は M365 版の写しを、行を読む所 (`ReadSession`) だけ直したもの。共通化は先送り)
- **現在地と文書の地図**: `Docs/Handover.md` (初めて取り組む人が最初に読む文書。どこに何を書くかの表もここ)。残っていること・決めて見送ったことは `Docs/TODO.md`
- **実物の Google の答え方**: `Docs/VerifiedBehavior.md` (検証用の環境で確かめた結果を章別に。下の設計の前提。Google への要求を足す・変える前に読む。応答の値や文言の細部はここが正)
- **実物の検証環境**: `Docs/TestEnvironment.md` (環境の作り方・接続情報の置き方・実測の順・いまの環境と片付け)。送った要求と応答の細部は `Docs/Details/TestResults.md`
- **作業の記録**: `Docs/Details/WorkLog.md` (いつ・何を確かめ・なぜ直したかの経過。今の状態を知るための文書ではない)
- **調査資料**: `Docs/01-GoogleWorkspace-API.md` (API 調査)・`02-GoogleWorkspace-Design.md` (仕様案)・`03-GoogleWorkspace-Test.md` (実環境の準備と受入試験)。
  外部の調査者の提案で、このリポの決定ではない (食い違うところは「決めてあること」が優先)。資料が触れている `contract/`・`examples/`・`testing/` はこのリポに無い
  - `Docs/04-GoogleWorkspace-ResearchRequest.md`: 追加調査の依頼書 (73 項目。実装で置いた前提を実物で確かめる。文中の REQ-01)。外部の回答を待たずに、自分たち (担当者 + Claude Code) が実物の Google で確かめている。
    公開資料による回答は `Docs/05-GoogleWorkspace-REQ-01.md`、実測で送る要求は検証キット `Docs/GoogleWorkspace-REQ-01.http`。**依頼書とキットは書き換えない** (実物の ID はリポジトリの外に置く)。
    項目ごとの扱い (実測したか・残り・決めたこと・決めていないこと) は `Docs/Details/Req01Status.md` (実測を足したら、そこの行も直す)

## リポジトリ構成

```
Source/
├── Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.slnx
├── Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/   # サーバー側ライブラリ (依存は本体だけ。WPF・ASP.NET に依存しない)
│   ├── GoogleServiceAccount.cs          # サービスアカウントの鍵 (PEM か JSON の鍵) と JWT。GoogleEndpoints (既定の URL と差し替えの検証)
│   ├── GoogleClient.cs                  # 送信 (internal): トークンの取得と持ち回り・やり直し・エラーの分類。Sheets と Chat が共用
│   ├── GoogleWorkspaceException.cs      # 失敗の例外と種類 (GoogleWorkspaceErrorKind)
│   ├── GoogleSheetsConnectionSettings.cs # ConnectionString "Provider=GoogleSheets;..." の読み取りと検証 (GoogleSheetBinding)
│   ├── GoogleSheetsConnection.cs        # 接続 1 つ (スプレッドシート 1 つ): タブの情報・型の推定・行の読み出し・書き込みの要求
│   ├── GoogleSheetsConnector.cs         # IDataSourceConnector の実装 (公開の入口)。書き込みの組み立て
│   ├── GoogleSheetsMetadataFile.cs      # 表の定義のファイル (デザインのプロジェクトのサーバー専用ファイル)
│   ├── GoogleSheetsMetadataChanges.cs   # メタ情報の更新の結果 (前のファイルから型・読み取り専用が変わった列)
│   ├── GoogleSheetsFieldProblem.cs      # 列の定義とモジュールのフィールドの食い違い (デザインチェック用。文言はデザイナが作る)
│   ├── SheetsTableDefinition.cs         # 表と列の定義 (SheetsColumnType・見出しの検査・A1 記法)
│   ├── SheetsValues.cs                  # 値の変換 (セルの JSON ⇔ .NET・シリアル値・比較)
│   ├── QueryPlanner.cs / QueryPlans.cs  # 本体の部品 → 読み出し・集計の計画 (M365 の写し)
│   ├── SheetsFilter.cs                  # 条件の構文木のメモリでの評価 (3 値)
│   ├── QueryExecutor.cs / ReadSession.cs # 計画の実行 (絞り込み・並び・ページ・集計・結合・exists)。ReadSession は 1 つの要求の中でタブを持ち回る
│   └── GoogleChatNotifier.cs + GoogleChatSettings / GoogleChatNotification (宛先・結果・理由コード)   # Chat の通知 (公開)
│       GoogleChatMembers.cs             # Chat アプリの入っている DM・スペースの人のメンバー (users/数字 と表示名) の一覧 (公開。読むだけ)
├── Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer/ # デザイナ用 (WPF)
│   ├── GoogleWorkspaceDesignerInitializer.cs # Initialize(env) / Setup(env) / CreateConnectors(dataSources)。M365 版と同じ形
│   └── SpecDocs/GoogleSheets.md         # AI がスプレッドシートのモジュールを設計するための仕様 (デザイン側のことだけ。Chat は書かない)
├── Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras/  # Extras のメンションの通知を Google Chat に出す届け方 (依存は .Server と Codeer.LowCode.Blazor.Extras.Server 0.42.0)
│   └── GoogleChatMentionNotifier.cs + GoogleChatMentionNotifierSettings  # Extras の IPersonalNotifier の実装 (題とリンクのひな型)
├── Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test/    # NUnit
│   ├── Harness/                         # MockHarness (TestServer のモック + コネクター + ModuleDataIO)・FakeHandler (偽物の HTTP)・TestKeys (実行ごとに作る RSA の鍵)
│   └── Live/                            # 実物の Google を相手にするテスト (環境変数が無ければ Ignore)
├── Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest/ # Example のサーバー + モックをテストの中で起動してブラウザで操作 (.NET 10)
├── Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest/ # Example のデザイナを起動して Friendly で操作 (WPF・.NET 8。モックはテストのプロセスの中に Kestrel で立てる)
├── Example/                             # サンプルアプリ (Web アプリ・デザイナ・デザイン・Tools の UpdateMetadata と ListChatUsers)。Docs/Example.md
└── GoogleWorkspace.Mock/                # トークン・Sheets v4・Chat v1 のモック (ASP.NET Core。パッケージにしない)。Docs/GoogleWorkspaceMock.md
```

## ビルド・テスト

```bash
cd Source
MSBUILDDISABLENODEREUSE=1 dotnet build Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test -m:1
dotnet test Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test --no-build
dotnet build-server shutdown
```

- `.Designer` は WPF なので VS の MSBuild でビルドする
  (`"C:/Program Files/Microsoft Visual Studio/<版>/<エディション>/MSBuild/Current/Bin/MSBuild.exe" <csproj> -restore -m:1 -v:m -p:UseSharedCompilation=false -nodeReuse:false`)
  - リポジトリを置いたフォルダーのパスが長いと、VS の MSBuild のビルドが「パスの一部が見つかりませんでした」(`Microsoft.Managed.Core.targets`) で止まる。
    中間ファイル (`obj/Debug/net8.0-windows/<プロジェクト名>.GeneratedMSBuildEditorConfig.editorconfig`) のパスが、Windows の上限 (260 文字) を超えるため
    (ルートのパスが 73 文字で、Windows の長いパスの設定 `LongPathsEnabled` が 0 の所で、`.Designer` のこのファイルが 263 文字になり、止まった。DesignerTest のものは、さらに 8 文字長い)。dotnet CLI のビルドは通るので、`.Test` と SeleniumTest には影響しない
  - 止まったら、リポジトリを短いパスに置くか、Windows の長いパスの設定 (`LongPathsEnabled`) を有効にする (設定が 1 の PC では、同じ 73 文字のルートで、263 文字・271 文字のままビルドが通り、DesignerTest が流れた)。
    どちらもできないときは、`subst` の仮のドライブをルートにつないで、そのドライブのパスでビルドして流す (作業ツリーの写しをつないだ形で、DesignerTest が通った。終わったら `subst <ドライブ>: /D` で外す)
- dotnet CLI は `MSBUILDDISABLENODEREUSE=1` と `-m:1`。終わったら `dotnet build-server shutdown`
- ソース (`.cs`・`.csproj`・`.md`・`.json`) は CRLF・UTF-8
- `.Test` は 404 件・3 秒ほど (ほかに Live の 6 件は環境変数が無ければ Ignore。`SettingsTest` のシンボリック リンクの 1 件は、リンクを作れない PC = 開発者モードでも管理者でもない Windows では Ignore。`DefinitionTest` の読み取り専用のファイルの 1 件は、Windows 以外では Ignore)
  - `SettingsTest`: 接続文字列の読み取りと誤り・鍵が文言に出ないこと (鍵のファイルの項目に鍵の中身を書いた取り違えで、内側の例外にも入らないこと。名前に `private_key` のある鍵のファイルは読めること)・同じ設定で呼び直しても鍵のファイルを読み直さないこと・鍵のファイルを差し替えると別の接続になること (ファイルがシンボリック リンクのときも。リンクを、日時と大きさの同じ別のファイルへ付け替えたときも)
  - `ConnectionTest`: 偽物の HTTP (`FakeHandler`) で、JWT の形と署名・トークンの持ち回り・401 / 429 (1 分ごとの割り当ての形は、長めの間隔と案内の文言) / 5xx・トークンの口の失敗の文言の言い分け (Google の断り・待てば直る失敗・Google のものでない応答)・書き込みを送り直さないこと・位置で書く要求は 429 で待つだけで同じ要求を送り直さないこと (持っているトークンが切れていたとき・401 のときも、取り直して送ることをしない)・リダイレクト。既定の送信が応答を gzip で求めて展開すること・展開できない gzip の応答を通信の失敗として扱うこと (ループバックのサーバー)。.NET の知らない charset の応答でも、HTTP の状態で分類すること。文字に直せないセル (片割れのサロゲート) のある表は、型の推定は通り、読み出しは行と列を示して断ること
  - `DefinitionTest`: 型の推定・見出しの誤り (見出しのセルがエラーのときは、そのセルを示す。見出しの最後のセルがエラーのときも)・打ったエラーの文字のセル (数式の無いエラーの値。流し込み先と取り違えない)・
    メタ情報のファイル (書き出し・接続の情報を書かないこと・KeepType・読めないファイル・知らない項目・ファイルの読み書きの失敗 (ほかのプログラムが開いている・読み取り専用・書きかけの App.zip) がコネクターの例外になること・更新の結果の、型と読み取り専用が変わった列と、型を決められずに文字にした列)
  - `FieldProblemTest`: 列の定義とフィールドの食い違い (`GoogleSheetsMetadataFile.FindFieldProblems`。手で書いたメタ情報のファイルと、手で作ったモジュール。型の合わない組み合わせの保存が失敗することだけ、モックで)
  - `ReadTest` / `WriteTest`: モック + 本物のコネクター + 本体の `ModuleDataIO` (`MockHarness`)。データはモックの `mock-data.json` (テストごとに作り直す)
  - `MockShapeTest`: モックの応答の形が、実物で見た形 (`Docs/Details/TestResults.md`) と同じこと。コネクターを通さずにモックへ要求を渡して JSON を見る。実測した範囲だけ (エラーとトークンの口は、モックが実物と同じ所だけ。`batchUpdate` が断られたときに戻すもののうち、目印の一覧とタブの名前の 1 件だけは、実測した決まり = 全体が行われない、を当てはめたもの)
  - `GoogleChatNotifierTest`: モックの Chat API と、モックが返さない形 (200 で、JSON でない・名前の無い応答) を返す偽物の HTTP
  - `GoogleChatMembersTest`: 利用者の一覧 (`GoogleChatMembers`)。モックの Chat API と、モックが返さない形 (アプリのメンバー・形の合わない名前・終わらない続き・200 で JSON でない応答) を返す偽物の HTTP
  - `GoogleChatMentionNotifierTest`: メンションの届け方 (`.Extras`)。モックの Chat API と、結果の写し方だけを見る偽物の `IGoogleChatNotifier`
  - `Live/`: 実物の Google (環境変数 `ConnectionStrings__GoogleSheetsLive`、書き込みは `GoogleWorkspaceTest__AllowWrite=1`、Chat は `GoogleWorkspaceTest__ChatKeyFile`・`ChatSpace`・`AllowSend=1`、配列数式の列がある表は `ConnectionStrings__GoogleSheetsLiveArray`)。足す行のキーは `clb-live-` で始め、最後に消す。
    続けて流すときは 1 分ほど空ける (1 回で、読み出しの割り当ての近くまで使う)。テストを足すときは、読み出しの回数を増やしすぎない
- SeleniumTest (20 件・1 分半ほど。Chrome が要る): `MSBUILDDISABLENODEREUSE=1 dotnet build Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest -m:1` → **`dotnet build Example/LowCodeApp.Server -m:1 --no-incremental`** → `dotnet test ... --no-build`。
  **流す前に、いつも Example のサーバーを差分なしでビルドし直す** (テストのプロジェクトのビルドの後に。テストのプロジェクトのビルドが Example を差分ビルドすると、クライアントの出力が食い違って画面が動かない)。
  Example のサーバー (`LowCodeApp.Server` のビルド出力) を別プロセスで起動し、DB と App.zip は一時フォルダに作る。モックは同じテストのプロセスの中 (Kestrel)
  - 「The client (Blazor WebAssembly) did not start within 10 seconds after login.」で全体が失敗したら、上の食い違い (`_framework` のファイルが 404)。`dotnet build Example/LowCodeApp.Server -m:1 --no-incremental` で作り直してから流す (`WebDriverManager.WaitClientStarted`)
  - 見ているもの: 一覧・検索・並び・詳細・追加 / 更新 / 削除・書き込みの失敗の文言 (コネクターが種類を言い換えた失敗 = 行が動いて断られた削除・目印を付けられなかった保存も)・メンションの通知の通し (`MentionTest`)・Example のメタ情報のファイルがモックと合っていること (`ExampleMetadataTest`)
  - 環境変数 `GoogleWorkspaceTest__ExampleDirectory` があれば、SeleniumTest と DesignerTest は、そのフォルダのホスト (Example の写しを NuGet パッケージの参照に替えてビルドしたもの) を起動する。公開の前の確かめ用 (`Docs/TODO.md` の 2)。ふだんは入れない
- DesignerTest (11 件・1 分ほど): VS の MSBuild で `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest` をビルド (Example のデザイナも一緒にビルドされる) → `dotnet test ... --no-build`。デザイナが画面に出る。
  1 回の起動に上限 (120 秒) があり、超えたら起動したプロセスだけを止める
  - 見ているもの: メタ情報が無い・接続文字列の誤りの案内・メニューのメタ情報の更新 (接続文字列の誤ったデータソースがあっても、正しいデータソースは更新すること)・更新の後の知らせの窓 (型と読み取り専用が変わった列・文字にした列)・列の定義とフィールドの食い違いの指摘 (行のダブルクリックでモジュールが開く・抑止の設定で消える)
- モックは TestServer で立てる (ポートを開かない)。`ConnectionTest` の gzip のテストだけは、既定の送信 (SocketsHttpHandler) を確かめるために、ループバック (`127.0.0.1` の空いたポート) にサーバーを立てる。接続が切れたときの例外は `AbortAsHttpRequestExceptionHandler` で実物と同じ `HttpRequestException` にしている
- モックの応答の形は、実測した所は実物に合わせてあり、残りは Google の公開資料の読み (`Docs/GoogleWorkspaceMock.md` の「実物との違い」)。モックで通ることは、実物で確かめたことにはならない
- 製品のアセンブリへの InternalsVisibleTo は出さない (`.Server` の internal を見せるのはテストだけ)

## 設計: Google スプレッドシート

### 設定 (`GoogleSheetsConnectionSettings`)

- `Provider=GoogleSheets;SpreadsheetId=...;Sheets=表名:タブの ID[:キーの列の見出し],...;ServiceAccountKeyFile=...` (または `ServiceAccountEmail` + `PrivateKey`)
  `;AllowWrite=false;HeaderRow=1;MaxRows=5000;TimeoutSeconds=100;ApiUrl=...;TokenUrl=...`
- 知らないキー・値の誤りは例外 (黙って既定値にしない)。`Sheets` の誤りは「何番目か」だけを言う (値を出さない)。表が 1 つも無い `Sheets` (書いていない・`,,`) も例外 (通すと、メタ情報の更新が、前の定義を空の一覧で置き換える。`GoogleSheetsMetadataFile.UpdateAsync` も、表が 0 件の定義は書かない)。鍵の誤りの文言に鍵を出さない (内側の例外も付けない)。公開鍵の PEM は、鍵の誤り (読んだ鍵で署名できることを、検証で確かめる)。
  `ServiceAccountKeyFile` に、パスでなく鍵の中身 (JSON の鍵・PEM) を書いた取り違えは、ファイルを読みに行かずに断る (`GoogleServiceAccount.IsKeyContent`: `{` で始まる・`-----BEGIN` を含む・制御文字がある・1,000 文字を超える。項目の名前 `private_key` では見ない: ファイルの名前に使われる。
  ファイルの API に渡すと、.NET の例外の文言 = 内側の例外に、「パス」として鍵が丸ごと入る)
- URL の差し替えは https だけ (http はループバックだけ)。利用者名・クエリ・フラグメントは不可
- `FromDataSources` は同じ設定 (メール・鍵の SHA-256・URL など) に同じ接続を返す (トークンを持ち回る)。
  ホストはリクエストごとに呼ぶので、前に検証して通ったデータソース (名前と接続文字列が同じで、鍵のファイルの更新日時と大きさも同じ) には、検証も鍵の読み込みもせずに、前の接続を返す (`_seen`。誤った設定は入らない)。
  鍵のファイルを差し替えたら読み直し、鍵が違えば別の接続 (ファイルがシンボリック リンクなら、リンクの先のパスと、その日時と大きさで見る。Kubernetes の Secret のボリュームの置き方)。見分けるためだけに読んだ鍵 (`GoogleServiceAccount` の `RSA`) は破棄する (接続が持つものだけを残す)

### 表と列

- タブは sheetId で選び、読むたびに今のタイトルを引いて A1 記法にする (`'` は重ねて引用符で囲む)
- 列は見出しの行。見出しの検査は `SheetsTableDefinition.GetHeaderProblem`。見出しのセルがエラー (許可の前の `IMPORTRANGE` など) なら、そのセルの列とエラーの文字を示して例外 (型の推定と読み出しの両方。型の推定が見るのは、見出しの列と、そのすぐ右に続くエラーのセル = 見出しの最後の列がエラーになったもの。空のセルを挟んだ右のセルは見ない。読み出しが見るのは、定義の列の範囲だけで、定義より右のセルは、エラーでも表の外)
- 型はメタ情報の更新のときに推定する (`GoogleSheetsConnection.InferColumnsAsync`。グリッド (`ReadGridAsync`) の `effectiveValue`・`numberFormat.type`・`userEnteredValue`)。DATE → Date、DATE_TIME → DateTime、ほかの数値 → Number、真偽 → Bool、混在・空 → String。
  日付の書式でも時刻のある値 (小数のあるシリアル値) は DateTime。Date と DateTime の混ざった列は DateTime (日付の書式の列に画面で日時を打つと、そのセルだけ書式が DATE_TIME になる。実測)。
  数式の列は ReadOnly。配列数式が値を流し込んでいる列 (値があるのに `userEnteredValue` が無いセルのある列) と、見出しのセルが数式の列も ReadOnly (流し込み先には `formulaValue` が無い。書くと配列数式が壊れる)
- `DbColumnDefinition`: `RawDbTypeName` は `sheets_text`・`sheets_number`・`sheets_date`・`sheets_datetime`・`sheets_bool`・`sheets_row`。どの列も IsNullable。`IsUtcInstant` は立てない
- キーの列を書いた表はその列がキー。書いていない表は `__row` (行番号・decimal) をキーにした読み取り専用の表 (`__row` はメタ情報のファイルに書かず、実行時に足す)

### 読み出し

- `spreadsheets.get` (タイトル・行数・固定した行の数) → グリッド (`spreadsheets.get?ranges='タイトル'!見出しの行:行数&fields=sheets(properties(sheetId,title,gridProperties(rowCount,frozenRowCount)),data(startRow,startColumn,rowData(values(effectiveValue))))`)。
  応答の sheetId・startRow (見出しの行 - 1)・startColumn (0) を確かめる (`GridRows`)
- グリッドの応答のタブの行数 (範囲でなく、タブの全体の今の行数。実測) が、求めた範囲の行数より多ければ、その行数で読み直す (`ReadGridAsync`。型の推定も同じ)。
  行数を引いてからグリッドを読むまでの間に行を挿し込まれると、最後の行が範囲の外に出て、応答から欠けるため (実測)。3 回読んでも増え続けていたら `Conflict`。
  行が減っていたときは、Google が範囲をタブの大きさに切り詰めて返す (実測) ので、読み直さない。タイトル・行数・固定した行の数は、グリッドの応答のものを使う
- 定義の列が、見出しの行の A 列から同じ並びで無ければ例外 (メタ情報の更新を案内。定義の範囲の中の列の追加・削除・名前の変更・入れ替え)。
  見出しの上に行 (表題の行・空の行) を挿し込まれただけのときも、同じ例外になるので、文言は、上の行を消すか `HeaderRow` を直すことも案内する
  (そのままメタ情報を更新すると、挿し込まれた行を見出しにした定義ができる。見出しの行が空のときの文言 `HeaderMissing` と、キーの列が見出しの行に無いときの文言 = 題の行を見出しとして読んだとき、も同じ)。
  定義より右に足された列は通す (読まない・書かない。メタ情報を更新するまで、アプリからは見えない。列は位置で読み、追加と更新は定義の列の数だけを A 列から書くので、どの処理にも影響しない)。
  メタ情報のファイルを使わない構成 (`GoogleSheetsConnector` の `metadataFile` が null) では、スプレッドシートから作った定義 (`GoogleSheetsConnection._definitions`) を捨てて、次の読み出しで作り直す
  (その読み出しは例外で終える: 同じ要求の中で、読んだ後に定義を替えない。文言は、読み直しの案内。右に列を足されただけのときは、定義と違うことにならないので、作り直さない。
  足された列は、アプリを起動し直すか、定義を作り直す (見出しの変更。更新の前の確かめで、書ける列の見出しか、書くセルが数式だと分かったときも、定義を捨てる) まで、表の定義に出ない。
  スプレッドシートから作った定義かは、接続が覚えている (`_inferred`)。同じ定義を持って同時に走った別の要求が先に捨てた後でも、読み直しの案内になる)
- 末尾の省略された空のセルは補う。全部空の行は飛ばす (打ち切らない)。空と `""` は null
- キーのある表では、まだ使っていない行 (`IsUnusedRow`: キーが空で、ほかの列の値が、無い・`FALSE`・`IsReadOnly` の列の数式の結果か配列数式の流し込み (エラーも) だけ) も飛ばす (下の方まで先にチェックボックスや数式を入れてある台帳を読むため)。
  `IsReadOnly` の列でも、手で入れた値 (数式の混ざる列に、数式の代わりに打った値) は、書ける列の値と同じに見る (`IsEntered`)。見分けるために、キーのある表に `IsReadOnly` の列があれば、
  グリッドのセルの項目に `userEnteredValue/formulaValue` を足す (`TableCellFields`。手で入れたセルは `userEnteredValue: {}`・数式は `formulaValue`・流し込み先は `userEnteredValue` が無い。実測。応答は 3 割ほど大きくなる)。
  手で入れた値があってキーが空の行は例外 (キーの付け忘れ)。キーの無い表は飛ばさない (数式の結果だけのタブもある)。
  型の推定も同じ見分け方で、そういう行は MaxRows に数えず、型は、データの行に値の無い列にだけ使う
- MaxRows を超えたら例外 (切り捨てない)。キーの空・重なりは例外
- 数値は JSON の数値を、有効桁 15 桁に丸めた decimal に読む (`SheetsValues.TryGetNumber`。指数表記も読める。実物は計算の結果を 17 桁まで返すので、丸めないと `=0.1+0.2` が `0.30000000000000004` になり、画面の `0.3` と合わない。書き込みが 15 桁を超える数を断るのと同じ丸め。decimal に入らない大きさの値は、「大きすぎて読めない」という文言の例外 (`InvalidRequest`)。ごく小さい値 (`1e-30`) は 0 になる。日付・日時のシリアル値は丸めない)
- セルのエラー (`effectiveValue.errorValue`。`SheetsValues.FromCell`) と型に合わない値は、行と列を示して例外。文字として入っているエラーの文字 (`RAW` で書いた・アポストロフィつき・値として貼り付けた `#N/A`) は `stringValue` なので文字のまま
  (`USER_ENTERED` で書式なしのセルに入れたエラーの文字と、書式が自動のセルに画面で打ったエラーの文字は、エラーの値になる)。非表示・フィルターで隠れた行も読む
- 応答の文字が、.NET で文字に直せない値 (片割れのサロゲートのエスケープ `"\ud83d"`。`JsonElement.GetString` が `InvalidOperationException` を投げる) のセルも、行と列を示して例外 (`SheetsValues.TryGetText`)。
  値があるかの見分け (まだ使っていない行・型の推定) は、文字に直さずに見る (`IsNotEmptyText`)。実物の API が、絵文字を途中で切る数式の結果をどう返すかは、見ていない (`Docs/TODO.md` の 1)。セルの値のほか (タブの名前・見出し・エラーの文言) は、そのまま
- 条件・並び・ページ・件数・結合・exists・集計は全部メモリ (`QueryExecutor`)。文字の列の合計・平均は、数の形の文字 (条件の値の変換と同じ形) だけを数として読み、ほかは例外 (桁区切りつきの `1,5` を 15 と読まない)。読んだ行にいつも条件の全体を当てる。並びの最後にキーを足す。
  集計の軸の値の組は、長さを前に付けた文字で突き合わせる (`TupleKey`。値の中に区切りの文字があっても、別の組と 1 つにしない)。期間の丸めで、始まりが日付の範囲を出るとき (0001 年の日付を年度で丸める) は例外 (`InvalidRequest`)
- 同じ要求の中では同じタブを 1 回だけ読む (`ReadSession`)。要求をまたいでは持たない

### 書き込み (`GoogleSheetsConnector`)

- `AllowWrite=true` で、キーのある表だけ。ほかは例外
- 追加: タブを読んでキーの重なりを確かめ (`Conflict`)、行が MaxRows ちょうどなら断り (`InvalidRequest`。足すと、その後は読み出しが上限の例外になり、読んでから書く更新・削除もできなくなる)、`values:append` (`RAW`・`INSERT_ROWS`・見出しの全部の列。読み取り専用の列と値の無い列は `null` = 書かない。`""` を送ると、見えない空の文字が入り、配列数式の流し込み先では配列数式が `#REF!` になる)。キーが空 (値なし・空の文字) なら文字の列だけ GUID を採番。応答の `updatedRows` が 1 でなければ結果不明。応答に `tableRange` が無いときも結果不明 (`WriteResultUnknown`。足した行が、表の下でなく、見出しの行の位置に入った。下)。
  行が入る位置は Google が決める: 見出しから続く行のかたまりのすぐ下に挿し込まれ、途中に全部が空の行があるタブでは、その空の行の上に入って下の行がずれる (実測。上書きはしない。読み出しは空の行を飛ばすので、足した行は読める)。
  `FALSE` や数式の結果だけの行もかたまりに入り、新しい行はその下に入る (実測)。
  要求の範囲 (見出しの行の A 列から定義の最後の列まで) のセルに値が 1 つも無いと、Google は表を探さずに、その行に行を挿し込む (実測。応答に `tableRange` が無い。表が見つかれば、いつも入る)。
  タブを読んだときは見出しがあったので、応答に `tableRange` が無ければ、読んだ後に、見出しの上へ空の行を挿し込まれたか、見出しの行を空にされた。足した行は、見出しの行の位置にある (`GoogleSheetsConnection.AppendAsync`。下の「制限」)
- 更新 (`WriteLock` の中): タブを読んでキーで行を探す (無ければ IsUpdated=false)。ExpectedVersion と Where をメモリで確かめる。値を変換する (目印を付ける前に断る。キーを空・空の文字にする更新も断る)。
  1. 目印を付ける: `createDeveloperMetadata` (key `codeer.lowcode.row`・value は GUID・`PROJECT`・位置は行の `dimensionRange`)。結果不明は「何も書いていない」`ServiceUnavailable` に変える
  2. 目印の行と見出しの行を、1 つの `values:batchGetByDataFilter` (`FORMULA`。目印のフィルターと、見出しの行の `gridRange` のフィルター) で読み、
     見出しが定義の列の並びのままであること (違えば `Conflict`「columns … were changed」。書く要求は A 列からの位置で書くので、タブを読んだ後に列が挿し込まれると、値が別の列に入る)・
     キーが同じこと (違えば `Conflict`「moved」)・書くセルが数式でないことを確かめる
     (数式なら `InvalidRequest` で書かない。`GoogleSheetsConnection.FormulaInWritableCell`: スプレッドシートから作った定義は、そこで捨てて、次の読み出しで作り直す = その列は、列ごと読み取り専用になる (ほかの行の、その列の更新は断られ、追加は、その列を書かない。アプリを起動し直したときと同じ)。メタ情報のファイルの定義なら、文言でメタ情報の更新を案内する)。
     応答の要素の順は決まっていない (実測) ので、応答に写るフィルター (`dataFilters`) で見分ける。見出しのセルが数式の列は、数式の文字が返るので見比べない。
     見比べないのは、定義で読み取り専用の列だけ (`FindChangedHeader`。見出しのセルが数式の列は、定義を作るときに、いつも読み取り専用になる)。定義では書ける列の位置に数式の見出しがあれば、`Conflict`「is a formula」で書かない
     (その列の見出しを数式に変えたのか、見出しが数式の列が挿し込まれて列がずれたのかを、数式の文字からは見分けられない。どの列でも通すと、定義の最後の列の前に、見出しが数式の列が入ったときに、最後の列の値をその列に書く)。
     スプレッドシートから作った定義は、そこで捨てて、次の読み出しで作り直す (見出しを数式に変えた列は、読み取り専用になる)。メタ情報のファイルの定義なら、文言でメタ情報の更新を案内する
     `FORMULA` の読み方では、文字として入っている `=` で始まる値 (`RAW` で書いた `=1+1`・`=====`) も数式と同じ文字で返る (実測) ので、タブを読んだときの値 (`effectiveValue`) と同じ文字なら、文字として通す
     (数式の結果が、その数式と同じ文字になるセルは、文字と見分けられない)
  3. `values:batchUpdateByDataFilter` (`RAW`・A 列からの 1 行・書かない列は null) で目印の行に書く。応答が `spreadsheetId` だけ (目印の行が消された。実測) か、書いたセルが 0 なら IsUpdated=false。応答から分からなければ `WriteResultUnknown`。
     要求に `includeValuesInResponse` (`responseValueRenderOption` は、確かめと同じ `FORMULA`) を付けて、応答の `updatedData` (目印の行の全体の、書いた後の値。`null` を送って書かなかったセルも入る。実測) の、行のキーを見比べる
     (キーを変える更新なら、新しいキー)。違えば、目印の行に来ていた別のレコードに書いたので `WriteResultUnknown` (版の履歴から戻すよう伝える。下の「制限」)。応答に `updatedData` が無いときも `WriteResultUnknown`
  4. `deleteDeveloperMetadata` で目印を外す (失敗しても、書き込みの結果は変えない)。書く要求・消す要求が 429 で断られ続けて終わるときは、外す要求を 1 回だけ送る
     (429 でも待たない。同じ割り当てに掛かって待つと、エラーを返すまでの時間と、錠を持つ時間が倍になる。`GoogleClient.SendWriteOnceAsync`)。
     外しそこねた目印は、接続が ID を覚えておき (`RememberLeftAnchor`)、次に目印を付ける要求 (`CreateRowAnchorAsync`) の `batchUpdate` の先頭に、ID で外す要求を入れて外す (1 回に 50 個まで。要求は増えない)。
     その要求が失敗したら覚え直すが、400 で断られたときだけは捨てる (外す要求のせいなら、この後の更新と削除が全部止まる)。プロセスを止めると忘れる。
     この形は、モックだけで確かめた (もう無い目印を ID だけで指して外す要求が通ることは、単独では実測。目印を付ける要求と並べた形は、見ていない。`Docs/TODO.md` の 1)
- 削除: 目印を付ける → 確かめる (目印の今の行番号を読む) → 1 つの `batchUpdate` に 3 つの要求を入れて消す (`GoogleSheetsConnection.DeleteAnchoredRowAsync`):
  1. その行にある目印を外す (`deleteDeveloperMetadata`。ID と位置 (`metadataLocation` + `EXACT_LOCATION`) の両方で指す。その行に無ければ何もしない)
  2. 同じ `metadataId` の目印を、その行に付け直す (目印が別の行に残っていれば、ID の重なりで 400 = 行が動いていたら、要求の全体が行われない)
  3. その行を消す (`deleteDimension`。付け直した目印は行と一緒に消える)
  - 消す行のほかに、固定していない行が無いとき (見出しを固定して余りの行を消してあるタブの、最後の 1 件) だけ、3 の前に `appendDimension` で空の行を 1 つ足す (固定していない行が残らない削除は 400。実測)。
    見分けるのは、タブを読んだときの `rowCount` と `frozenRowCount` (要求は増えない)
  - 確かめで目印の行が無ければ、タブを読み直す。キーの行も無ければ、消すものは無い (成功)。キーの行が残っていれば、目印だけが外された (ほかの人の、同じときの目印の掃除) ので、`Conflict` (何も消していない)
  - 400 で断られたら、目印の今の位置を読み直し、読んだ位置と違えば `Conflict` (「moved while deleting」。何も消えていない)。同じなら、Google の理由のまま (保護の `Forbidden` など)
  - 200 で、1 の応答に外した目印が無ければ、目印の行はほかの人に消されていて、詰まって同じ番号に来た行を消したので `WriteResultUnknown` (版の履歴から戻すよう伝える)
- 同じプロセスの、同じスプレッドシートへの書き込みは `WriteLock` で 1 つずつ (錠は API の URL とスプレッドシートの ID ごと。接続が別でも同じ錠)
- 書く先が、先に読んだ位置で決まる 3 つの要求 (追加の `values:append` = タブの名前と列の位置・更新の `values:batchUpdateByDataFilter` = A 列からの位置・削除の `batchUpdate` = 行番号) は、
  429 で断られて待った後に、同じ要求を送り直さない (`GoogleClient.SendPositionalWriteAsync`。待つだけで戻る)。待っている間 (4・8・16 秒) にほかの人がタブを編集すると、同じ要求は、別のタブ・列・行に書くため。
  コネクターが、タブの読み直しからやり直す (追加はキーの重なりと行数、更新は版・条件・見出し・キー・数式、削除は目印の今の位置を確かめ直す。目印は付けたまま使い回す)。
  回数と待つ時間は、ふつうの書き込みと同じ (4 回まで)。確かめ直しの分、読み出しの割り当てを余分に使う (更新・削除のやり直し 1 回で、読み出し 3 つ)。
  トークンも、同じ: この 3 つの要求は、トークンの口へ取りに行かない (`GoogleClient.GetHeldToken`)。持っているトークンで送り、使えなくなっていたら (期限が切れた・ほかの要求が 401 で捨てた)、送らずに戻る。
  401 で断られたら、トークンを捨てて戻る (取り直して同じ要求を送り直すことは、しない)。どちらも、コネクターが、タブの読み直しからやり直す (取り直すのは、その読み出し。回数は、429 と合わせて 4 回まで。
  4 回目は、401 ならそのエラー、トークンが使えないなら「何も書いていない」`ServiceUnavailable`)。トークンの口が失敗すると、取り直しで数秒〜数分待つので、待った後にそのまま送ると、429 の後に同じ要求を送り直すのと同じ形になる。
  この 3 つの要求は、持ち回りの期限 (本当の期限の 5 分前) を過ぎていても、本当の期限までは、持っているトークンを使う (直前の確かめは、そのトークンで通っている。
  5 分前で見ると、寿命が 5 分以下のトークンでは、取ったばかりのものも使えず、書き込みがいつも通らない)。まだ一度もトークンを取っていない接続では、ふつうに取って送る (先に読んだ位置が無い。コネクターは、いつも読んでから書く)
  目印を付ける要求 (`createDeveloperMetadata`) も行番号で指すが、この 3 つに入れていない (ふつうの書き込みとして、429・401 の後に同じ要求を送り直す)。
  待っている間に行が動く・消されると、目印が別の行に付くが、次の確かめ (目印の行のキーの見比べ) が `Conflict`「moved」で止めるので、何も書かない・消さない (やり直しにはならない。`WriteTest` の「…目印を付ける要求が429で待っている間に…」の 2 件と、「…目印を付ける要求が401で断られて…」)
- キーの重なりは、セルに書いて読み直したときの値 (`SheetsValues.ToStored`。日付の列は時刻を落とす・日時の列はミリ秒まで) で確かめる
- 値の変換 (`SheetsValues.TryConvert`): 日時の列に文字を渡されたら、`Z`・時差が付いていても、書かれた時刻のまま読む (サーバーの時刻帯に換算しない。日時は壁時計の時刻)
- **制限**: メタ情報を更新した後で配列数式を足した列は、更新するまで読み取り専用にならない (書くと配列数式が壊れる。更新の前の確かめは、流し込み先を数式と見分けられない)。
  見出しのセルに配列数式を書いた列なら、更新は、見出しの確かめで止まる (`FindChangedHeader`)。追加は、見出しを計算した後の値で見比べるので、止まらない
  更新で値を消すと `""` を送るので、何も無いセルでなく空の文字のセルになる (読み出しは空。`ISBLANK` は FALSE。四則演算は 0 として計算され、比べる数式は文字として扱う: `=B4>0` が TRUE。実測)
- **制限** (表の使われ方。実測は、同じ要求を API へ直に送ったもの。点検の結果は `Docs/Reviews/GoogleWorkspace-Usage-Inspection-Result.md`、利用者への案内は `Docs/Admin-GoogleSheets.md` の「つなぐ前に、タブを直しておく」と「使い始めた後に守ること」):
  型の混ざった列・値の無い列は、エラーにならずに String になる (その列の Date・Number・Bool のフィールドは、正しく動かない。本体に、食い違いの検査は無い。
  読み書きでは止めずに、メタ情報の更新の知らせ (文字にした列と、型・読み取り専用が変わった列) と、デザインチェックで伝える。下の「メタ情報のファイル」と「Designer」)。
  日付・日時は書式を付けずに数で書くので、書式の無いセルに書いた日付は、次の型の推定で、列を String に落とす (実測: `RAW` の数は書式を変えない。足した行は、すぐ上の行 = 1 件目は見出しの行の書式を引き継ぐ)。
  読み取り専用は、列の中の 1 つの数式 (キーが空の合計行の `SUM` も) で決まり、追加は、その列の値を書かずに成功にする。キーの列に文字のある行 (合計・区切り・注記) は、レコードになる。
  行の削除・追加は、タブの行を丸ごと消す・挿し込む (表の右のものも消える・ずれる。消した行を指す数式は `#REF!` になり、使っている行のエラーとして、表の全体が読めなくなる。実測)。
  結合の隠れた側のセルへの `RAW` の書き込みは、`totalUpdatedCells: 1` で、値はどこにも入らない (実測。更新は成功になる)
- **制限**: 追加は、タブを読んでから `values:append` を送るまでの間に、ほかの人が列を挿し込む・消すと、値が 1 列ずれて入る (防げない。追加は、読んだときの見出しの順で 1 行を書く)。
  同じ間に、ほかの人が見出しの上に空の行を挿し込む・見出しの行を空にすると、足した行が、表の下でなく、見出しの行の位置 (`HeaderRow` の行) に入る (防げない。既にある行は、上書きされずに下へずれる。
  応答に `tableRange` が無いことで気づいて、`WriteResultUnknown` で伝える: 見出しを直して、足した行を表の下へ移すよう案内する。その後の読み書きは、見出しのエラーで止まる。
  題のある行と空の行を挿し込まれて、題のすぐ下に入った形は、`tableRange` があるので、気づけずに成功になる。見出しの上に空の行があるタブへの追加の形は実測。その間に入ったときの結果は、モックだけ)
  更新は、書く直前に見出しを読み直すので、その後から書く要求までの間 (続けて送る 2 つの要求の間) だけが残る
- **制限** (実測): 保護の「編集できるユーザー」にサービスアカウントが入っていないセルへの書き込みは、Google が 403 でなく 400 `INVALID_ARGUMENT` で断る。コネクターは、文言 (`You are trying to edit a protected cell or object`) で見分けて `Forbidden` にする (文言が変わると `InvalidRequest` に戻る)。
  列を保護しているタブでは、その列に値を書かなくても、行の追加 (`INSERT_ROWS`) と削除 (`deleteDimension`) が同じ 400 になる (保護していない列の更新は通る。見出しの行だけの保護なら全部通る)
- **制限** (実測): 目印は、1 つのタブに 600 個まで (キー 18 文字 + 値 32 文字 = 50 文字 × 600 = 30,000 文字。行ごとの小さい上限は無く、スプレッドシートごとの上限は 66,755 個まで付けても当たらなかった)。外しそこねた目印がそこまで溜まると、更新と削除が 400 (`InvalidRequest`) になる。そのときの例外の文言で、掃除 (キーで指す `deleteDeveloperMetadata`。全部消える) を案内する (`CreateRowAnchorAsync`。キーで指す掃除は、自動ではしない: ほかのプロセスの書き込みの途中の目印も消えるため)
- **制限** (実測): 削除は行番号でしか指せないので、目印の位置を読んでから消す要求までの間 (続けて送る 2 つの要求の間。0.3 秒ほど) に、ほかの人が同じ行を消すと、詰まって同じ番号に来たすぐ下の行を消す
  (防げない。応答で気づいて `WriteResultUnknown` で伝える。その間に行が動いただけなら、何も消さずに `Conflict`)。楽観ロックに使える版は無い。
  429 で待っている間・トークンの取り直しで待っている間は、この間に入らない (待った後に、タブの読み直しからやり直す)
- **制限**: 更新・削除の確かめと、書く要求の間 (同じく 0.3 秒ほど) に、行の番号を変えない編集 (目印の行への上書きの貼り付け・セルを消して上に詰める) が入ると、目印の行に来た別のレコードに書く・それを消す
  (防げない。確かめの前なら、キーの見比べで `Conflict`)。更新は、書く要求の応答の行のキーで気づいて、`WriteResultUnknown` で伝える (書いた後。キーだけを書き換えられたときも、同じエラーになる)。
  削除は、目印が行に付いたままなので、応答からも気づけず、成功になる。上書きの貼り付けと、セルを詰める編集 (`deleteRange`・`insertRange`。画面でなく API の要求で) で目印が動かないことは実測。その間に入ったときの結果は、モックだけ
- **制限** (実測): API の割り当ては、サービス アカウント 1 つにつき、読み出しが 1 分に 60 回・書き込みが 1 分に 60 回 (プロジェクトの既定)。読み出し 1 回はタブ 1 つにつき要求 2 つ、更新 1 回は読み出し 3 つと書き込み 3 つ、削除 1 回は読み出し 3 つと書き込み 2 つ。
  超えると 429。1 分ごとの割り当ての 429 は、間を 4・8・16 秒に延ばしてやり直す (合わせて 30 秒ほど)。
  それでも断られたら、案内つきの `ServiceUnavailable` (書き込みは何も書かれない)。断られ始めてから通るまでは、実測で 15〜30 秒ほどなので、待ち切れないこともある

### 接続 (`GoogleClient`)

- トークン: JWT (iss・scope・aud = トークンの URL・iat・exp = 1 時間) を jwt-bearer で送る。期限の 5 分前まで持ち回る。トークンの口の 429・5xx・通信の失敗は 4 回までやり直す (`Retry-After` が 60 秒を超えたら待たない)。それでも 429・5xx なら `ServiceUnavailable` (文言は、後でやり直す案内)。
  ほかの失敗は `Authentication`。鍵を確かめる案内は、Google が断ったとき (応答に `error` がある) だけで、`error` も `access_token` も無い応答 (`TokenUrl` の誤りの 404・途中のプロキシのページ) には、`TokenUrl` と途中のプロキシを確かめる案内を付ける
  (Google が、`error` なしで `access_token` を返さないのは、スコープの綴りを誤った JWT への、200 で `id_token` だけの応答。実測。スコープはコードの定数なので、設定からは起きない)。スコープは Sheets が `spreadsheets.readonly` (AllowWrite=false) / `spreadsheets`、Chat が `chat.bot`
- やり直しを待つ間も、呼ぶ側の取り消し (`CancellationToken`) が効く (受け取るのは Chat の口だけ。本体の `IDataSourceConnector` には取り消しの口が無い)
- 401 は 1 回だけトークンを取り直して、同じ要求を送り直す (位置で書く要求は、送り直さない。上の「書き込み」)。読み出しは 429・500 / 502 / 503 / 504・通信の失敗をやり直す (4 回まで。`Retry-After` が 60 秒を超えたら待たない)。書き込みは 429 だけ (位置で書く要求は、待つだけで、同じ要求を送り直さない。上の「書き込み」)
  実物の Sheets の 429 には `Retry-After` が無い。待つ時間は、自前の間隔になる: ふつうは 1・2・4 秒 + ゆらぎ (`GetBackoff`)。
  1 分ごとの割り当ての 429 (`error.details` に、`reason` が `RATE_LIMIT_EXCEEDED` で `metadata.quota_unit` が `1/min` で始まる `ErrorInfo`。`IsPerMinuteQuota`) は 4・8・16 秒 + ゆらぎ (`GetQuotaBackoff`。1 分を待ち切る長さにはしない: 画面の要求が手前のプロキシの時間切れに掛かる)。
  4 回とも断られたら、Google の文言の後に、1 分ほど待ってやり直す案内を付ける (書き込みには「処理されていない」も)。`GoogleClient` は Chat と共用なので、Chat の 429 が同じ形なら、Chat も同じ間隔になる (Chat の 429 は見ていない)
- 書き込みの 5xx・3xx と、つながった後の通信の失敗は `WriteResultUnknown` (送り直さない)。つながる前の失敗 (名前解決・接続・TLS) は `ServiceUnavailable`
- 応答は gzip で受け取る (既定の送信 `GoogleClient.CreateDefaultHandler` の `AutomaticDecompression`。タブを丸ごと読むグリッドの応答が大きいため)。
  展開できない応答 (`InvalidDataException`) は、通信の失敗と同じに扱う (読み出しはやり直し、書き込みは `WriteResultUnknown`)
- 応答の `Content-Type` の charset を .NET が知らないとき (手前のプロキシのエラーのページの `Shift_JIS` など) は、本文を UTF-8 として読む (`GoogleClient.ReadTextAsync`。`ReadAsStringAsync` の `InvalidOperationException` を外へ出さない。文字が化けても、HTTP の状態で分類できる)
- リダイレクトに従わない。Cookie を使わない。本文の無い POST を作らない (`{}` を付ける)
- エラーの文言は Google の `error.message` (500 字まで)・HTTP の状態・`error.status`。秘密・ホスト名を入れない (Google の文言は削らないので、Sheets API が無効のときは、Google の案内の URL とプロジェクトの番号がそのまま出る)

### メタ情報のファイル (`GoogleSheetsMetadataFile`)

- `ServerFiles/googlesheets.<データソース名>.metadata.json` (データソース名の、文字・数字・`_`・`-`・`.` のほかの文字は、`_` に替える。`GetFileName`。替えた文字だけが違う 2 つのデータソース名は、同じファイルになる。見分けていない: 後から更新した方の定義だけが残り、前の方は、表が無いエラーになるか、表の名前と見出しの並びが同じなら、エラーにならずに、相手の列の型と読み取り専用で動く。
  読んだ定義の置き場と、更新の錠は、大文字小文字を区別しないので、大文字小文字だけが違う名前も同じ。断るかは `Docs/TODO.md` の 1)。`{Tables: [{Name, SheetId, Title, Key, Columns: [{Name, Type, ReadOnly, KeepType}]}]}`。Type は文字 (整数は不可)
- `FromProject` (デザイナ)・`FromDeployedDesign` (Web アプリ。App.zip の日時と大きさで差し替えを知る)・`UpdateAsync` (前のファイルの KeepType を残し、書く内容を読み直して確かめてから書く。同じファイルの更新は直列)
- `UpdateAsync` は、結果 (`GoogleSheetsMetadataUpdateResult`) を返す。呼ぶ側 (デザイナ・`Tools/UpdateMetadata`) が、利用者に見せる (ファイルは、新しい定義で書いてある)。どちらも、表の名前の順・列は見出しの順
  - `ChangedColumns`: 前のファイルにも新しい定義にもある列のうち、型か読み取り専用が変わったもの (`GoogleSheetsColumnChange`)。
    前のファイルが無い (初めての更新)・前のファイルに無い表・足された列・無くなった列は入らない。KeepType の列は型が変わらないので、読み取り専用が変わったときだけ入る
  - `TypeNotes`: 型を決められずに String にした列 (`GoogleSheetsTypeNote`)。型の混ざった列 (`MixedTypes`。いちばん多い型と、それと違う型の最初のセルの型と行番号。セルの値は持たない。
    日付と日時は 1 つの型として数える) と、値の無い列 (`NoValues`)。初めての更新でも、変わっていなくても、更新のたびに入る。KeepType の列は入らない (文字の列として使うと決めた列は、KeepType で出なくなる)。
    型の推定 (`InferColumnsAsync`) が、型を決めるのとは別に、列ごとの型の数と最初の行を数えて作る (型の決め方は変えない)
- `FindFieldProblems(データソース名, モジュール)` は、ファイルの列の定義と、モジュールのフィールド (`DbValueFieldDesignBase`) の食い違いを返す (`GoogleSheetsFieldProblem`。スプレッドシートには取りに行かない。文言は、出す側が作る)。見るのは 2 つ:
  - `TypeMismatch`: DateField・DateTimeField が Date・DateTime でない列、NumberField が Number でない列、BooleanField が Bool でない列に結んである。ほかの種類のフィールド (TextField・IdField・LinkField・SelectField など) は、どの型の列でも見ない。
    文字の列では、エラーにならずに違う値が読み書きされる。文字でない列では、保存が失敗する (本体が、列の型の値に変換する所で断る)
  - `ReadOnlyColumn`: 読み取り専用の列に結んだフィールドが、詳細のレイアウトに、表示だけ (`IsViewOnly`) でなく置いてある (置いた所の設定が無ければ、外側のレイアウトのものを引き継ぐ。グリッド・タブ・キャンバスの中をたどる)。
    一覧のレイアウト・スクリプトでの切り替え・権限は見ない。追加も更新もしないモジュール (`CanCreate`・`CanUpdate` が両方 false) と、どの詳細のレイアウトにも置いていないフィールドは見ない
  - 見ないもの: ほかのデータソースのモジュール・ファイルに無い表と列 (無いことは、本体のデザインチェックが知らせる)・リンク越しのフィールド (名前に `.` がある。列は、相手のモジュールの表のもの)。ファイルが無ければ空。ファイルが読めなければ例外
- 型・名前・重なり (列の名前・表の名前) の誤りは飛ばさずに例外 (`Name` の無い表も)。知らない項目 (名前の打ち間違い・大文字小文字の違い。`"keepType"` など) も例外 (黙って無視すると、直した型が次の更新で推定に戻る)。前のファイルが読めないときは、更新も同じ例外で止まる (直した型を黙って捨てない。文言は、ファイルを直すか、消して更新し直すよう案内する)。SheetId・Title・Key は手がかりで、実行には接続文字列の `Sheets` を使う
- ファイル (Web アプリでは App.zip) の読み書きの失敗 (ほかのプログラムが開いている・権限が無い・読み取り専用・コピーの途中の zip。`IOException`・`UnauthorizedAccessException`・`InvalidDataException` など) は、
  `GoogleWorkspaceException` (`NotSupported`) にする (`GoogleSheetsMetadataFile.Access`。呼ぶ側 = デザイナのデザインチェックと `Tools/UpdateMetadata` は、この型だけを受ける)。文言はファイルの名前までで、パスは内側の例外に残る。
  App.zip から読めなかったときの文言は、やり直しと、続くならデプロイのし直しを案内する (差し替えている途中の要求でも、ここに来る)

## 設計: Google Chat の通知 (`GoogleChatNotifier`)

- 宛先は `ChatDirect` (`users/数字` だけ → `GET v1/spaces:findDirectMessage?name=users/...` で DM を引く。無ければ `Failed`・`DirectMessageNotFound`。共有スペースへ回さない) と `ChatSpace` (`AllowedSpaces` にあるものだけ。メンションは `<users/...>`)
- 投稿は `POST v1/{space}/messages?requestId=<UUID>&messageId=client-...` に `{text, markupSyntax: MARKUP_SYNTAX_CHAT}`。2 つの ID は、呼ぶ側が通知ごとに作る (同じ ID の 2 通目は、送り直しとして扱われ、投稿されない。文書の見本は、通知ごとに Guid を作る形)。本文は Topic + 改行 + リンク (`AllowedLinkOrigins` の https だけ)。Topic に制御文字 (改行以外) と `< >` は不可。32,000 バイトを超えたら送らない
- `SendAsync` は例外を投げず `Sent` / `Failed` / `Unknown` で返す (作るときの設定の誤りだけ例外)。投稿をやり直すのは 429 だけ (DM を引く要求と、確かめの GET は読み出しなので、5xx・通信の失敗もやり直す)。応答なし・5xx・409 は `GET v1/{space}/messages/client-...` で確かめ、あれば `Sent`、無い / 確かめられなければ `Unknown` (`NotConfirmed`)
  - 2xx でも、応答に `name` が無ければ (JSON でない応答も。手前のプロキシが 200 で返す遮断のページなど)、送れたことにしない: 投稿は、同じ GET で確かめる (確かめの応答にも `name` が無ければ `Unknown`)。
    DM を引く要求は、`Failed` (`ServiceUnavailable`。「DM が無い」にしない)
  - 400 で断られたときも投稿を読む (実物は、別の `requestId` で同じ `messageId` を送ると 409 でなく 400 を返す)。あれば `Sent`、無ければ `Failed` (`Rejected`)、確かめられなければ `Unknown`。無い投稿の GET は、実物では 404 でなく 403
  - 読む要求も 400 で断られたら (スペースの ID の形が合わない)、投稿は無いので `Failed` (`Rejected`)。無いスペースは、実物では 404 でなく 403 なので `Failed` (`Forbidden`。`SpaceNotFound` は 404 のときだけで、実物では見ていない)
- 書式は投稿ごとに Chat 構文を指定する (Chat アプリの構成の「マークアップ構文」の既定は、新しいアプリでは Markdown。指定しないと、改行 1 つが空白になり、題の `[文字](URL)` が宛先の見えないリンクになる)。
  Chat 構文でも、題の `*` `_` は書式になり、URL らしい文字はリンクになる (実物の画面で見た。`~` と `` ` `` も書式になる、というのは公開資料の読みで、実測の記録には無い。`Docs/GoogleChat.md` の「制限」)

### メンションの通知 (`.Extras` の `GoogleChatMentionNotifier`)

- Extras の届け方の口 `IPersonalNotifier` (Extras.Server 0.42.0。公開済み) の実装。手本は Connectors.M365 の `TeamsMentionNotifier` (同じ形: ホストが `MentionApi` の 4 つ目の引数の対応表に並べ、デザインの `MentionNotifiers` の Name で選ぶ)
- 宛先 (`RecipientAddress` = デザインの宛先の項目の値) は Chat の利用者のリソース名 `users/数字` だけ (メールアドレスは使えない。実測)。送り先は `ChatDirect` (DM) だけで、スペースへは送らない
- 本文は、題 (`TopicTextFormat`。`{SenderName}`・`{ModuleName}`・`{RecordId}`・`{FieldName}`) とリンク (`LinkFormat`。必須・https。値は URL のパスの 1 区切りとしてエンコード)。ホストが自分で作る口 (`CreateTopicText`・`CreateLink`) もある
- 題のひな型に入る値は文字として出す (`<` `>` は全角に・制御文字は空白に。表示名に `<users/数字>` や `<URL|文字>` を入れても、メンションやリンクにならない)。`GoogleChatNotifier` は `< >` のある題を断るので、変えずに渡すと、その人のメンションの通知が全部出なくなる
- 投稿の ID (`RequestId`・`MessageId`) は呼ばれるたびに作る (Extras は 1 人につき 1 回だけ呼び、送り直さない。同じ人への 2 回目の通知を、送り直しとして捨てない)
- 例外を投げず `PersonalNotifyResult` で返す。失敗の理由は理由のコードと短い説明だけ (宛先の値・鍵・Google の文言は入れない。題とリンクを作る所 = ホストの渡した口か、既定のリンクの組み立て、が例外を投げたときだけは、その例外の文言が入る)。メンション以外の種類 (`Kind`) は送らずに `Failed`
- 設定の誤り (題のひな型が空・題のひな型の決まった文に `<` `>` か改行以外の制御文字がある・リンクのひな型が https の URL にならない) は、作るときに `GoogleWorkspaceException`
  (題のひな型の `<` `>` は、送るときに `GoogleChatNotifier` が断るので、作れると、どの通知も `InvalidTopic` で失敗する。`CreateTopicText` の返す文字は、送るときにしか分からない)

### 利用者の一覧 (`GoogleChatMembers`)

- メンションの通知の宛先 (`users/数字`) を、導入する人が調べるための口。`GET v1/spaces` (Chat アプリの入っている DM とスペース) → スペースごとに `GET v1/{space}/members`。読むだけ (スコープは `chat.bot`)
- 返すのは、スペース 1 つにつき 1 件の `GoogleChatMember` (`users/数字`・表示名・スペース・DM か・スペースの表示名)。人 (`type: HUMAN`) で `users/数字` の形のものだけ。メールアドレスは Google が返さない
- 続きのページは、`nextPageToken` が無くなるまでたどる (実物は、空で `nextPageToken` だけのページを返す。件数で止めない)。1,000 ページで終わらなければ例外
- 設定は `GoogleChatSettings` の鍵・`TimeoutSeconds`・`ApiUrl`・`TokenUrl` だけを使う (`AllowedSpaces`・`AllowedLinkOrigins` は見ない。`GoogleChatNotifier` は、リンクのオリジンが無いと作れないので、口を分けた)
- 失敗は `GoogleWorkspaceException` (読むだけなので、結果に包まない)。429・5xx・通信の失敗は、ほかの読み出しと同じにやり直す。2xx で JSON のオブジェクトでない応答も例外 (「0 人」にしない)
- 道具は Example の `Tools/ListChatUsers` (鍵のファイルを引数か環境変数 `GoogleChat__ServiceAccountKeyFile` で渡す。出力はタブ区切りで、利用者ごとに 1 行にまとめる)。パッケージには入らない

## Designer

| 呼ぶもの | 呼ぶ所 | 内容 |
|---|---|---|
| `Initialize(DesignerEnvironment)` | `OnStartup` の `base.OnStartup(e)` より前 | `SpecDocs/*.md` を `SpecDocCatalog` に登録 (ai-refresh が `_specs/GoogleSheets.md` に書き出す) |
| `Setup(DesignerEnvironment)` | `base.OnStartup(e)` の後 | メニュー Tools > Google スプレッドシートのメタ情報を更新 (型か読み取り専用が変わった列・型を決められずに文字にした列があれば、窓で知らせる)・デザインチェックの案内 (メタ情報が無い・接続文字列の誤り・列の定義とフィールドの食い違い) |
| `CreateConnectors(dataSources)` | `IDbAccessorFactory` の実装 | 接続ごとの `new GoogleSheetsConnector(connection, GoogleSheetsMetadataFile.FromProject(プロジェクトのフォルダ))` |

- メタ情報の更新は、データソースごとに、接続を作って行う。途中のデータソースが失敗しても (接続文字列の誤りも)、残りを続け、書き終えた分は、表の定義を読み直して知らせを出し、その後に、最初の失敗の文言を窓で出す (成功のトーストは出さない。窓の文言の前に、更新できたデータソースの名前と、できなかったデータソースの名前を付ける)
- デザインチェックは、メタ情報のファイルが読めないとき、「メタ情報が無い」の案内より先に、読めない理由を出す (読めないと、表の定義が 1 つも取れない)
- メタ情報の更新は、終わりのトーストの後に、前のメタ情報から型か読み取り専用が変わった列と、型を決められずに文字にした列を、閉じるまで残る窓 (`MessageWindow`) で知らせる (それぞれ 20 列まで並べ、残りは数だけ。知らせる列が無ければ、トーストだけ)
- デザインチェックの、列の定義とフィールドの食い違い (`GoogleSheetsMetadataFile.FindFieldProblems`) は、`FieldDesignCheckInfo` (位置は、モジュール・フィールド・`DbColumn`) で出す。
  指摘のコードは `GoogleSheetsDesignCheck:1` (型の食い違い)・`GoogleSheetsDesignCheck:2` (読み取り専用の列の入力できるフィールド)。デザインのファイルの抑止の設定 (`SuppressedDesignChecks`) が指すので、番号は変えない・欠番は使い回さない。
  メタ情報のファイルが読めないときは、その例外の文言を 1 件の指摘にする
- 接続文字列が誤っているデータソースは `CreateConnectors` が飛ばす (例外にするとプロジェクトを開いた時点でデザイナが止まる)
- プロジェクトを開いていない (`CurrentFileDirectory` の NullReferenceException) ときは、メタ情報のファイルを使わない
- 文言は UI の言語が日本語なら日本語
- `SpecDocs/GoogleSheets.md` には**ライブラリの仕様だけ**を書く (ホストの挙動は書かない)

## Example (`Source/Example`)

- M365 の Example の写しを Google 用に直したもの (Starter の Cookie 認証のホスト・.NET 10 + デザイナ (.NET 8) + デザイン)。動かし方は `Docs/Example.md`
- データソース名は `GoogleSheets`。接続文字列は appsettings に書かず、環境変数 `ConnectionStrings__GoogleSheets` で渡す (`Data/start-example.ps1`。`-Mock` でモック用の使い捨ての鍵を作る)
- 結線: サーバー `LowCodeApp.Server/Infrastructure/DataService.cs` (`GoogleSheetsMetadataFile.FromDeployedDesign`)、デザイナ `App.xaml.cs`・`DbAccessorFactory.cs`
- 保存と読み出しの失敗の文言は `Infrastructure/ExceptionHandlerUtils.cs` (読み出しの失敗は、画面の Id と例外の文言を結ぶ行をログに出す。保存の失敗は、Google が断った `InvalidRequest`・書き込む権限が無い `Forbidden`・キーの重なりと行のずれ `Conflict`・結果不明 `WriteResultUnknown`・回数の上限 (HTTP 429 の `ServiceUnavailable`。読み出しの失敗にも付ける) を文言の先頭に付ける)。
  失敗の種類は、いちばん外側の `GoogleWorkspaceException` で見る (コネクターは、種類を言い換えるときに元の例外を内側に持つ。内側まで探すと、言い換える前の種類の文言になる)
- `Design/ServerFiles/googlesheets.GoogleSheets.metadata.json` はモックの初期データから作ったもの (タブの ID 101・102・103。表は名前の順)。SeleniumTest の `ExampleMetadataTest` がモックから取り直したものと同じことを確かめる。デザインを変えたら取り直す
- `Tools/UpdateMetadata` (メタ情報を画面なしで取り直す)・`Tools/ListChatUsers` (Chat の利用者の `users/数字` を一覧にする)。どちらも `.Server` だけを参照するコンソールのアプリで、slnx には入れていない
- デザイン: 案件 `Project` (Id = ProjectId を手入力・依頼の一覧)・依頼 `Request` (Id = OperationId・案件へのリンク)・案件ごとの依頼の金額 `RequestSummary` (クロス集計)・ユーザー・連絡 `Note` (Id = NoteId・案件へのリンク・本文は Extras の RichTextField)・メンションの候補用のユーザー `Member` (ユーザーの表を見る・書き込めない)
- メンションの通知: 連絡の本文でメンションして保存すると、Extras の `MentionApi` → `LowCodeApp.Server/Extras/MentionNotifierTable.cs` (名前 `GoogleChat`) → `GoogleChatMentionNotifier` → Chat の DM。
  設定は appsettings の `GoogleChat` (鍵は環境変数で渡す。鍵が無ければ届け方なし) と `GoogleChatMention` (題とリンクのひな型。既定のリンクは `https://localhost:7137`)。宛先はユーザーの表の列 `chat_user` (`Data/main.sql`。ユーザーの管理の画面の「Chat の利用者」)。
  `start-example.ps1 -Mock` はモックの Chat へ送る設定も作る。`-Https` は https://localhost:7137 で起動する (投稿のリンクから画面を開くとき)。
  接続文字列の `Sheets` に `Notes` を書いていないアプリでも、ほかの画面は動く (連絡の画面だけがエラー)
- Example のデザインのファイル (`Modules/` の JSON と `app.clprj`) は、デザイナ (本体 1.4.1) が保存した形で入れてある (末尾は `}` で終わり、改行が無い。`app.clprj` の `Versions` は本体 1.4.1.0・Extras 0.40.0.0)。手で書き直すときは、その形 (項目の順・末尾) を変えない (変えると、次にデザイナで開いた人の所で差分が出る)。`designer.settings.json` だけは、末尾が `}` + CR (LF なし) のまま
- `Design/designer.settings.Development.json`・`Design/.ide/` はリポジトリに入れない (`.gitignore`)

## 決めてあること (理由つき)

- データソース 1 つ = スプレッドシート 1 つ。表名は `Sheets` の別名で、タブは sheetId で選ぶ (タブの名前は利用者が変えるので、名前で結ぶと壊れる)
- 資料 (02) の Profiles / CredentialRef / AllowedOperations は採らない (ほかのコネクターと同じ「接続文字列 1 本」にそろえる。書き込みの可否は `AllowWrite` 1 つ)
- 認証はサービスアカウントだけ。本人 OAuth とドメイン全体の委任は作らない (本人 OAuth はホストのログインとの結線が要る。委任は権限が強すぎる)
- `TimeZone` は持たない (日時は壁時計の時刻のまま返し、`IsUtcInstant` を立てないので、換算に使う所が無い。書くと知らないキーのエラー)
- 列の型はメタ情報の更新のときに推定し、ファイルに残す (読み出しのたびに推定すると、行によって型が揺れる)。直した型は `KeepType` で残す
- 型の混ざった列・数式の入った列と、フィールドの食い違いは、読み書きの組み立てを変えずに、メタ情報の更新の知らせとデザインチェックで伝える
  (型の推定を、混ざった列のエラーに変えると、文字の列として使っている台帳が更新できなくなる。追加で読み取り専用の列の値を断ると、数式の列を表示しているフィールドの値が写るレコードのコピーが保存できなくなる)
- 書き方の誤り・読めない値は例外 (黙って既定値・別の値にしない。違う値で動くより止まる方が直せる)
- MaxRows を超えたら例外 (切り捨てると件数・集計が黙って違う)
- 書き込みは既定で不可 (`AllowWrite=false` ではトークンも読み取りのスコープで取る)
- 更新は `values.update` でなく、書く列だけを書く要求で行う (書かない列・数式を上書きしない。いまの実装は `values:batchUpdateByDataFilter` で、書かない列は `null`)
- 行は一時の目印 (Developer Metadata) で指して書く (行番号で書くと、確かめた後に行が動いたとき別の行に書く)。目印は書くたびに付けて外す (行ごとに常に付けておくと、利用者が画面で足した行・複製した行の扱いと数の上限の問題が出る)
- 書き込みは送り直さない (行の追加・投稿が重なる)。結果不明は例外 / `Unknown` で伝える
- 位置で書く要求が 429 で断られたら、打ち切らずに、タブの読み直しからやり直す (割り当ては利用者の全員で分け合うので、429 はふつうに起き、待てば通ることが多い。同じ要求をそのまま送り直すのは、待っている間の編集で書く先が変わるので、しない)
- 追加の前にタブを読んでキーの重なりを断る (append は重なりを確かめない)
- 読み出しはグリッドの `effectiveValue` で行う (`values.get` の `UNFORMATTED_VALUE` にはエラーの印が無く、エラーの文字を入力したセルと見分けられないため)
- 時刻の書式の数値は Number (TimeOnly の型をデザインに持ち込まない。必要になったら足す)
- Chat は DM が無ければ失敗にする (共有スペースへ回すと、ほかの人に見える)
- Google のエラーの文言は削らない (プロジェクトの番号・案内の URL も。秘密ではなく、どのプロジェクトの設定を直すかの手がかりになる)
- 列を保護したタブへの追加を `OVERWRITE` で送らない (追加も削除も断られるまま。`OVERWRITE` は行を挿し込まず、2 行まとめての追記で表の下の内容を上書きした)
- 追加を `appendCells` (タブを ID で指せる) に替えない (`values:append` のまま。`appendCells` は、タブのどこかの列に値のある最後の行の下に入るので、表の下や右に注記などを置いたタブで、足した行が離れた所に入る。
  上の行の書式・チェックボックスを引き継がず、応答に位置も `tableRange` も返らない。実測)
- 見出しのセルが数式の列は、列ごと読み取り専用のまま (データの行で見分ける形は、行の無い・少ないタブで見分けを誤ると、配列数式を壊す)
- 行を消す削除を、追加・更新と別の設定にしない (書き込みの可否は `AllowWrite` 1 つのまま。設定で選ばせても、許可した後の危なさは同じ。429 の待ちの間は入らなくなり、残る 0.3 秒ほどの形は、応答で気づいて伝える)。
  スプレッドシートの画面でほかの人も行を消す台帳には、文書で論理削除を勧める (本体は、論理削除の項目のあるモジュールの削除を、更新として呼ぶ。行番号で消す要求が送られない。モックで確かめた)
- 更新で値を消すときは `""` を送る (消す専用の要求に分けない。更新 1 回が書き込み 2 つに分かれ、片方だけ成功する形ができる)
- ごく小さい数値は 0 と読む (断らない。15 桁に丸めるのと同じ扱い)
- 1 分ごとの割り当ての長いやり直しの間隔は、Chat にも同じに掛ける (1 分ごとの割り当てなら、どの API でも明けるのに同じくらい掛かる)
- 例外の内側 (`InnerException`) の .NET の例外は外さない (通信の失敗の `HttpRequestException` にはホスト名とポートが、鍵のファイルを読めないときの例外にはファイルのパスが入ることがある。コネクターの文言には入れていない。原因を調べる手がかりで、既定の接続先は Google の公開の名前。
  鍵のファイルの項目に鍵の中身を書いた取り違えだけは、ファイルを読む前に断って、内側の例外を作らない)

## 守ること

- 公開リポジトリ。実物のスプレッドシートの ID・鍵・サービスアカウントのメール・利用者の ID・ホスト名・人名を、コード・テスト・文書・ログ出力に書かない (例は作り物。テストの鍵はテストの中で作る)
- 実物で確かめていないことを「確認済み」と書かない
- **このファイル・`Docs/Handover.md`・`Docs/TODO.md` には、今の状態だけを書く** (いつ流した・いつ直した・直す前はどうだった、の経過を書き足さない)。どこに何を書くかは `Docs/Handover.md` の「機能を足す・直すときの進め方」の表
- 実物で分かったことは、`Docs/VerifiedBehavior.md` の当てはまる章を今の結果に書き直す (送った要求と応答の細部は `Docs/Details/TestResults.md` の末尾に足す)。`Docs/TODO.md` の 1 にあった項目なら、そこから消す
- 前提と違う所が見つかったら、**コード (`.Server`)・モック (`GoogleWorkspace.Mock`)・文書 (`Docs/GoogleSheets.md` か `GoogleChat.md`・導入する人に関わることは `Docs/Admin-GoogleSheets.md` か `Admin-GoogleChat.md`・`GoogleWorkspaceMock.md`・`VerifiedBehavior.md`・このファイルの設計) の 3 か所で** 直す
  (モックだけ・コードだけを直すと、テストが実物と違う前提のまま通り続ける)。モックを実物に合わせたら、その形を `.Test` の `MockShapeTest` に足す
- 利用者向けの文書は、読む人で分ける: 導入する人 (Google Cloud の操作・共有・スプレッドシートの持ち主が直すこと・守ること・Chat アプリ・利用者の情報) は `Docs/Admin-GoogleSheets.md`・`Docs/Admin-GoogleChat.md`、
  アプリを組み込む人 (接続・コード・デザイナ・エラー) は `Docs/GoogleSheets.md`・`Docs/GoogleChat.md`。この 4 つの本文には、日付・経過・「確かめました」と、Google の応答の細部を書かない
  (確かめた記録は、各文書の終わりの「確認の履歴」。細部は `Docs/VerifiedBehavior.md` とこのファイルの設計。書き分けの決まりは `Docs/Handover.md` の「機能を足す・直すときの進め方」の表)
- 検証用の鍵 (`$HOME\.clb-google-test\keys\`) は平文のファイル。開かない・表示しない。検証の環境はリリースまで片付けない (`Docs/TestEnvironment.md` の 8 章)
- 本体・Extras・ほかのコネクターのリポはここから編集しない。本体の口が足りなければ回り込まずに「未対応」にして書き、相談する
- ホストに置くべきもの (Controller・DI の要求) をライブラリに持ち込まない
- 文書 (README・Docs・CLAUDE.md・コメント) は日本語。会社名の表記は Codeer
- コミット・push・ブランチの作成・NuGet の公開はユーザーがする

## 確認済み・未確認・未実装の置き場所

このファイルには、今の設計と決まりだけを書く。確かめた結果と残りは、次の文書にある。

| 内容 | 文書 |
|---|---|
| 実物の Google で確かめたこと (章別) | `Docs/VerifiedBehavior.md` |
| 送った要求と応答の細部 (行った順) | `Docs/Details/TestResults.md` |
| 検証の環境の今の状態 | `Docs/TestEnvironment.md` の 8 章 |
| REQ-01 の項目ごとの扱い・根拠が弱い所 | `Docs/Details/Req01Status.md` |
| 未確認・直すかを決めていない所・未実装・決めて見送ったこと | `Docs/TODO.md` |
| モックと偽物の HTTP で確かめていること | 上の「ビルド・テスト」 |
| これまでの作業の経過・環境を作った / 片付けた記録 | `Docs/Details/WorkLog.md`・`Docs/Details/EnvironmentLog.md` |
