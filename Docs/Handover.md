# 引き継ぎ

このリポジトリを引き継ぐ人が最初に読む文書です (2026-12-18 時点)。

## これは何か

Elaphos (Codeer.LowCode.Blazor) を Google Workspace につなぐコネクターです。

- **Google スプレッドシート**: モジュールをスプレッドシートのタブに結び付ける (本体の `IDataSourceConnector` の実装)。一覧・検索・集計・リンク・追加・更新・削除
- **Google Chat の通知**: 利用者 1 人の DM か、許可したスペースに、定型文とリンクを投稿する部品 (`GoogleChatNotifier`)

作りは同じシリーズの Microsoft 365 のコネクター (`Codeer.LowCode.Blazor.Connectors.M365`) に揃えてあります。条件・並び・集計・結合をメモリで行う部分は、その写しです。

## いまの状態

| 項目 | 状態 |
|---|---|
| Server (コネクター・Chat の通知) | 実装済み。ビルドの警告 0 |
| Designer (メニュー・デザインチェック・AI 用の仕様) | 実装済み。Example のデザイナに組み込んで、DesignerTest で動かしている |
| モック (`GoogleWorkspace.Mock`) | 実装済み。単独でも動く |
| テスト (`.Test`) | 155 件、全部通る (2 秒ほど)。モック + 本物のコネクター + 本体の `ModuleDataIO` と、偽物の HTTP、モックの応答の形 (`MockShapeTest`)。ほかに Live テスト 5 件 (環境変数が無ければ Ignore) |
| Example (`Source/Example`) | Web アプリ + デザイナ + サンプルのデザイン。モックにつないで画面で動かした (`Docs/Example.md`) |
| SeleniumTest | 12 件 (45 秒ほど)。Example のサーバーとモックをテストの中で起動する。モックを実物に合わせた後 (2026-12-18) も、全部通る |
| DesignerTest | 5 件 (30 秒ほど)。Example のデザイナを起動し、モック相手のメタ情報の更新まで。同じく、モックを直した後も全部通る |
| **実物の Google** | **スプレッドシートの一部と Chat の投稿を確かめた** (2026-12-17・18。会社の Google Workspace の組織の検証用のブック): トークンの取得・型の推定・読み出し・追加 / 更新 / 削除・目印の動き。Live テストの Sheets の 3 件も成功。コネクターのコードを直す所は出ていない。**Chat・エラーの応答の形・Example の実物接続は、まだ** Chat は 2026-12-18 に、アプリの準備・DM とスペースへの投稿・Live テストの 1 件 (コードを 2 か所直した) |
| NuGet の公開 | していない (0.1.0) |
| Git | `main` にコミットしている |

## 準備

### 手元に置くリポジトリ

- このリポジトリ
- `Codeer.LowCode.Blazor.Connectors.M365` (作りの手本。同じ形のファイルが多い。手元に無ければ隣に clone)
- 本体 (`Codeer.LowCode.Blazor`) は NuGet パッケージで参照するので、ソースは要りません。コネクターの約束はマニュアルの「データソースのコネクターを作る」

### ビルドとテスト

```bash
cd Source
MSBUILDDISABLENODEREUSE=1 dotnet build Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test -m:1
dotnet test Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test --no-build
dotnet build-server shutdown
```

Designer は WPF なので VS の MSBuild でビルドします (CLAUDE.md の「ビルド・テスト」)。
モックを単独で動かすときは `dotnet run --project Source/GoogleWorkspace.Mock` (`Docs/GoogleWorkspaceMock.md`)。

## 読む順

1. この文書
2. `README.md` (使い方の全体)
3. `CLAUDE.md` (設計・決めてあること・守ること・確認済み / 未確認 / 未実装)
4. `Docs/GoogleSheets.md`・`Docs/GoogleChat.md` (利用者向けの説明)
5. `Docs/GoogleWorkspaceMock.md` (モック)
6. `Docs/TODO.md` (次にやること)
7. `Docs/TestEnvironment.md` (実物の Google のテスト環境の作り方・実測の順・**実測の結果** (6 章)。実物での確かめは、この文書に沿って進めている)
   - `Docs/04-GoogleWorkspace-ResearchRequest.md` (追加調査の依頼書。60 項目。文中の REQ-01。**このファイルは書き換えない**)。外部の回答を待たずに、自分たちで実物に送って確かめている
   - `Docs/05-GoogleWorkspace-REQ-01.md` (公開資料による回答)・`Docs/GoogleWorkspace-REQ-01.http` (実測で送る要求の検証キット。書き換えない)
   - 前提と違う所が見つかったら、**コード・モック・文書の 3 か所で** 直す (TODO の 1)
8. 必要になったら `Docs/01〜03` (外部の調査者の調査と提案。決定ではない。CLAUDE.md の「決めてあること」が優先)
9. Example を動かすときは `Docs/Example.md`

## 知っておくこと

### 実物で確かめたこと・まだのこと

