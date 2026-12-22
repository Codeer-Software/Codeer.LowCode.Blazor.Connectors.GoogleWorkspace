# Codeer.LowCode.Blazor.Connectors.GoogleWorkspace - Project Guide

## プロジェクト概要

製品名は Elaphos (旧称 Codeer.LowCode.Blazor。文中の CLB はその略)。パッケージ ID・名前空間・リポジトリ名は `Codeer.LowCode.Blazor` のまま。

Elaphos を Google Workspace につなぐコネクター。2 つの機能を持つ (片方だけでも使える)。

- **Google スプレッドシート**: CLB のモジュールをスプレッドシートのタブに結び付ける (本体の `IDataSourceConnector` の実装)
- **Google Chat の通知**: 利用者 1 人の DM か許可したスペースに、定型文とリンクを投稿する部品 (`GoogleChatNotifier`)。
  宛先の利用者の ID (`users/数字`) を一覧にする口 (`GoogleChatMembers`) と道具 (Example の `Tools/ListChatUsers`) もある (2026-12-22)。
  Extras の RichTextField のメンションの通知を、この部品で DM に出す届け方もある (別のパッケージ `.Extras` の `GoogleChatMentionNotifier`。2026-12-22 に作り、同じ日に実物の Chat で、利用者 1 人を相手に通した)

どちらも Google のサービスアカウントの鍵 (JWT・RS256) でトークンを取り、REST の API を HttpClient で呼ぶ (Google の SDK・認証ライブラリは使わない)。
NuGet パッケージ `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server` / `.Designer` / `.Extras` (MIT) として配布する予定 (未公開)。

**実物の Google で確かめたのは、スプレッドシートの一部と Chat の投稿** (2026-12-17・18・21・22。21 日は、環境を戻して 2 回目の実測も行った。会社の Google Workspace の組織の中の検証用のブックと、利用者 1 人・テスト用のスペース。結果は `Docs/TestEnvironment.md` の 4 章と 6 章「実測の結果」):
サービスアカウントの鍵でのトークンの取得・型の推定・読み出し・追加 / 更新 / 削除・行の目印 (Developer Metadata) の動き・Chat アプリの準備・DM とスペースへの投稿・送り直しの重なり・エラーの応答の形 (400 / 401 / 403 / 404 とトークンの口)。Example を実物につないだ画面 (読み出し・追加 / 更新 / 削除・セルのエラーの文言) も確かめた。2 回目の実測で、保護された範囲・閲覧者の共有・Sheets API の無効・共有ドライブ・目印の上限・配列数式のほかの形と、コネクターを通した例外の文言を確かめた。Sheets の 429 (割り当て) は、2026-12-22 に出た。5xx の応答は、まだ見ていない。
ほかはモック (`Source/GoogleWorkspace.Mock`) と偽物の HTTP で確かめただけ。モックの応答の形は、Sheets の実測した所は実物に合わせてあり、残りは Google の公開資料の読み (`Docs/GoogleWorkspaceMock.md` の「実物との違い」)。

- **ターゲット**: .NET 8.0 / C# (Nullable 有効, ImplicitUsings 有効)
- **本体**: NuGet パッケージ `Codeer.LowCode.Blazor` 1.4.1 で参照する (2026-12-22 に 1.3.76 から上げた。メンションの届け方の口の入った Extras.Server 0.42.0 が 1.4.1 を要るため。本体のソースは参照用で、編集しない)。
  コネクターの約束 (条件の形・空の値・日時・並び・書き込み) は、マニュアルの「データソースのコネクターを作る」
  (https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Manual/blob/main/JP/user_code/data_source_connector.md)。
  読み出し・集計・書き込みの組み立てを変える前に読む。本体のソースが手元にあれば `DataIO/Connectors/` の doc コメントが正本
- **作りの手本**: `Codeer.LowCode.Blazor.Connectors.M365` (同じ構成。`QueryPlanner.cs`・`QueryPlans.cs`・`QueryExecutor.cs` は M365 版の写しを、行を読む所 (`ReadSession`) だけ直したもの。共通化は先送り)
- **現在地と次にやること**: `Docs/Handover.md` と `Docs/TODO.md`。このファイルの末尾の「確認済み・未確認・未実装」も
- **調査資料**: `Docs/01-GoogleWorkspace-API.md` (API 調査)・`02-GoogleWorkspace-Design.md` (仕様案)・`03-GoogleWorkspace-Test.md` (実環境の準備と受入試験)。
  外部の調査者の提案で、このリポの決定ではない (食い違うところは「決めてあること」が優先)。資料が触れている `contract/`・`examples/`・`testing/` はこのリポに無い
  - `Docs/04-GoogleWorkspace-ResearchRequest.md`: 追加調査の依頼書 (73 項目。番号は 1〜73。実装で置いた前提を実物で確かめる。文中の REQ-01)。**このファイルは書き換えない**。
    外部の回答を待たずに、自分たち (担当者 + Claude Code) が実物の Google で確かめている。環境の作り方・実測の順・結果は `Docs/TestEnvironment.md`、
    公開資料による回答は `Docs/05-GoogleWorkspace-REQ-01.md`、実測で送る要求は検証キット `Docs/GoogleWorkspace-REQ-01.http` (キットのファイルも書き換えない。実物の ID はリポジトリの外に置く)。
    項目ごとに、実測したか・何が残っているか・進めるときの準備と、実測で出た「決めたこと」「決めていないこと」は `Docs/Details/Req01Status.md` (2026-12-21 のレビューと 2 回目の実測。実測を足したら、そこの行も直す)。
    前提と違う所が見つかったら、**コード (`.Server`)・モック (`GoogleWorkspace.Mock`)・文書 (`Docs/GoogleSheets.md`・`GoogleWorkspaceMock.md`・このファイル) の 3 か所で** 直す
    (モックだけ・コードだけを直すと、テストが実物と違う前提のまま通り続ける)。モックを実物に合わせたら、その形を `.Test` の `MockShapeTest` に足す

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
│   └── Live/                            # 実物の Google を相手にするテスト (環境変数が無ければ Ignore。Sheets の 3 件は 2026-12-17、Chat の 2 件と配列数式の表の 1 件は 2026-12-18 に実物で成功。本体 1.4.1 では、6 件とも 2026-12-22 に成功)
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
- dotnet CLI は `MSBUILDDISABLENODEREUSE=1` と `-m:1`。終わったら `dotnet build-server shutdown`
- ソース (`.cs`・`.csproj`・`.md`・`.json`) は CRLF・UTF-8
- `.Test` は 243 件・3 秒ほど (ほかに Live の 6 件は環境変数が無ければ Ignore)
  - `SettingsTest`: 接続文字列の読み取りと誤り・鍵が文言に出ないこと
  - `ConnectionTest`: 偽物の HTTP (`FakeHandler`) で、JWT の形と署名・トークンの持ち回り・401 / 429 (1 分ごとの割り当ての形は、長めの間隔と案内の文言) / 5xx・書き込みを送り直さないこと・リダイレクト。既定の送信が応答を gzip で求めて展開すること・展開できない gzip の応答を通信の失敗として扱うこと (ループバックのサーバー)
  - `DefinitionTest`: 型の推定・見出しの誤り (見出しのセルがエラーのときは、そのセルを示す。見出しの最後のセルがエラーのときも)・メタ情報のファイル (書き出し・KeepType・読めないファイル)
  - `ReadTest` / `WriteTest`: モック + 本物のコネクター + 本体の `ModuleDataIO` (`MockHarness`)。データはモックの `mock-data.json` (テストごとに作り直す)
  - `MockShapeTest`: モックの応答の形が、実物で見た形 (`Docs/TestEnvironment.md` の 6 章) と同じこと。コネクターを通さずにモックへ要求を渡して JSON を見る。実測した範囲だけ (エラーとトークンの口は、モックが実物と同じ所だけ)
  - `GoogleChatNotifierTest`: モックの Chat API
  - `GoogleChatMembersTest`: 利用者の一覧 (`GoogleChatMembers`)。モックの Chat API と、モックが返さない形 (アプリのメンバー・形の合わない名前・終わらない続き) を返す偽物の HTTP
  - `GoogleChatMentionNotifierTest`: メンションの届け方 (`.Extras`)。モックの Chat API と、結果の写し方だけを見る偽物の `IGoogleChatNotifier`
  - `Live/`: 実物の Google (環境変数 `ConnectionStrings__GoogleSheetsLive`、書き込みは `GoogleWorkspaceTest__AllowWrite=1`、Chat は `GoogleWorkspaceTest__ChatKeyFile`・`ChatSpace`・`AllowSend=1`、配列数式の列がある表は `ConnectionStrings__GoogleSheetsLiveArray`)。足す行のキーは `clb-live-` で始め、最後に消す
- SeleniumTest (17 件・1 分半ほど。Chrome が要る): `MSBUILDDISABLENODEREUSE=1 dotnet build Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.SeleniumTest -m:1` → **`dotnet build Example/LowCodeApp.Server -m:1 --no-incremental`** → `dotnet test ... --no-build`。
  **流す前に、いつも Example のサーバーを差分なしでビルドし直す** (テストのプロジェクトのビルドの後に。テストのプロジェクトのビルドが Example を差分ビルドすると、クライアントの出力が食い違って画面が動かない。
  2026-12-22 に、これを飛ばして 2 回失敗した: Example のサーバーのコードを直した後と、テストのコードを直した後)
  Example のサーバー (`LowCodeApp.Server` のビルド出力) を別プロセスで起動し、DB と App.zip は一時フォルダに作る。モックは同じテストのプロセスの中 (Kestrel)
  - ログインしてから最初の画面が 10 秒以内に出なければ、テストを 1 つも走らせずに全体を失敗にする (`WebDriverManager.WaitClientStarted`。ふつうは 2 秒ほど。2026-12-22 に足した)。
    「The client (Blazor WebAssembly) did not start within 10 seconds after login.」と出たら、Example のクライアント (Blazor WebAssembly) のビルド出力の食い違い (`_framework` のファイルが 404)。`dotnet build Example/LowCodeApp.Server -m:1 --no-incremental` で作り直してから流す
    (足す前は、ほとんどのテストが 30 秒ずつ時間切れになり、全体で 9 分近くかかった。足した日に、本物の食い違いが 1 回起きて、3 秒で止まった:
    テストのプロジェクトのビルドが Example を差分ビルドした後で、ブラウザーのコンソールに `_framework/LowCodeApp.Client.<ハッシュ>.pdb` の 404 が出て、画面がエラーの表示になった。案内のとおりに作り直すと通った)
  - 環境変数 `GoogleWorkspaceTest__ExampleDirectory` があれば、SeleniumTest と DesignerTest は、そのフォルダのホスト (Example の写しを NuGet パッケージの参照に替えてビルドしたもの) を起動する。公開の前の確かめ用 (`Docs/TODO.md` の 2)。ふだんは入れない
- DesignerTest (5 件・30 秒ほど): VS の MSBuild で `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest` をビルド (Example のデザイナも一緒にビルドされる) → `dotnet test ... --no-build`。デザイナが画面に出る。
  1 回の起動に上限 (120 秒) があり、超えたら起動したプロセスだけを止める
- モックは TestServer で立てる (ポートを開かない)。`ConnectionTest` の gzip のテストだけは、既定の送信 (SocketsHttpHandler) を確かめるために、ループバック (`127.0.0.1` の空いたポート) にサーバーを立てる。接続が切れたときの例外は `AbortAsHttpRequestExceptionHandler` で実物と同じ `HttpRequestException` にしている
- 製品のアセンブリへの InternalsVisibleTo は出さない (`.Server` の internal を見せるのはテストだけ)

## 設計: Google スプレッドシート

### 設定 (`GoogleSheetsConnectionSettings`)

- `Provider=GoogleSheets;SpreadsheetId=...;Sheets=表名:タブの ID[:キーの列の見出し],...;ServiceAccountKeyFile=...` (または `ServiceAccountEmail` + `PrivateKey`)
  `;AllowWrite=false;HeaderRow=1;MaxRows=5000;TimeoutSeconds=100;ApiUrl=...;TokenUrl=...`
- 知らないキー・値の誤りは例外 (黙って既定値にしない)。`Sheets` の誤りは「何番目か」だけを言う (値を出さない)。鍵の誤りの文言に鍵を出さない (内側の例外も付けない)
- URL の差し替えは https だけ (http はループバックだけ)。利用者名・クエリ・フラグメントは不可
- `FromDataSources` は同じ設定 (メール・鍵の SHA-256・URL など) に同じ接続を返す (トークンを持ち回る)

### 表と列

- タブは sheetId で選び、読むたびに今のタイトルを引いて A1 記法にする (`'` は重ねて引用符で囲む)
- 列は見出しの行。見出しの検査は `SheetsTableDefinition.GetHeaderProblem`。見出しのセルがエラー (許可の前の `IMPORTRANGE` など) なら、そのセルの列とエラーの文字を示して例外 (型の推定と読み出しの両方。見るのは、見出しの列と、そのすぐ右に続くエラーのセル = 見出しの最後の列がエラーになったもの。空のセルを挟んだ右のセルは見ない)
- 型はメタ情報の更新のときに推定する (`GoogleSheetsConnection.InferColumnsAsync`。グリッド (`ReadGridAsync`) の `effectiveValue`・`numberFormat.type`・`userEnteredValue`)。DATE → Date、DATE_TIME → DateTime、ほかの数値 → Number、真偽 → Bool、混在・空 → String。
  数式の列は ReadOnly。配列数式が値を流し込んでいる列 (値があるのに `userEnteredValue` が無いセルのある列) と、見出しのセルが数式の列も ReadOnly (流し込み先には `formulaValue` が無い。書くと配列数式が壊れる)
- `DbColumnDefinition`: `RawDbTypeName` は `sheets_text`・`sheets_number`・`sheets_date`・`sheets_datetime`・`sheets_bool`・`sheets_row`。どの列も IsNullable。`IsUtcInstant` は立てない
- キーの列を書いた表はその列がキー。書いていない表は `__row` (行番号・decimal) をキーにした読み取り専用の表 (`__row` はメタ情報のファイルに書かず、実行時に足す)

### 読み出し

- `spreadsheets.get` (タイトルと行数) → グリッド (`spreadsheets.get?ranges='タイトル'!見出しの行:行数&fields=sheets(properties(sheetId,title),data(startRow,startColumn,rowData(values(effectiveValue))))`)。
  応答の sheetId・startRow (見出しの行 - 1)・startColumn (0) を確かめる (`GridRows`)
- 見出しがメタ情報と違えば例外 (メタ情報の更新を案内)。末尾の省略された空のセルは補う。全部空の行は飛ばす (打ち切らない)。空と `""` は null
- MaxRows を超えたら例外 (切り捨てない)。キーの空・重なりは例外
- 数値は JSON の数値を、有効桁 15 桁に丸めた decimal に読む (`SheetsValues.TryGetNumber`。指数表記も読める。実物は計算の結果を 17 桁まで返すので、丸めないと `=0.1+0.2` が `0.30000000000000004` になり、画面の `0.3` と合わない。書き込みが 15 桁を超える数を断るのと同じ丸め。decimal に入らない大きさの値は、型に合わない値として例外。日付・日時のシリアル値は丸めない)
- セルのエラー (`effectiveValue.errorValue`。`SheetsValues.FromCell`) と型に合わない値は、行と列を示して例外。文字として入っているエラーの文字 (`RAW` で書いた・アポストロフィつき・値として貼り付けた `#N/A`) は `stringValue` なので文字のまま
  (`USER_ENTERED` で書式なしのセルに入れたエラーの文字と、書式が自動のセルに画面で打ったエラーの文字は、エラーの値になる)。非表示・フィルターで隠れた行も読む
- 条件・並び・ページ・件数・結合・exists・集計は全部メモリ (`QueryExecutor`)。読んだ行にいつも条件の全体を当てる。並びの最後にキーを足す
- 同じ要求の中では同じタブを 1 回だけ読む (`ReadSession`)。要求をまたいでは持たない

### 書き込み (`GoogleSheetsConnector`)

- `AllowWrite=true` で、キーのある表だけ。ほかは例外
- 追加: タブを読んでキーの重なりを確かめ (`Conflict`)、`values:append` (`RAW`・`INSERT_ROWS`・見出しの全部の列。読み取り専用の列と値の無い列は `null` = 書かない。`""` を送ると、見えない空の文字が入り、配列数式の流し込み先では配列数式が `#REF!` になる)。キーが空なら文字の列だけ GUID を採番。応答の `updatedRows` が 1 でなければ結果不明。
  行が入る位置は Google が決める: 見出しから続く行のかたまりのすぐ下に挿し込まれ、途中に全部が空の行があるタブでは、その空の行の上に入って下の行がずれる (実測。上書きはしない。読み出しは空の行を飛ばすので、足した行は読める)
- 更新 (`WriteLock` の中): タブを読んでキーで行を探す (無ければ IsUpdated=false)。ExpectedVersion と Where をメモリで確かめる。値を変換する (目印を付ける前に断る)。
  1. 目印を付ける: `createDeveloperMetadata` (key `codeer.lowcode.row`・value は GUID・`PROJECT`・位置は行の `dimensionRange`)。結果不明は「何も書いていない」`ServiceUnavailable` に変える
  2. 目印の行を `values:batchGetByDataFilter` (`FORMULA`) で読み、キーが同じこと (違えば `Conflict`「moved」)・書くセルが数式でないことを確かめる
  3. `values:batchUpdateByDataFilter` (`RAW`・A 列からの 1 行・書かない列は null) で目印の行に書く。書いたセルが 0 (目印の行が消された) なら IsUpdated=false
  4. `deleteDeveloperMetadata` で目印を外す (失敗は無視。目印が残るだけ)
- 削除: 目印を付ける → 確かめる (目印の今の行番号を読む) → 1 つの `batchUpdate` に 3 つの要求を入れて消す (`GoogleSheetsConnection.DeleteAnchoredRowAsync`。2026-12-22 に直した):
  1. その行にある目印を外す (`deleteDeveloperMetadata`。ID と位置 (`metadataLocation` + `EXACT_LOCATION`) の両方で指す。その行に無ければ何もしない)
  2. 同じ `metadataId` の目印を、その行に付け直す (目印が別の行に残っていれば、ID の重なりで 400 = 行が動いていたら、要求の全体が行われない)
  3. その行を消す (`deleteDimension`。付け直した目印は行と一緒に消える)
  - 400 で断られたら、目印の今の位置を読み直し、読んだ位置と違えば `Conflict` (「moved while deleting」。何も消えていない)。同じなら、Google の理由のまま (保護の `Forbidden` など)
  - 200 で、1 の応答に外した目印が無ければ、目印の行はほかの人に消されていて、詰まって同じ番号に来た行を消したので `WriteResultUnknown` (版の履歴から戻すよう伝える)
- 同じプロセスの書き込みは `WriteLock` で 1 つずつ
- **制限**: メタ情報を更新した後で配列数式を足した列は、更新するまで読み取り専用にならない (書くと配列数式が壊れる。更新の前の確かめは、流し込み先を数式と見分けられない)。
  更新で値を消すと `""` を送るので、何も無いセルでなく空の文字のセルになる (読み出しは空。`ISBLANK` は FALSE)
- **制限** (実測): 保護の「編集できるユーザー」にサービスアカウントが入っていないセルへの書き込みは、Google が 403 でなく 400 `INVALID_ARGUMENT` で断る。コネクターは、文言 (`You are trying to edit a protected cell or object`) で見分けて `Forbidden` にする (2026-12-22 に直し、同じ日に実物で流した。文言が変わると `InvalidRequest` に戻る)。
  列を保護しているタブでは、その列に値を書かなくても、行の追加 (`INSERT_ROWS`) と削除 (`deleteDimension`) が同じ 400 になる (保護していない列の更新は通る。見出しの行だけの保護なら全部通る)
- **制限** (実測): 目印は、1 つのタブに 600 個まで (キー 18 文字 + 値 32 文字 = 50 文字 × 600 = 30,000 文字。行ごとの小さい上限は無く、ブックごとの上限は 66,755 個まで付けても当たらなかった)。外しそこねた目印がそこまで溜まると、更新と削除が 400 (`InvalidRequest`) になる。そのときの例外の文言で、掃除 (キーで指す `deleteDeveloperMetadata`。全部消える) を案内する (`CreateRowAnchorAsync`。自動では消さない: ほかのプロセスの書き込みの途中の目印も消えるため)
- **制限** (実測): 削除は行番号でしか指せないので、目印の位置を読んでから消す要求までの間 (続けて送る 2 つの要求の間。0.3 秒ほど) に、ほかの人が同じ行を消すと、詰まって同じ番号に来たすぐ下の行を消す
  (防げない。応答で気づいて `WriteResultUnknown` で伝える。その間に行が動いただけなら、何も消さずに `Conflict`)。楽観ロックに使える版は無い
- **制限** (実測): API の割り当ては、サービス アカウント 1 つにつき、読み出しが 1 分に 60 回・書き込みが 1 分に 60 回 (プロジェクトの既定)。読み出し 1 回はタブ 1 つにつき要求 2 つ、更新・削除 1 回は読み出し 3 つと書き込み 3 つ。
  超えると 429。1 分ごとの割り当ての 429 は、間を 4・8・16 秒に延ばしてやり直す (合わせて 30 秒ほど。2026-12-22 に直した。直す前は 7〜8 秒)。
  それでも断られたら、案内つきの `ServiceUnavailable` (書き込みは何も書かれない)。断られ始めてから通るまでは、実測で 15〜30 秒ほどなので、待ち切れないこともある

### 接続 (`GoogleClient`)