コネクターもモックも、Google の公開資料を読んで作りました。そのうちスプレッドシートの土台は、2026-12-17・18 に実物で確かめました
(会社の Google Workspace の組織の設定での結果。項目ごとの結果は `Docs/TestEnvironment.md` の 6 章、まとめは CLAUDE.md の「確認済み・未確認・未実装」)。

読みのとおりだったこと:

- セルのエラーはグリッドの `effectiveValue.errorValue` で返る (エラーの文字を入力したセルは `stringValue`)。グリッドの `startRow`・`startColumn` は 0 なら省かれる
- 行の目印 (Developer Metadata) は、行の挿入・並べ替え・切り取りと貼り付けで行と一緒に動き、行を消すと一緒に消える (消えた目印の GET は 404)。`batchUpdateByDataFilter` は `null` の列を書かず、合う行が無いときはエラーにならない

読みと違ったこと (どれもコードは動く。モックと文書を直した):

- タブの ID が 0 のタブでも、タブの一覧とグリッドの `sheetId: 0` は応答に入る (省かれるのは、目印の位置の `sheetId` だけ)
- `values:append` は、見出しから続く行のかたまりのすぐ下に行を挿し込む。途中に全部が空の行があるタブでは「最後の行の下」でなく、その空の行の上に入る (下の行はずれる。上書きはしない)
- 合う目印が無いときの応答は「0 セル」でなく、数の項目そのものが無い (`spreadsheetId` だけ)。目印の行を読んだ `range` のタブの名前には、要るときだけ引用符が付く
- 型の推定の要求は、列全体に書式を付けたタブでは、値の無い行も全部返る (応答が行の数に比例して大きくなる)
- Chat (2026-12-18): 新しく作った Chat アプリは、本文を Markdown として読む (題とリンクの間の改行が空白になり、題の `[文字](URL)` が宛先の見えないリンクになる)。**コードを直して**、投稿ごとに Chat 構文を指定するようにした。
  別の `requestId` で同じ `messageId` を送ると 409 でなく 400 が返るので、400 のときも投稿を読んで確かめるようにした。Chat アプリの準備でつまずく所は `Docs/GoogleChat.md` の「準備」

まだ読みの上に立っていること (`Docs/TODO.md` の 1):

- Chat の残り (アプリを入れていない利用者・アプリのいないスペース / 外したスペースへの送信の応答、メールアドレスでの宛先の指定、429、通知の出方)。本文の大きさの境目・無いスペースの応答・リンクの見え方は 2026-12-18 に見た
- エラーの残り (429・5xx の本文、期限の切れたトークン・取り消したトークン、消した鍵)、つながる前の失敗の分類。400 / 401 / 403 / 404 とトークンの口のエラーは 2026-12-18 に見た (前提どおり)
- セルのエラーのほかの種類・結合したセル・5,000 行に近いタブ・Example を実物につないだ画面

### 行は目印 (Developer Metadata) で指す

スプレッドシートには行の ID がありません。更新・削除は、タブを読んでキーで行を探し、その行に一時の目印 (Developer Metadata) を付けて、目印の行を読み直してキーを確かめてから書きます。
更新は目印で指して書くので、確かめた後に行が動いても目印の行に書きます。削除は Google の行の削除が番号でしか指せないため、目印の位置を読んでから消すまでの短い間に行が動くと別の行を消すことがあります
(消した後に目印が残っていればそれと気づき、「別の行を消した可能性」のエラーにします)。`Docs/GoogleSheets.md` の「制限」。

### メンションから Google Chat へは、まだつながっていない

M365 の Teams と同じで、Extras の口 (未公開) を待っています。TODO の 3。

## 次にやること

`Docs/TODO.md` の 4 つ (実物の Google での確かめ・NuGet の公開・Extras のメンションへの結線・読み出しを BigQuery に任せる設定)。
1 つ目は途中です (スプレッドシートの土台・Chat の投稿・エラーの応答の形は済み。残りは Chat の残り・コピーのブックで見る項目・Example の実物接続)。2 つ目と 3 つ目は外のものが揃うのを待っています。4 つ目は実物での確かめの後に始める機能の追加です。

## 守ること

- 公開リポジトリです。実物のスプレッドシートの ID・鍵・サービスアカウントのメールアドレス・利用者の ID・ホスト名・人名を、コード・テスト・文書・ログ出力に書かない (例は作り物。テストの鍵はテストの中で作る)
- 実物で確かめていないことを「確認済み」と書かない
- 本体・Extras・ほかのコネクターのリポジトリはここから編集しない。本体の口が足りなければ回り込まずに「未対応」にして TODO に書き、相談する
- 文書は日本語。会社名は Codeer

## Claude Code で作業するとき

このフォルダで Claude Code を立ち上げれば、`CLAUDE.md` を読んで続きができます。最初に「Docs/Handover.md と Docs/TODO.md を読んで、TODO の N をやって」と頼むのが早いです。
コミット・push・ブランチの作成・NuGet の公開は、人がします (Claude Code に頼むときは明示してください)。