- トークン: JWT (iss・scope・aud = トークンの URL・iat・exp = 1 時間) を jwt-bearer で送る。期限の 5 分前まで持ち回る。スコープは Sheets が `spreadsheets.readonly` (AllowWrite=false) / `spreadsheets`、Chat が `chat.bot`
- 401 は 1 回だけトークンを取り直す。読み出しは 429・500 / 502 / 503 / 504・通信の失敗をやり直す (4 回まで。`Retry-After` が 60 秒を超えたら待たない)。書き込みは 429 だけ
  実物の Sheets の 429 には `Retry-After` が無い (2026-12-22 に実測)。待つ時間は、自前の間隔になる: ふつうは 1・2・4 秒 + ゆらぎ (`GetBackoff`)。
  1 分ごとの割り当ての 429 (`error.details` に、`reason` が `RATE_LIMIT_EXCEEDED` で `metadata.quota_unit` が `1/min` で始まる `ErrorInfo`。`IsPerMinuteQuota`) は 4・8・16 秒 + ゆらぎ (`GetQuotaBackoff`。1 分を待ち切る長さにはしない: 画面の要求が手前のプロキシの時間切れに掛かる)。
  4 回とも断られたら、Google の文言の後に、1 分ほど待ってやり直す案内を付ける (書き込みには「処理されていない」も)。`GoogleClient` は Chat と共用なので、Chat の 429 が同じ形なら、Chat も同じ間隔になる (Chat の 429 は見ていない)
- 書き込みの 5xx・3xx と、つながった後の通信の失敗は `WriteResultUnknown` (送り直さない)。つながる前の失敗 (名前解決・接続・TLS) は `ServiceUnavailable`
- 応答は gzip で受け取る (既定の送信 `GoogleClient.CreateDefaultHandler` の `AutomaticDecompression`。タブを丸ごと読むグリッドの応答が大きいため)。
  展開できない応答 (`InvalidDataException`) は、通信の失敗と同じに扱う (読み出しはやり直し、書き込みは `WriteResultUnknown`)
- リダイレクトに従わない。Cookie を使わない。本文の無い POST を作らない (`{}` を付ける)
- エラーの文言は Google の `error.message` (500 字まで)・HTTP の状態・`error.status`。秘密・ホスト名を入れない (Google の文言は削らないので、Sheets API が無効のときは、Google の案内の URL とプロジェクトの番号がそのまま出る)

### メタ情報のファイル (`GoogleSheetsMetadataFile`)

- `ServerFiles/googlesheets.<データソース名>.metadata.json`。`{Tables: [{Name, SheetId, Title, Key, Columns: [{Name, Type, ReadOnly, KeepType}]}]}`。Type は文字 (整数は不可)
- `FromProject` (デザイナ)・`FromDeployedDesign` (Web アプリ。App.zip の日時と大きさで差し替えを知る)・`UpdateAsync` (前のファイルの KeepType を残し、書く内容を読み直して確かめてから書く。同じファイルの更新は直列)
- 型・名前・重なりの誤りは飛ばさずに例外。SheetId・Title・Key は手がかりで、実行には接続文字列の `Sheets` を使う

## 設計: Google Chat の通知 (`GoogleChatNotifier`)

- 宛先は `ChatDirect` (`users/数字` だけ → `GET v1/spaces:findDirectMessage?name=users/...` で DM を引く。無ければ `Failed`・`DirectMessageNotFound`。共有スペースへ回さない) と `ChatSpace` (`AllowedSpaces` にあるものだけ。メンションは `<users/...>`)
- 投稿は `POST v1/{space}/messages?requestId=<UUID>&messageId=client-...` に `{text, markupSyntax: MARKUP_SYNTAX_CHAT}`。本文は Topic + 改行 + リンク (`AllowedLinkOrigins` の https だけ)。Topic に制御文字 (改行以外) と `< >` は不可。32,000 バイトを超えたら送らない
- `SendAsync` は例外を投げず `Sent` / `Failed` / `Unknown` で返す (作るときの設定の誤りだけ例外)。やり直すのは 429 だけ。応答なし・5xx・409 は `GET v1/{space}/messages/client-...` で確かめ、あれば `Sent`、無い / 確かめられなければ `Unknown` (`NotConfirmed`)
  - 400 で断られたときも投稿を読む (実物は、別の `requestId` で同じ `messageId` を送ると 409 でなく 400 を返す)。あれば `Sent`、無ければ `Failed` (`Rejected`)、確かめられなければ `Unknown`。無い投稿の GET は、実物では 404 でなく 403
  - 読む要求も 400 で断られたら (スペースの ID の形が合わない)、投稿は無いので `Failed` (`Rejected`)。無いスペースは、実物では 404 でなく 403 なので `Failed` (`Forbidden`。`SpaceNotFound` は 404 のときだけで、実物では見ていない)
- 書式は投稿ごとに Chat 構文を指定する (Chat アプリの構成の「マークアップ構文」の既定は、新しいアプリでは Markdown。指定しないと、改行 1 つが空白になり、題の `[文字](URL)` が宛先の見えないリンクになる)。
  Chat 構文でも、題の `*` `_` は書式になり、URL らしい文字はリンクになる (実物の画面で見た。`~` と `` ` `` も書式になる、というのは公開資料の読みで、実測の記録には無い。`Docs/GoogleChat.md` の「制限」)

### メンションの通知 (`.Extras` の `GoogleChatMentionNotifier`。2026-12-22)

- Extras の届け方の口 `IPersonalNotifier` (Extras.Server 0.42.0。公開済み) の実装。手本は Connectors.M365 の `TeamsMentionNotifier` (同じ形: ホストが `MentionApi` の 4 つ目の引数の対応表に並べ、デザインの `MentionNotifiers` の Name で選ぶ)
- 宛先 (`RecipientAddress` = デザインの宛先の項目の値) は Chat の利用者のリソース名 `users/数字` だけ (メールアドレスは使えない。実測)。送り先は `ChatDirect` (DM) だけで、スペースへは送らない
- 本文は、題 (`TopicTextFormat`。`{SenderName}`・`{ModuleName}`・`{RecordId}`・`{FieldName}`) とリンク (`LinkFormat`。必須・https。値は URL のパスの 1 区切りとしてエンコード)。ホストが自分で作る口 (`CreateTopicText`・`CreateLink`) もある
- 題のひな型に入る値は文字として出す (`<` `>` は全角に・制御文字は空白に。表示名に `<users/数字>` や `<URL|文字>` を入れても、メンションやリンクにならない)。`GoogleChatNotifier` は `< >` のある題を断るので、変えずに渡すと、その人のメンションの通知が全部出なくなる
- 投稿の ID (`RequestId`・`MessageId`) は呼ばれるたびに作る (Extras は 1 人につき 1 回だけ呼び、送り直さない。同じ人への 2 回目の通知を、送り直しとして捨てない)
- 例外を投げず `PersonalNotifyResult` で返す。失敗の理由は理由のコードと短い説明だけ (宛先の値・鍵・Google の文言は入れない)。メンション以外の種類 (`Kind`) は送らずに `Failed`
- 設定の誤り (題のひな型が空・リンクのひな型が https の URL にならない) は、作るときに `GoogleWorkspaceException`
- 実物の Google Chat で通した (2026-12-22。利用者 1 人。Example の画面でメンションして保存 → DM に題とリンクの投稿 → リンクで連絡の画面が開く。下の「実物の Google で確かめたこと」)

### 利用者の一覧 (`GoogleChatMembers`。2026-12-22)

- メンションの通知の宛先 (`users/数字`) を、導入する人が調べるための口。`GET v1/spaces` (Chat アプリの入っている DM とスペース) → スペースごとに `GET v1/{space}/members`。読むだけ (スコープは `chat.bot`)
- 返すのは、スペース 1 つにつき 1 件の `GoogleChatMember` (`users/数字`・表示名・スペース・DM か・スペースの表示名)。人 (`type: HUMAN`) で `users/数字` の形のものだけ。メールアドレスは Google が返さない
- 続きのページは、`nextPageToken` が無くなるまでたどる (実物は、空で `nextPageToken` だけのページを返す。件数で止めない)。1,000 ページで終わらなければ例外
- 設定は `GoogleChatSettings` の鍵・`TimeoutSeconds`・`ApiUrl`・`TokenUrl` だけを使う (`AllowedSpaces`・`AllowedLinkOrigins` は見ない。`GoogleChatNotifier` は、リンクのオリジンが無いと作れないので、口を分けた)
- 失敗は `GoogleWorkspaceException` (読むだけなので、結果に包まない)。429・5xx・通信の失敗は、ほかの読み出しと同じにやり直す
- 道具は Example の `Tools/ListChatUsers` (鍵のファイルを引数か環境変数 `GoogleChat__ServiceAccountKeyFile` で渡す。出力はタブ区切りで、利用者ごとに 1 行にまとめる)。パッケージには入らない

## Designer

| 呼ぶもの | 呼ぶ所 | 内容 |
|---|---|---|
| `Initialize(DesignerEnvironment)` | `OnStartup` の `base.OnStartup(e)` より前 | `SpecDocs/*.md` を `SpecDocCatalog` に登録 (ai-refresh が `_specs/GoogleSheets.md` に書き出す) |
| `Setup(DesignerEnvironment)` | `base.OnStartup(e)` の後 | メニュー Tools > Google スプレッドシートのメタ情報を更新・デザインチェックの案内 (メタ情報が無い・接続文字列の誤り) |
| `CreateConnectors(dataSources)` | `IDbAccessorFactory` の実装 | 接続ごとの `new GoogleSheetsConnector(connection, GoogleSheetsMetadataFile.FromProject(プロジェクトのフォルダ))` |

- 接続文字列が誤っているデータソースは `CreateConnectors` が飛ばす (例外にするとプロジェクトを開いた時点でデザイナが止まる)
- プロジェクトを開いていない (`CurrentFileDirectory` の NullReferenceException) ときは、メタ情報のファイルを使わない
- 文言は UI の言語が日本語なら日本語
- `SpecDocs/GoogleSheets.md` には**ライブラリの仕様だけ**を書く (ホストの挙動は書かない)

## Example (`Source/Example`)

- M365 の Example の写しを Google 用に直したもの (Starter の Cookie 認証のホスト・.NET 10 + デザイナ (.NET 8) + デザイン)。動かし方は `Docs/Example.md`
- データソース名は `GoogleSheets`。接続文字列は appsettings に書かず、環境変数 `ConnectionStrings__GoogleSheets` で渡す (`Data/start-example.ps1`。`-Mock` でモック用の使い捨ての鍵を作る)
- 結線: サーバー `LowCodeApp.Server/Infrastructure/DataService.cs` (`GoogleSheetsMetadataFile.FromDeployedDesign`)、デザイナ `App.xaml.cs`・`DbAccessorFactory.cs`
- 保存と読み出しの失敗の文言は `Infrastructure/ExceptionHandlerUtils.cs` (読み出しの失敗は、画面の Id と例外の文言を結ぶ行をログに出す。保存の失敗は、Google が断った `InvalidRequest`・書き込む権限が無い `Forbidden`・キーの重なりと行のずれ `Conflict`・結果不明 `WriteResultUnknown` を文言の先頭に付ける)
- `Design/ServerFiles/googlesheets.GoogleSheets.metadata.json` はモックの初期データから作ったもの (タブの ID 101・102・103。表は名前の順)。SeleniumTest の `ExampleMetadataTest` がモックから取り直したものと同じことを確かめる。デザインを変えたら取り直す
- `Tools/UpdateMetadata` (メタ情報を画面なしで取り直す)・`Tools/ListChatUsers` (Chat の利用者の `users/数字` を一覧にする。2026-12-22)。どちらも `.Server` だけを参照するコンソールのアプリで、slnx には入れていない
- デザイン: 案件 `Project` (Id = ProjectId を手入力・依頼の一覧)・依頼 `Request` (Id = OperationId・案件へのリンク)・案件ごとの依頼の金額 `RequestSummary` (クロス集計)・ユーザー・連絡 `Note` (Id = NoteId・案件へのリンク・本文は Extras の RichTextField)・メンションの候補用のユーザー `Member` (ユーザーの表を見る・書き込めない)
- メンションの通知 (2026-12-22): 連絡の本文でメンションして保存すると、Extras の `MentionApi` → `LowCodeApp.Server/Extras/MentionNotifierTable.cs` (名前 `GoogleChat`) → `GoogleChatMentionNotifier` → Chat の DM。
  設定は appsettings の `GoogleChat` (鍵は環境変数で渡す。鍵が無ければ届け方なし) と `GoogleChatMention` (題とリンクのひな型。既定のリンクは `https://localhost:7137`)。宛先はユーザーの表の列 `chat_user` (`Data/main.sql`。ユーザーの管理の画面の「Chat の利用者」)。
  `start-example.ps1 -Mock` はモックの Chat へ送る設定も作る。`-Https` は https://localhost:7137 で起動する (投稿のリンクから画面を開くとき)。
  接続文字列の `Sheets` に `Notes` を書いていないアプリでも、ほかの画面は動く (連絡の画面だけがエラー)
- Example のデザインのファイル (`Modules/` の JSON と `app.clprj`) は、デザイナ (本体 1.4.1) が保存した形で入れてある (2026-12-22。末尾は `}` で終わり、改行が無い。`app.clprj` の `Versions` は本体 1.4.1.0・Extras 0.40.0.0)。手で書き直すときは、その形 (項目の順・末尾) を変えない (変えると、次にデザイナで開いた人の所で差分が出る)。`designer.settings.json` だけは、末尾が `}` + CR (LF なし) のまま
- `Design/designer.settings.Development.json`・`Design/.ide/` はリポジトリに入れない (`.gitignore`)

## 決めてあること (2026-12-14。理由つき)

- データソース 1 つ = スプレッドシート 1 つ。表名は `Sheets` の別名で、タブは sheetId で選ぶ (タブの名前は利用者が変えるので、名前で結ぶと壊れる)
- 資料 (02) の Profiles / CredentialRef / AllowedOperations は採らない (ほかのコネクターと同じ「接続文字列 1 本」にそろえる。書き込みの可否は `AllowWrite` 1 つ)
- 認証はサービスアカウントだけ。本人 OAuth とドメイン全体の委任は作っていない (本人 OAuth はホストのログインとの結線が要る。委任は権限が強すぎる)
- `TimeZone` は持たない (日時は壁時計の時刻のまま返し、`IsUtcInstant` を立てないので、換算に使う所が無い。書くと知らないキーのエラー)
- 列の型はメタ情報の更新のときに推定し、ファイルに残す (読み出しのたびに推定すると、行によって型が揺れる)。直した型は `KeepType` で残す
- 書き方の誤り・読めない値は例外 (黙って既定値・別の値にしない。違う値で動くより止まる方が直せる)
- MaxRows を超えたら例外 (切り捨てると件数・集計が黙って違う)
- 書き込みは既定で不可 (`AllowWrite=false` ではトークンも読み取りのスコープで取る)
- 更新は `values.update` でなく、書く列だけを書く要求で行う (書かない列・数式を上書きしない。いまの実装は `values:batchUpdateByDataFilter` で、書かない列は `null`)
- 行は一時の目印 (Developer Metadata) で指して書く (行番号で書くと、確かめた後に行が動いたとき別の行に書く)。目印は書くたびに付けて外す (行ごとに常に付けておくと、利用者が画面で足した行・複製した行の扱いと数の上限の問題が出る)
- 書き込みは送り直さない (行の追加・投稿が重なる)。結果不明は例外 / `Unknown` で伝える
- 追加の前にタブを読んでキーの重なりを断る (append は重なりを確かめない)
- 読み出しはグリッドの `effectiveValue` で行う (`values.get` の `UNFORMATTED_VALUE` にはエラーの印が無く、エラーの文字を入力したセルと見分けられないため)
- 時刻の書式の数値は Number (TimeOnly の型をデザインに持ち込まない。必要になったら足す)
- Chat は DM が無ければ失敗にする (共有スペースへ回すと、ほかの人に見える)

## 守ること

- 公開リポジトリ。実物のスプレッドシートの ID・鍵・サービスアカウントのメール・利用者の ID・ホスト名・人名を、コード・テスト・文書・ログ出力に書かない (例は作り物。テストの鍵はテストの中で作る)
- 実物で確かめていないことを「確認済み」と書かない
- 本体・Extras・ほかのコネクターのリポはここから編集しない。本体の口が足りなければ回り込まずに「未対応」にして書き、相談する
- ホストに置くべきもの (Controller・DI の要求) をライブラリに持ち込まない
- 文書 (README・Docs・CLAUDE.md・コメント) は日本語。会社名の表記は Codeer
- コミット・push・ブランチの作成・NuGet の公開はユーザーがする

## 確認済み・未確認・未実装 (2026-12-22 時点)

### 実物の Google で確かめたこと (2026-12-17・18・21・22。会社の Google Workspace の組織の設定での結果)

**検証の環境は、戻したまま残してある** (2026-12-22。メンションの通知の通しのために、Chat の側と Sheets 用のサービス アカウントを戻した。**リリースまで片付けない**、と担当者が決めた: リリースの前に前任者のレビューがあり、1 回で通らない見込みが高いので、直すたびに実物で確かめ直せるようにしておく。それまでは、実測のたびに片付けていた。`Docs/TestEnvironment.md` の 8 章「2026-12-22 に戻したもの」):
鍵 2 つ (コンソールの一覧と、手元の `$HOME\.clb-google-test\keys\`。平文のファイルなので、開かない・表示しない)・有効な Sheets 用のサービス アカウント・Chat アプリ (担当者がインストール済み。構成のインタラクティブ機能と「スペースとグループの会話に参加する」はオン)・テスト用のスペース・Live 用のブック (連絡のタブを足してある) がある。実測の生の記録は残していない。
検証のためにもらった特権管理者の権限も、まだ返していない (返すのはリリースの後、と担当者が決めた)。
Live テストは、検証用のスクリプトの `Set-GoogleTestEnvironment` で環境変数を入れれば、そのまま流せる (片付けた後に流し直すには、サービス アカウントを有効に戻して鍵を作り直す。Chat は、構成・アプリの入れ直し・スペースの作り直しも要る)。

相手は検証用のブックと、利用者 1 人・テスト用のスペースだけ。項目ごとの結果と送った要求は `Docs/TestEnvironment.md` の 6 章「実測の結果」(REQ-01 の番号つき)。
スプレッドシートは、土台の実測 (順 1〜10) では**コネクターのコードを直す所は出なかった** (違っていたのはモックの応答の形)。コピーのブックの実測 (2026-12-18) で、配列数式の列の扱いを 2 か所直した (下の「コピーのブック」の所)。Chat は、コードを 3 か所直した (下の Chat の所)。

- サービスアカウントの鍵 (JWT・RS256) で、読み取り・読み書きのスコープのトークンを取れる
- タブの一覧: `sheetType` は `GRID`。タブの ID が 0 のタブでも `properties.sheetId: 0` が入る (省かれる前提だった。コードは「無ければ 0」で読むので、どちらでも動く)
- グリッド: `startRow`・`startColumn` は 0 のとき無く、1 のとき入る。全部が空の行と途中の空のセルは `{}`、行の末尾の空のセルとタブの末尾の空の行は無い。`numberValue: 0`・`boolValue: false` は入る。
  日付・日時・時刻・通貨は `numberValue`、チェックボックスは `boolValue`。計算の結果が空の数式 (`=""`) は `effectiveValue` が無い
- セルのエラー: `effectiveValue.errorValue` の `type` が `DIVIDE_BY_ZERO`・`N_A`・`REF`・`VALUE`・`NAME`・`NUM`・`ERROR` (`N_A` は `message` が無い)。`LOADING` は見ていない。
  エラーの文字は、入れ方で変わる: 値として貼り付けた `#N/A`・`RAW` で書いたもの・アポストロフィつきは `stringValue`。`USER_ENTERED` で書式なしのセルに入れると、エラーの値 (`type` だけ。`#NULL!` は `NULL_VALUE`)。画面で直に打ったときも同じ: 書式が自動のセルではエラーの値、書式なしテキストのセルでは文字
- 型の推定に使う `numberFormat.type`: `TEXT`・`NUMBER`・`CURRENCY`・`DATE`・`DATE_TIME`・`TIME` (経過時間も `TIME`)。書式が自動のセルとチェックボックスには無い。数式はグリッドで `userEnteredValue.formulaValue`
  - `fields` に書式を入れると、値が無く書式だけのセルも返る。列全体に書式を付けたタブでは、型の推定 (メタ情報の更新) の応答がタブの全部の行になる (値 13 行・1000 行のタブで約 726 KB)
- 更新 (`values:batchUpdateByDataFilter`・`RAW`): `null` の列は書かれない (キー・数式・書式が残る)。`""` は値と数式を消す (書式は残る)。応答は `totalUpdatedCells` と `responses[].updatedRange` (書いたセルだけを数える)
- 目印 (`createDeveloperMetadata`): 応答の `metadataId` は数値、位置は `dimensionRange`。2 行を指すと 400 `INVALID_ARGUMENT`。タブの ID が 0 のタブでは、位置の `sheetId` が無い (`startIndex: 0` は入る)
- 目印の行の読み出し (`values:batchGetByDataFilter`): `range` は `Lab!A5:Z5` の形 (引用符は空白を含む名前などのときだけ。列はタブの幅の最後まで)。`values` は行の末尾の空の列を省く
- 合う目印が無いとき: 書き込みも読み出しも 200 で `spreadsheetId` だけ (エラーにならない)。目印を外す要求は 200 で中身なし。`GET developerMetadata/{id}` は 404 `NOT_FOUND`
- 目印は、行の挿入・上の行の削除・範囲の並べ替え・フィルターの並べ替え・切り取りと貼り付け・行のドラッグで、行と一緒に動く。コピーと貼り付け・タブの複製では複製されない。行を消すと消える・タブを消すと消える。
  別の行を上書きで貼り付けると、目印は動かずその行のキーが変わる (目印の行を読み直してキーを確かめるので `Conflict` になる)。ブックのコピー (ファイル > コピーを作成) には、残っていた目印が同じ `metadataId` で入る
- 追加 (`values:append`・`RAW`・`INSERT_ROWS`): 応答は `tableRange` と `updates` (`updatedRows: 1`。`null` の列は数えず `""` の列は数える)。位置は表のすぐ下で、途中に全部が空の行があれば最初のかたまりのすぐ下 (上書きはしない)。
  `RAW` の文字は文字のまま (`000034`・`=1+1`・`2026-12-14`・`TRUE`)、JSON の数値は数値、`true` は真偽
- Live テスト (`Test/Live/`) の Sheets の 3 件 (表の定義・一覧・追加 → 更新 → 削除) が成功 (2026-12-17。流した後のブックに目印と足した行は残っていない)
- コピーのブック (2026-12-18。API で用意したタブ。項目ごとの結果は `Docs/TestEnvironment.md` の 6 章):
  - 配列数式: 起点のセルだけに `formulaValue` があり、流し込み先は `effectiveValue` だけで `userEnteredValue` が無い (見出しの行に起点を置いた形も同じ)。
    流し込み先に値や `""` を書くと (追加・更新とも)、起点が `#REF!` になって列の値が全部消える。`null` なら壊れず、足した行にも流し込まれる。`""` で上書きしても戻らず、`values:clear` で戻る
  - `RAW` の `""` を書いたセルは、グリッドでは何も無いセルと同じに見えるが、空の文字が入っている (`ISBLANK` は FALSE・`COUNTA` は数える)
  - チェックボックスを付けたセルには `userEnteredValue.boolValue: false` が入る (値があって入力が無いセルにはならない)
  - **コードを直した**: 追加で、読み取り専用の列と値の無い列に `""` でなく `null` を送る・型の推定で、流し込み先の列と見出しのセルが数式の列を読み取り専用にする。
    Live テストの配列数式の表の 1 件 (行を足して消す) と、Sheets の 3 件が成功 (流した後のタブに、エラーのセル・足した行・目印は残っていない)
  - 書式なしで入れた日付は `DATE`、`25%` は `PERCENT` (Number)。ブックのタイムゾーンを変えても、入力した日付・日時の値は変わらない
  - 結合は左上のほかの値が消える (空として読める)。非表示・フィルターで隠れた行も、そのまま返る。タブの名前は引用符を重ねて読める。タブの ID は改名で変わらず、複製・作り直しは新しい ID
  - 足した行は、すぐ上の行の書式・入力規則・チェックボックスを引き継ぐ。列全体の `TEXT` の書式は足した行に付かない (値は文字のまま)。「入力を拒否」のリストに無い値も書かれる
  - 同時の追加 (2 つずつ 10 回) は 20 行とも別の行に入る (応答の `updatedRange` は重なることがあるので、行の位置として使えない)
- 大きいタブ (2026-12-18。コピーのブックに API で作ったタブ。時間は担当者の PC からの目安):
  - 5,000 行 × 20 列のグリッド (コードの形) は、1 回で全部返る (14.3 MB・約 0.9 秒。`values.get` は 1.7 MB・約 0.5 秒)。上限には当たらない
  - 4,999 行 × 6 列の表: 読み出しのグリッドは 4.6 MB・約 0.5 秒。コネクターを通すと、タブを読むのに 0.7〜0.8 秒、一覧・1 件・集計も同じくらい (タブを丸ごと読む時間)。追加 1.1 秒・更新 2.0 秒・削除 2.1 秒。表の定義 (型の推定) は 2.0 秒
  - 値のある行が 5,000 行なら読め、5,001 行で `MaxRows` の例外。`MaxRows=6000` で読める
  - 応答の大きさ: `Accept-Encoding: gzip` で約 1/49 (14.3 MB → 0.29 MB)、`prettyPrint=false` で約 1/3 になる。**コードを直して**、応答を gzip で受け取るようにした (直す前は、整形された JSON を圧縮なしで受け取っていた)。
    直した後も、Live テストの Sheets の 4 件が成功。4,999 行 × 6 列の読み出しの時間は 0.7〜0.8 秒で、この回線では変わらなかった (回線を通る量が減るだけ)
- Example を実物につなぐ (2026-12-18。Live 用のブック。アプリのビルド出力を、一時フォルダの DB と App.zip で起動して、ブラウザーで操作):
  - 一覧 (先頭ゼロ・0 円・日本語・日付)・部分一致の検索・並び・詳細と依頼の一覧・リンク先の値・クロス集計・追加 / 更新 / 削除が、画面で動く。終わった後のブックに、足した行と目印は残っていない
  - メタ情報の更新 (`Tools/UpdateMetadata`) が実物で成功し、列はリポジトリのファイルと同じ。リポジトリのメタ情報のまま (タブの ID は 101・102) でも動く
  - セルのエラーがあると、一覧は 0 件になり、行と列を示す文言が画面に出る (開発時の設定)
  - 依頼のある案件の番号を新規作成の画面に入れて保存すると、コネクターの `Conflict` の文言でなく「不正な入力があります」で止まる (書かれない)。コネクターの問題ではない: その案件の依頼が画面の一覧に出て、本体の入力の検査 (サーバーへ送る前) が止めている。
    依頼の無い案件の番号なら `Conflict` の文言が出ることと、同じ依頼の行がある既存の案件の更新は通ることを、モックにつないだ画面で確かめた (行のどの項目の検査で止まるかは確かめていない)。`Conflict` の文言は SeleniumTest に 1 件足した
- 準備で分かったこと: 組織のブックをサービスアカウントに共有すると「組織に属していません」の警告が出る (そのまま共有できた)。19 桁の整数は、スプレッドシートが文字として入れる
- Chat (2026-12-18。項目ごとの結果は `Docs/TestEnvironment.md` の 4 章と 6 章の順 12):
  - Chat アプリの構成: インタラクティブ機能をオフにすると公開設定ごと消える (オンのときに開いた DM・アプリを入れたスペースへは、オフにした後も投稿できる。オフのままで新しい利用者が DM を開けるかは見ていない)。受け口 (HTTP エンドポイント URL) にどこにもつながらない URL を入れた設定で、利用者がアプリをインストールして DM を開けた。
    公開していないアプリは「新しいチャット」の宛先の欄で探す。受け口が無いと、利用者がアプリに話しかけたときに「応答がありません」と出る
  - `chat.bot` のトークンは、ロールも管理者の承認も無しで取れる。`GET v1/spaces`・`GET v1/{space}/members` で、スペースの名前と利用者の `users/数字` が分かる
  - `findDirectMessage`: DM があれば 200、無ければ 404 `NOT_FOUND` (作り物の ID の値によっては 400)。`users/メールアドレス` では引けない (403 `PERMISSION_DENIED`。サービスアカウントの認証では使えない、という文言。組織のアカウントのアドレスでも、組織の外のアドレスでも同じ)。
    本文の `<users/メールアドレス>` は、Chat 構文 (コネクターの形) ではメンションにならず、文字のまま出る。書式を指定しない (Markdown) ときは、組織のアカウントのアドレスならメンションになる
  - 投稿: 同じ `requestId` は、本文を変えても初めの投稿が返る。別の `requestId` で同じ `messageId` は 400 `INVALID_ARGUMENT` (409 でない)。`client-...` の ID で読める (応答の `name` はサーバーの ID)。無い投稿の GET は 403。`messageId` は 63 文字まで
  - 本文の書式: 指定しなければ Markdown (改行 1 つは空白・記号は書式・`[文字](URL)` はリンク)。`markupSyntax: MARKUP_SYNTAX_CHAT` を付けると送ったまま (メンション `<users/数字>` も効く)
  - 本文は UTF-8 で 32,000 バイトまで通り、32,001 バイトで 400 (文字数でなくバイト数。コードの上限と同じ。メンション `<users/数字>` を付けた本文でも、メンションを含めた 32,000 バイトが境目)。リンクの URL は、`_` `*` `~`・クエリを含んでも全体が 1 つのリンクになる (画面で確かめた)
  - 無いスペースへの投稿は 404 でない: 形の合う ID (実在の ID の 1 文字を替えたもの) は 403 `PERMISSION_DENIED`、形の合わない ID は 400 `INVALID_ARGUMENT`。投稿を読む要求でも同じ。
    アプリを入れていない実在のスペース・アプリを外したスペースも 403 (文言は `This Chat app is not a member of this space.` で、無いスペースのときと違う)
  - 通知: 受け取る人が DM をミュートしていても、自分の通知を止めていても、投稿の応答は同じ 200 (送れたことと通知が出たことは、応答から見分けられない)。
    ブラウザーの Chat では、DM をミュートした人には通知が出ず、名前が斜体になるだけ。通知を一時的に止めた人には、通知は出ないが未読の印が付く
  - **コードを直した**: 投稿に `markupSyntax` を付ける・400 で断られたときに投稿を読んで確かめる・その読む要求も 400 で断られたら「投稿は無い」とする (形の合わないスペースの ID で `Unknown` になっていた)。Live テストの Chat の 2 件が成功
- 2 回目の実測 (2026-12-21。環境を戻して、`Docs/Details/Req01Status.md` の残りを見た。項目ごとの結果は `Docs/TestEnvironment.md` の 6 章「2 回目の実測」。コードは直していない):
  - 読むだけのスコープのトークン: グリッドは通る。`values:batchGetByDataFilter`・`developerMetadata:search`・`GET developerMetadata/{id}` は 403 (`ACCESS_TOKEN_SCOPE_INSUFFICIENT`)。**モックが通していたので直した**
  - 閲覧者で共有したブック: 読めるが、書き込みの 5 つの形はどれも 403 `PERMISSION_DENIED` (`Forbidden`)
  - 保護したタブでも、目印を付ける要求と外す要求は通る。コネクターの更新・削除が保護で断られた後に、目印は残らない (2026-12-22 に実測。目印の上限には近づかない)
  - `OVERWRITE` の追記 (2026-12-22 に実測。コードは使わない): 行を挿し込まず、表の下の空の行に書く。1 行ずつなら既存の内容は上書きされなかったが、2 行まとめての追記では、空の行の下の内容を上書きした (応答は 200 のまま)
  - 数値の JSON (2026-12-22 に実測): 大きい値・小さい値は指数表記 (`1e+20`・`1.5e-10`)。数式に書いた 15 桁を超える数は 15 桁に切られる。計算の結果は 17 桁まで返る (`=0.1+0.2` → `0.30000000000000004`)。
    **コードを直した**: 読み出しで、有効桁 15 桁に丸める (`=0.1+0.2` → `0.3`、`=1/3` → `0.333333333333333`、`=2^53` → `9007199254740990`。実物のタブで確かめた)。decimal に入らない大きさ (`1e+300`) は `InvalidRequest` (文言は「数値でない」)、`1e-30` は 0 になる (この 2 つは直していない。決めていない所)
  - 保護: 「警告を表示」とサービスアカウントを入れた保護は書ける。入っていない保護は **400** (`You are trying to edit a protected cell or object…`)。列を保護したタブは、行の追加と削除も 400 (`OVERWRITE` の追記なら、保護した列が `null` のとき通る)。見出しの行だけの保護は全部通る。入力規則の「警告を表示」は書ける
  - 目印: 同じプロジェクトの別のサービスアカウントから見える。1 つのタブに 30,000 文字まで (2026-12-22 に測り直した: コードの形 (50 文字) なら 600 個。この回は値が 4 文字長い形で測り、555 個。上限はタブごとで、行ごとの小さい上限は無い。ブックに 113 タブ・66,755 個を付けても、ブックごとの上限には当たらず、読み書きの時間も変わらない。5,000 個を 1 回の要求で付けられる)。キーで指すと全部消える・`metadataId` で 1 つだけ消せる。作った日時の項目は無い。画面に見る・消す手段は無い
  - 行数を使い切ったタブへの追記は、タブが伸びて入る。行番号で書く 2 段は、間に行が挿入されると別の行に書く (目印で指す形は正しい行に書く)
  - トークンの口: `kid` は付けても、合わない値でも通る。`iat` は 5 分先まで・`exp` は 65 分先まで (過ぎた `exp` は 5 分前まで) が通る (**サーバーの時計が 5 分より進むとトークンを取れない**。遅れは 65 分ほどまで通る)
  - Sheets API を無効にしたプロジェクト: すぐ 403 `PERMISSION_DENIED` (`reason` は `SERVICE_DISABLED`)。文言に、有効にする画面の URL とプロジェクトの番号が入る (コネクターの例外の文言にもそのまま出る)。トークンは取れる
  - 共有ドライブのブック (ファイルの共有でサービスアカウントを編集者に): マイドライブのブックと同じに動く
  - 配列数式: `QUERY`・`FILTER`・`SORT`・`UNIQUE`・`SEQUENCE`・`MAP`・`IMPORTRANGE`・配列リテラルも、`ARRAYFORMULA` と同じ形 (流し込み先に入力が無い・書くと起点が `#REF!`・`values:clear` で戻る)。ピボット テーブルの出力は、見出しも含めて入力が無い (キーを書かない表としては読める)
  - 画面で打った 16〜18 桁の整数は文字として入る (小数は 15 桁の数値)。空白だけのセルは空白の文字。指数の書式は `SCIENTIFIC`。日時はミリ秒まで読める
  - コネクターを通した例外: 存在しないブックは `NotFound`、共有していない・閲覧者の書き込み・API の無効は `Forbidden`、保護・目印の上限は `InvalidRequest` (この回の結果。保護は、2026-12-22 に `Forbidden` へ直し、同じ日に実物で見た)。文言にブックの ID・ホスト名は入らない (API の無効のときの Google の案内の URL を除く)
  - この回の 180 件ほどの応答に、3xx は 1 件も無い (6 章の 59。429・5xx も出なかった、というのは実測したセッションの記述で、数の記録は 3xx だけ)。`Live/` の 6 件が、gzip の直しの後に実物で成功
  - Chat: インタラクティブ機能をオフにしたままでは、新しい利用者はアプリを見つけられない (オンに戻すと入れ直せ、DM は前と同じスペース)。アプリを入れていない実在の利用者との DM は 404 (居ない利用者と同じ)。
    メンバーでない利用者へのメンションも 200 で投稿され、画面の見え方もメンバーのときと同じだが、その人には通知が届かない (足されもしない)。同じ `requestId` は 53 分後も初めの投稿が返る。ミュートした DM・スペースは、スマートフォンの Gmail アプリ・Chat アプリでも通知が出ない。
    管理コンソールの URL の利用者の ID (英数字) は `users/` に使えない (400)
- メンションの通知の通し (2026-12-22。本体 1.4.1・Extras.Server 0.42.0。Chat の側と Sheets 用のサービス アカウントを戻して通した。`Docs/TestEnvironment.md` の 6 章「メンションの通知の通し」。コードは直していない):
  - Example (ビルド出力を、一時フォルダの DB と App.zip で `https://localhost:7137` に起動。メタ情報はリポジトリのファイルのまま) を、Live 用のブックと実物の Chat につないだ。Live 用のブックに、連絡のタブ (見出しだけ) を足した
  - 連絡の本文で `@` を打つと候補が出て、メンションして保存すると、その人と Chat アプリの DM に投稿が 1 つ出る (1 行目が題「管理者 さんが、連絡であなたをメンションしました」、2 行目が連絡の画面の URL で、全体が 1 つのリンク)。リンクを押すと、その連絡の画面が開く
  - 送った人の表示名が `*星* _線_ <users/1>` のとき、題は「**星** *線* ＜users/1＞ さんが…」と出る (`*` `_` は書式になる。`<` `>` は全角の文字で出て、メンションにもリンクにもならない)
  - 一緒にメンションした DM の無い人 (作り物の `users/数字`) は、サーバーのログに `DirectMessageNotFound` の行が出るだけで、保存と、DM のある人への投稿は止まらない
  - 連絡のタブ (見出しだけ・書式なし) への追加は、見出しのすぐ下に入る。`ProjectId` は `000031` の文字のまま、本文は HTML の文字で入る。終わった後に目印は残っていない
  - 本体 1.4.1 で、`Live/` の Sheets の 3 件と配列数式の表の 1 件が成功。テスト用のスペースを作り直した後、Chat の 2 件も成功 (`Live/` の 6 件が全部 1.4.1 で通った)。Example の案件の一覧も、実物のブックから読めた
  - Chat アプリの構成の「スペースとグループの会話に参加する」は、インタラクティブ機能をオフにしてオンに戻すと、オフに戻っている。オフのままでは、スペースの入力欄の `@` の候補にアプリが出ず、スペースに足せない (DM は開ける。オンにすると候補に出た)
  - 相手は担当者 1 人。ほかの実在の利用者への通知・スマートフォンでの見え方は見ていない
- 手順書のとおりの通し (2026-12-22。`Docs/Example.md` の 2〜6 を、書いてあるとおりに。`Docs/TestEnvironment.md` の 6 章「手順書のとおりの通し」。コードは直していない):
  - デザイナの設定を作る → デザイナの `sql` で DB を作る → デザイナのメニューでメタ情報を更新 → デプロイ → `start-example.ps1 -Https` で、止まる所が無かった (デザイナの画面の操作は担当者。画面の文言は Claude Code は見ていない)
  - メニューのメタ情報の更新で取り直したファイルは、キーと列がリポジトリのファイルと同じで、変わるのはタブの ID だけ (実物の ID が入るので、確かめた後に戻した)
  - 起動したアプリで、案件・依頼・クロス集計が実物のブックから出て、連絡の本文でメンションして保存すると、実物のタブに行が入り、担当者の DM に投稿が出て、リンクで連絡の画面が開く
  - デザイナで開いてデプロイすると、デザインのファイル (`Modules/` の 6 つの JSON と `app.clprj`) が書き直された (末尾の改行・項目の順・`app.clprj` の `Versions` が本体 1.4.1.0・Extras 0.40.0.0 に)。書き直された形のままリポジトリに入れた (`.Test` 218 件・SeleniumTest 17 件・DesignerTest 5 件が通る)
- 保護と目印の上限の直し (2026-12-22。同じ日に直した 2 つを、コネクターを通して実物で流した。相手は、REQ-01 用のブック (ゴミ箱の中) に残っていた保護したタブと、API で足したタブ。`Docs/TestEnvironment.md` の 6 章「保護と目印の上限の直しを実物で」。コードは直していない):
  - 列を保護したタブ: 保護した列の更新・行の追加・行の削除が `Forbidden` (HTTP 400。Google の文言の後に、保護の編集者にサービス アカウントを足す案内)。保護していない列の更新は通る。シートの全体を保護したタブは、更新・追加・削除とも `Forbidden`。どれも何も書かれず、目印は残らない
  - 目印が 600 個のタブ: 更新と削除は、掃除を案内する文言の `InvalidRequest` (何も書かれない)。追加は通る。`Docs/GoogleSheets.md` に書いてある掃除の要求で 600 個が消え、その後の更新と削除は通る
- 利用者の一覧 (2026-12-22。`GoogleChatMembers` と `Tools/ListChatUsers`。相手は、担当者との DM と、担当者だけがメンバーのテスト用のスペース。`Docs/TestEnvironment.md` の 6 章「利用者の ID を一覧にする道具」。実測の後に直した所は無い):
  - `GET v1/spaces` は DM (`spaceType: DIRECT_MESSAGE`) とスペース (`spaceType: SPACE`・`displayName`) を返し、`GET v1/{space}/members` は人のメンバーを `member.name: users/数字`・`displayName`・`type: HUMAN` で返す (Chat アプリ自身は出ない。メールアドレスの項目は無い)
  - `pageSize=1` でたどると、スペースの一覧は「1 つ + `nextPageToken`」と「空で `nextPageToken` だけ」のページが交互に返る (件数で終わりを決められない)。メンバーの一覧は「1 人 + `nextPageToken`」→ 空
  - 道具は、見出しと 1 行 (検証用のスクリプトの `ChatUser` と同じ `users/数字`・DM あり) を出した
  - **Chat アプリの身元は、サービス アカウントでなくプロジェクト**: 同じプロジェクトの Sheets 用のサービス アカウントの鍵でも、同じ一覧が出て、DM を引けて、スペースに投稿できる (`sender.type: BOT`)。
    同じ `requestId`・`messageId` を Chat 用の鍵で送ると、初めの投稿が返る (同じアプリとして扱われる)。`Live/` の Chat の 2 件も、Sheets 用の鍵で通る。別のプロジェクトの鍵が Chat アプリになれないことは、見ていない

- 保存の途中で行を動かす (2026-12-22。本物のコネクターの更新と削除の途中に、行を動かす `batchUpdate` を割り込ませた。相手は、REQ-01 用のブックに API で足したタブ。`Docs/TestEnvironment.md` の 6 章「保存の途中で行を動かす」。コードは直していない):
  - 更新: 目印を付ける前に上へ行が挿入されると `Conflict` で何も書かない。目印を付けた後は、上への挿入・その行の移動・並べ替えがあっても、目印の行に書く。その行が消されると `IsUpdated=false`。確かめた後にキーを書き換えられた行には、そのまま書く
  - 削除 (直す前の動き): 目印を付ける前のずれは `Conflict`。位置を読んだ後に、上への挿入・その行の移動・並べ替えがあると、別の行を消して `WriteResultUnknown` で伝える (頼んだ行は残る)
  - **位置を読んだ後に、ほかの人が同じ行を消すと、すぐ下の行を消して、成功として返っていた** (気づけなかった。同じ日に直した。下の「削除の直し」)
  - どの形でも、終わった後に目印は残らない。続けて送る 2 つの要求の間は 0.2〜0.4 秒
- 429 (2026-12-22。上の実測を間を空けずに流して、初めて出た。`Docs/TestEnvironment.md` の 6 章「429」。この回は、コードは直していない。同じ日に直した。下の「割り当ての直し」):
  - Sheets API の割り当ては、サービス アカウントごとに、読み出し・書き込みとも 1 分に 60 回。超えると 429 `RESOURCE_EXHAUSTED` (`error.details` の `reason` は `RATE_LIMIT_EXCEEDED`。文言に、割り当ての名前とプロジェクトの番号が入る)。**`Retry-After` は無い**
  - コネクターは、4 回送って (8.5 秒)、`ServiceUnavailable` にする。書き込みは、目印を付ける要求で止まり、何も書かれず目印も残らない
- 削除の直し (2026-12-22。上の「保存の途中で行を動かす」で見つけた形を直し、同じやり方で実物に流した。`Docs/TestEnvironment.md` の 6 章「削除の直しを実物で」):
  - 目印は、`developerMetadataLookup` の `metadataId` + `metadataLocation` + `EXACT_LOCATION` で、ID と位置の両方で指せる。いまある目印と同じ `metadataId` の `createDeveloperMetadata` は 400 (`… already exists.`)。
    1 つの `batchUpdate` は、どれかの要求が断られると、前の要求も行われない。合う目印の無い `updateDeveloperMetadata` は 200 (歯止めに使えない)
  - 位置を読んだ後に、上への挿入・その行の移動・並べ替えがあると、**何も消さずに `Conflict`** (やり直すと消せる)
  - 位置を読んだ後に、ほかの人が同じ行を消すと、すぐ下の行を消すのは防げないが、**`WriteResultUnknown` で伝える**
  - 保護したタブの削除は、前と同じ `Forbidden`。どの形でも、終わった後に目印は残らない。成功のときの要求は 1 つ減った (消した後の目印の GET が無い)
- 割り当ての直し (2026-12-22。割り当ての戻り方を測ってから、やり直しの間隔と文言を直し、実物で流した。`Docs/TestEnvironment.md` の 6 章「割り当ての戻り方と、やり直しの直しを実物で」):
  - 「1 分に 60 回」は、きっちりした数ではない (初めの 1 分に 106 回通った回がある。断られている間も、ところどころ通る)。断られ始めてから通るまでは、15〜30 秒ほど。`window_start_time` の 60 秒後を過ぎても断られる (応答から、明ける時刻は決められない)
  - 429 の `error.details` の `ErrorInfo` の `metadata` に、`quota_unit` (`1/min/{project}/{user}`)・`quota_limit_value` (`60`)・`window_start_time` などが入る
  - 直したコネクター: 読み出しの割り当てに当てた直後の読み出しは、3 回目 (14.7 秒) で通る。書き込みの割り当てに当てた直後の更新は、目印を付ける要求が 4 回目 (30.6 秒後) で通って成功 (頼んだ行だけが書き換わり、目印は残らない)
  - 4 回とも断られたときの文言は、実物では出ていない (偽物の HTTP とモックで確かめた)
- パッケージを参照するホストを実物に (2026-12-22。削除の直しの後のソースで 3 つのパッケージ (0.1.0) を作り直し、Example の写しをパッケージ参照に替えたホスト (リポジトリの外) を、Live 用のブックと実物の Chat につないだ。`Docs/TestEnvironment.md` の 6 章「パッケージを参照するホストを実物に」。コードは直していない):
  - ホストのビルド出力のコネクターの DLL は、パッケージのものと同じ (バイト単位)。道具 `Tools/UpdateMetadata` で取り直したメタ情報は、タブの ID のほかはリポジトリのファイルと同じ。`Tools/ListChatUsers` は、検証用の利用者の行を出した
  - Web アプリの画面で、案件の一覧・クロス集計・リンクの検索の一覧が実物のブックから出て、案件の追加 → 更新 → 削除と、連絡の追加 (メンションつき) → 削除が、実物のタブに反映された。終わった後のブックに、足した行と目印は残っていない
  - メンションつきの連絡の保存で、担当者の DM に投稿が出た (担当者が画面で見た。投稿のリンクを開くことは、この回は見ていない)。サーバーのログに、届け方の失敗の行は無い
  - つないだのは、`.Server` と `.Extras` のパッケージ (Web アプリと道具)。`.Designer` のパッケージ (デザイナ) は、実物にはつないでいない (モック相手の DesignerTest だけ)

- エラーの応答の形 (2026-12-18。`Docs/TestEnvironment.md` の 6 章の順 11。前提どおりで、コードもモックも直していない):
  - Sheets API: 存在しない ID は 404 `NOT_FOUND`、共有していないサービスアカウントは 403 `PERMISSION_DENIED`、範囲の誤り・無いタブは 400 `INVALID_ARGUMENT` (文言にタブの名前と範囲が入る。ブックの ID は入らない)、
    壊れたトークンは 401 `UNAUTHENTICATED`、読み取りのトークンでの書き込みは 403 (`Request had insufficient authentication scopes.`)。どれも `error.code`・`error.message`・`error.status` の形
  - トークンの口: 成功は `access_token`・`expires_in: 3599`・`token_type`。別の鍵の署名・居ないサービスアカウント・`exp` が長すぎる・`iat` が未来 (10 分) は 400 `invalid_grant` と `error_description`。`iat` が 10 分過去は通る (**サーバーの時計が進んでいるとトークンを取れない**)
  - スコープの綴りを誤った JWT はエラーにならず、200 で `id_token` だけが返る (`access_token` が無い。コードはスコープを自分で決めるので起きない。起きても `Authentication` の例外)
- 片付けのときに見たこと (2026-12-18・21。`Docs/TestEnvironment.md` の 6 章「片付けのときに見たこと」。どれもコードは直していない):
  - サービス アカウントのトークンは取り消せない (取り消しの要求は 400 `invalid_token` で、トークンは使えるまま)。サービス アカウントを無効にすると、期限の内のトークンもすぐ 401 になる (`error.details` の `reason` は `ACCOUNT_STATE_INVALID`)
  - 期限の切れたトークンは 401 `UNAUTHENTICATED` (`reason` は `ACCESS_TOKEN_EXPIRED`。壊れたトークンと同じ 401 なので、コードは取り直す)
  - 消した鍵でのトークンの要求は 400 `invalid_grant` (`Invalid JWT Signature.`。誤った鍵と同じ)、無効にしたサービス アカウントは 400 `invalid_grant` (`Invalid grant: account not found`。居ないサービス アカウントと同じ)
  - **ゴミ箱に入れたブックは、ゴミ箱を空にするまで、読めるし書ける** (200)。ブックをゴミ箱に入れただけでは、コネクターは止まらない
  - 無効にしたサービス アカウントの 401 の `error.details` には、サービス アカウントのメールアドレスが入る。コードが文言に使うのは `error.message` と `error.status` だけなので、文言には出ない
  - Chat: アプリを外した後の `findDirectMessage` は 404 (DM が無いときと同じ)、消したスペースは 403 (無いスペースと同じ)

### モックと偽物の HTTP で確かめたこと

- 接続文字列の読み取りと誤り、鍵 (PEM・JSON の鍵) と文言に鍵が出ないこと
- JWT の形と署名 (テストで作った鍵の公開鍵で検証)、トークンの持ち回りと期限前の取り直し、401 の取り直し、429 の `Retry-After`、1 分ごとの割り当ての 429 (4・8・16 秒で送り直すこと・4 回で案内つきの `ServiceUnavailable`・書き込みは「処理されていない」・1 分ごとでない割り当てはふつうの間隔・`Retry-After` があればそれを待つこと。コネクターを通しても、更新が何も書かず目印も残さないこと)、読み出しの 5xx・通信の失敗のやり直し、書き込みの 5xx・応答なしを送り直さないこと、リダイレクトに従わないこと、展開できない gzip の応答 (読み出しは 4 回送って `ServiceUnavailable`、書き込みは 1 回で `WriteResultUnknown`)
- 型の推定 (数値・日付・日時・真偽・混在・空・書式だけのセルが続くタブ)・見出しの誤り・見出しのセルがエラーのときの文言 (2026-12-21 に直した。見出しの最後のセルがエラーのときに列が黙って落ちる所も、同じ日に直した。2026-12-22 に、実物でも同じ文言になることを見た)・キーの列の誤り・メタ情報のファイル (書き出し・KeepType・読めないファイル・表が無い)
- 本体の `ModuleDataIO` を通して: 一覧 (先頭ゼロ・0 円・日本語・日付)、条件 (一致・大小・部分一致・空・and / or・否定)、並び・2 ページ目・総件数、Id での 1 件、リンクの結合とリンク越しの条件・並び、一覧の項目での条件 (exists)、集計 (合計 23,000・U01 かつ進行中 2 件・軸)
- 追加 (RAW・INSERT_ROWS・シリアル値・途中に空の行があるタブ)・GUID の採番・キーの重なり・更新 (書く列だけ・書式が残る)・削除・タブの ID が 0 のタブ・AllowWrite=false・キーの無い表・数式の列・行のずれの検出・倍精度で表せない数
- 数値の読み出し: 計算の結果の端数を 15 桁に丸めること (丸めた値で一致の条件に合う)・指数表記の値・decimal に入らない大きさの値は読めないこと (実物の JSON の字面で)
- 保護された列 (モックの `protectedColumns`): 保護した列への更新・列を保護したタブへの追加と削除が `Forbidden` で、何も書かず目印も残さないこと・保護していない列の更新は通ること・ほかの 400 は `InvalidRequest` のままなこと。目印がいっぱい (600 個) のタブの更新と削除が、掃除を案内する文言になること (追加は通る)。この 2 つの直しは、同じ日に実物でも流した (上の「実物の Google で確かめたこと」の「保護と目印の上限の直し」)
- 配列数式: 流し込み先の列と見出しのセルが数式の列を読み取り専用と推定すること・その列がある表に行を足しても配列数式が壊れないこと (モックは、流し込み先に値や `""` を書くと起点を `#REF!` にする)・値の無い列に `""` を送らないこと
- キーの重複 / 空・見出しの変更・MaxRows 超え・セルのエラー・型に合わない値の例外、タブの名前を変えても読めること、途中の空行
- Chat: DM・DM なし・スペース (許可 / 不許可)・宛先 / リンク / 題 / messageId の誤り・大きすぎる本文・429・応答なしからの確かめ (Sent / Unknown)・送り直しで重ならないこと・書式の指定・400 で断られたときの確かめ (Sent / Failed / Unknown)・無いスペース (Forbidden)・形の合わないスペースの ID (Rejected)・投稿が 409 のときの確かめ (Sent / Unknown)・投稿が 404 (SpaceNotFound)・DM を引く要求が 400 (Rejected)
- Chat の利用者の一覧: DM とスペースのメンバーを並べること (DM が先)・リンクのオリジンの無い設定で作れること・空のページに続きがあっても最後までたどること・429 のやり直し・断られたときの例外の種類・アプリと形の合わないメンバー / スペースを入れないこと・続きのトークンのエンコード・終わらない続きを 1,000 ページで止めること。道具 (`Tools/ListChatUsers`) は、単独で動かしたモックを相手に手で 1 回流した (3 人・鍵が無いとき・無いファイルのとき)
- 行の目印: 目印を付ける前・確かめた後の行の挿入・並べ替え・削除 (モックの目印は行と一緒に動く。実物でも同じだった)。削除は、位置を読んだ後に行が動いていれば何も消さないこと・ほかの人が同じ行を消していたら別の行を消したと伝えること・ほかの理由で断られたらその理由のまま伝えること
- セルのエラー (`errorValue`) とエラーの文字を入力したセルの区別
- モックの応答の形が実測と同じこと (`MockShapeTest`。トークンの応答・別の鍵の署名・存在しないブック・範囲の誤りと無いタブ・壊れたトークン・読むだけのトークンでの書き込みと目印の読み出しも)
- Designer: Example のデザイナで、メタ情報が無いときの案内・あるときは案内なし・接続文字列の誤り (開ける・案内・更新のエラー)・メニューの更新がモック相手に成功すること (DesignerTest)
- Example: モックにつないで、一覧 (先頭ゼロ・0 円・日本語)・検索・並び・詳細・追加 / 更新 / 削除がモックに反映されること・AllowWrite=false・5xx の文言・キーの重なりの文言・行のずれの文言・保護された列の文言 (SeleniumTest)。起動のスクリプト (`-Mock`) で一覧と集計を画面で
- Example の本番の設定 (`Production`) での文言 (2026-12-22。発行した出力をモックにつないで、画面で 1 回見た。SeleniumTest には入れていない: テストはビルド出力を起動し、ビルド出力は本番の環境では画面のファイルを返さない):
  読み出しの失敗は「サーバーでエラーが発生しました。(Id: …)」だけ・書き込みの 503 は結果不明の文言 + Id・403 / 400 / キーの重なりは、それぞれの文言 +「サーバーでエラーが発生しました。(Id: …)」。Google の文言は画面に出ず、ログに出る。
  画面の Id でログの行を引ける: 保存の失敗は「Submit failed. TraceIdentifier=…」、読み出しの失敗は「Request failed. TraceIdentifier=… 例外の型: 文言」の行。
  読み出しの失敗の行は、この確かめで無いと分かって足した (`ExceptionHandlerUtils.UseExceptionHandlerSendToFront`。足す前は、ASP.NET Core の例外の行だけで、既定のログの設定では Id が付かなかった)。足した後に、本番の設定で画面の Id とログの行が合うことを見た。SeleniumTest (`MentionTest` の 3 つ目) が、その行が出ることを開発の設定で確かめる。
  **Starter のホストの写しなので、ほかのコネクターの Example には同じ直しは入っていない**
- メンションの通知 (2026-12-22。本体 1.4.1・Extras.Server 0.42.0。実物の Chat で通した分は、上の「実物の Google で確かめたこと」):
  - 届け方 (`GoogleChatMentionNotifierTest`): DM への投稿の形 (題とリンク・Chat 構文・投稿の ID)・呼ぶたびに別の投稿・既定の題・送った人の名前が空・題に入る値が記法にならないこと・リンクのエンコード・ホストが作る題とリンク・作る処理の失敗・DM の無い人 / 宛先がリソース名でない / 許可していないオリジン (送らずに Failed)・メンション以外の種類・応答が届かなくても投稿があれば Sent・結果の写し方・設定の誤り
  - Example の画面からの通し (SeleniumTest の `MentionTest`): ユーザーの管理の画面で「Chat の利用者」を入れた人を作る → 連絡の本文で `@` を打って選ぶ → 保存 → モックの Chat の DM に、題とリンク (appsettings の既定のまま) の投稿が 1 つ入る・本文の HTML がタブのセルに文字のまま入る。
    DM の無い人・宛先が空の人と一緒にメンションしても、保存は成功して DM のある人には届き、DM の無い人の理由がサーバーのログに出る。接続文字列に連絡のタブが無く Chat の設定も無いアプリでも、案件と依頼の画面は動く
  - Example のデザイン (連絡・候補用のユーザー・ユーザーの管理) を、デザイナの `designcheck` (モックと一時の SQLite) に掛けて指摘 0 件 (手で 1 回流した。DesignerTest には入れていない)
- 本体を 1.4.1 に上げた後 (2026-12-22): `.Test` 218 件・SeleniumTest 17 件・DesignerTest 5 件が通る (相手はモック。Live の 6 件も、同じ日に 1.4.1 で実物に流して成功)
- NuGet パッケージとして別のホストに入れたときの動き (2026-12-22。手順は `Docs/TODO.md` の 2 の 3): 3 つのパッケージ (0.1.0) を Release で作り、中身 (DLL・README・LICENSE) と依存の版が想定どおりなことを見た。
  Example の写しを、プロジェクト参照でなくパッケージ参照に替えたホスト (リポジトリの外。パッケージは手元のフォルダから) がビルドでき、そのホストを相手に SeleniumTest 17 件・DesignerTest 5 件が通った (環境変数 `GoogleWorkspaceTest__ExampleDirectory` でホストを差し替える。無いフォルダを指すとすぐ失敗することで、差し替えが効いていることを見た)。
  そのホストのデザイナの `ai-refresh` が、`_specs/GoogleSheets.md` をリポジトリのファイルと同じ内容で書き出した (`SpecDocs` の埋め込みと登録)。利用者の NuGet のキャッシュには、公開前のパッケージを入れていない

### 未確認 (実物の Google で見ていない。`Docs/TODO.md` の 1・項目ごとの一覧は `Docs/Details/Req01Status.md`)

**REQ-01 の 73 項目のうち、実測したのは 40 項目** (2026-12-22 の実測の後。初めのレビューの時点では 26)。小問の一部が残るのが 16 項目、公開資料で決着として実測していないのが 10 項目、「行わない」「出たときに控える」が 2 項目、結果の記載が無いのが 5 項目 (7・8・18・43・58。コードが使わない形か、起こせないもの。18 は、グリッドの読み出しにも当たる話だが、確かめようが無い)。
下の一覧は、そのうち製品に効くものと、REQ-01 の外のもの。コードが使わない形 (`values.get`・`USER_ENTERED`・自前の JWT など) は `Docs/Details/Req01Status.md` にだけ書いてある。

- **5xx の本文と `Retry-After`** (57。起こせない。実測の応答には 1 回も出ていない)・Chat の 429 (54)・書き込みが 5xx で終わったときに書けていることがあるか (58)。Sheets の 429 (56) は、2026-12-22 に見た
- 組織のポリシーでの拒否・組織の外への共有を禁じている組織 (44 の `E44b`・45 の `E45a`。会社の組織の設定を変えないと作れない)・サービス アカウントを共有ドライブのメンバーにする形
- `users/数字` が Directory API の `id` と同じ値か (48。会社の組織では確かめられなかった: 管理コンソールの URL の ID は別物で、Directory API を試す画面は組織でブロックされている)
- `requestId` が効く期間 (49。53 分後までは初めの投稿が返る)・セルのエラーの `LOADING` (62。`IMPORTRANGE` を書き換えた直後に読んでも出なかった)・別のプロジェクトのサービス アカウントから目印が見えるか (34)
- Chat の残り: 別の組織の利用者への `findDirectMessage`、表示名の長い利用者へのメンションつきの本文の大きさの境目、429、スマートフォンで自分の通知を止めたとき (「通知を一時的にミュート」) の出方
- `HttpRequestError` による「つながる前の失敗」の分類 (共有を外したブックは外した直後から 403、完全に削除したブックは 404 になることは、2 回目の片付けで見た)
- 書く列が 1 つも無い更新の応答 (コネクターは送らない)
- メンションの通知の残り: 担当者のほかの実在の利用者への通知・スマートフォンの Chat アプリでの見え方とリンク・429
- 利用者の一覧の残り: 2 人以上の一覧・アプリをインストールしていないスペースのメンバーが出るか (モックは出す)・組織の外の利用者・スペースが多いときの続きのページ。別のプロジェクトのサービス アカウントの鍵が、Chat アプリになれないこと
- 割り当ての残り: 4 回とも断られたときの文言 (実物では、待っている間に通った)・`values:batchGetByDataFilter` がどちらの割り当てに数えられるか・プロジェクトごとの割り当てと 1 分ごとでない割り当ての 429 の形・割り当てを引き上げたプロジェクト
- 保存の途中の行の移動の残り: 画面の手の操作で、同じ間に当てること (API の要求を割り込ませて確かめた。画面の操作で目印が行と一緒に動くことは、別に見ている)・Example の画面に出る文言 (モックでは確かめてある)
- 会社の組織の設定と違う組織 (組織の外との共有を止めている・鍵の作成を止めている) での動き
- NuGet パッケージの残り: パッケージ参照のデザイナを実物の Google につなぐこと (Web アプリと道具は、2026-12-22 につないだ)・NuGet のサーバーから取ったパッケージ (手元のフォルダから入れて確かめた)
- 実測の根拠が弱い所 (1 回目の生の記録は消してある・コピーのブックの項目は画面でなく API で用意したタブ・同時の追加は 2 つずつ 10 回) と、モックと実物の違いの残りは `Docs/Details/Req01Status.md`。
- **実測で分かったが、コードを直すかを決めていない所** (`Docs/Details/Req01Status.md` の「2 回目の実測で出た、決めていないこと」): 列を保護したタブへの追加を `OVERWRITE` で送るか・
  Sheets API が無効のときの文言 (プロジェクトの番号が入る)・decimal に入らない大きさの数値の文言 (数値なのに「数値でない」と言う。小さすぎる値は 0 になる)・見出しのセルが数式の列を列ごと読み取り専用にする動き (わざと変えていない。2 回目の実測で、`ARRAYFORMULA` のほかの 8 つの形でも流し込み先に入力が無いことを見た)

### 未実装

- 本人 OAuth (ログインした本人の権限で読み書き): 作っていない。ホストのログインとトークンの受け渡しが要る
- ドメイン全体の委任: 作っていない (権限が強すぎるので、要望が出るまで作らない)
- Google Drive (ファイルの添付): 作っていない。作るなら、Connectors.NetSuite の `NetSuiteAttachmentsField` と同じ形にできる (2026-12-21 に NetSuite のソースを読んだ見立て。本体の `IDataSourceConnector` にファイルの口は無いので、ファイルを列の値 (JSON) としてふつうの読み書きに乗せる):
  画面のフィールドを入れる 3 つ目のパッケージ (Razor クラスライブラリ)・`.Server` に Drive API の呼び出しと列の値の解釈・ホスト (Example) にダウンロードの Controller。要る型は本体 1.3.76 にもある。
  スプレッドシートには行にファイルを付ける機能が無いので、実際の列にファイルの ID を書いて結び付ける。**先に実物で確かめること**: サービス アカウントがファイルを置ける場所 (自分のドライブの容量を持たない、という理解。その場合は共有ドライブが要り、プランによっては使えない)・要るスコープ・セルに書いたリンクの見え方。
  特権管理者でなければできない検証は無い見込み (管理者が関わるのは、共有ドライブの作成や、組織の外のメンバーの追加を組織で止めているとき)。どれも資料・実物で確かめていない。`Docs/TODO.md` の 4
- Google Calendar: 作っていない
- Gmail: 作っていない
- NuGet の公開: していない (`Docs/TODO.md` の 2)
- 読み出しを BigQuery に任せる設定 (大きい表向け。書き込みは Sheets API のまま): 作っていない (`Docs/TODO.md` の 3)
