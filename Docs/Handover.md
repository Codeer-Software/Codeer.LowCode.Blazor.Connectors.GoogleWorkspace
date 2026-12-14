# 引き継ぎ

このリポジトリを引き継ぐ人が最初に読む文書です (2026-12-14 時点)。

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
| テスト (`.Test`) | 128 件、全部通る (2 秒ほど)。モック + 本物のコネクター + 本体の `ModuleDataIO` と、偽物の HTTP。ほかに Live テスト 4 件 (環境変数が無ければ Ignore) |
| Example (`Source/Example`) | Web アプリ + デザイナ + サンプルのデザイン。モックにつないで画面で動かした (`Docs/Example.md`) |
| SeleniumTest | 12 件、全部通る (45 秒ほど)。Example のサーバーとモックをテストの中で起動する |
| DesignerTest | 5 件、全部通る (30 秒ほど)。Example のデザイナを起動し、モック相手のメタ情報の更新まで |
| **実物の Google** | **一度もつないでいない。** モックの応答の形は Google の公開資料の読み。Live テストも**書いたが一度も実物で流していない** |
| NuGet の公開 | していない (0.1.0) |
| Git | まだコミットしていない |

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
7. `Docs/04-GoogleWorkspace-ResearchRequest.md` (外部の調査者への追加調査の依頼書。60 項目。**このファイルは書き換えない**)。
   回答が来たら、前提と違う所を **コード・モック・文書の 3 か所で** 直す (TODO の 1)
8. 必要になったら `Docs/01〜03` (外部の調査者の調査と提案。決定ではない。CLAUDE.md の「決めてあること」が優先)
9. Example を動かすときは `Docs/Example.md`

## 知っておくこと

### 実物で確かめていない

コネクターもモックも、Google の公開資料を読んで作りました。特に次は読みの上に立っています (`Docs/TODO.md` の 1)。

- sheetId が 0 のタブで `sheetId` が応答から省かれる (0 として扱っている)。グリッドの応答の `startRow`・`startColumn` も 0 なら省かれる
- セルのエラーはグリッドの `effectiveValue.errorValue` で返る (エラーの文字を入力したセルは `stringValue` なので文字として読む)
- `values:append` が表の続きに足す位置
- 行の Developer Metadata が行の挿入・並べ替えで一緒に動き、行を消すと一緒に消える (消えた目印の GET は 404)。`batchUpdateByDataFilter` で合う行が無いときはエラーでなく 0 セル
- Chat の `requestId`・`messageId` の重なりの扱い (同じ `requestId` は前の投稿・同じ `messageId` は 409)、`findDirectMessage` の 404

### 行は目印 (Developer Metadata) で指す

スプレッドシートには行の ID がありません。更新・削除は、タブを読んでキーで行を探し、その行に一時の目印 (Developer Metadata) を付けて、目印の行を読み直してキーを確かめてから書きます。
更新は目印で指して書くので、確かめた後に行が動いても目印の行に書きます。削除は Google の行の削除が番号でしか指せないため、目印の位置を読んでから消すまでの短い間に行が動くと別の行を消すことがあります
(消した後に目印が残っていればそれと気づき、「別の行を消した可能性」のエラーにします)。`Docs/GoogleSheets.md` の「制限」。

### メンションから Google Chat へは、まだつながっていない

M365 の Teams と同じで、Extras の口 (未公開) を待っています。TODO の 3。

## 次にやること

`Docs/TODO.md` の 4 つ (実物の Google での確かめ・NuGet の公開・Extras のメンションへの結線・読み出しを BigQuery に任せる設定)。初めの 3 つは外のものが揃うのを待っています。4 つ目は実物での確かめの後に始める機能の追加です。

## 守ること

- 公開リポジトリです。実物のスプレッドシートの ID・鍵・サービスアカウントのメールアドレス・利用者の ID・ホスト名・人名を、コード・テスト・文書・ログ出力に書かない (例は作り物。テストの鍵はテストの中で作る)
- 実物で確かめていないことを「確認済み」と書かない
- 本体・Extras・ほかのコネクターのリポジトリはここから編集しない。本体の口が足りなければ回り込まずに「未対応」にして TODO に書き、相談する
- 文書は日本語。会社名は Codeer

## Claude Code で作業するとき

このフォルダで Claude Code を立ち上げれば、`CLAUDE.md` を読んで続きができます。最初に「Docs/Handover.md と Docs/TODO.md を読んで、TODO の N をやって」と頼むのが早いです。
コミット・push・ブランチの作成・NuGet の公開は、人がします (Claude Code に頼むときは明示してください)。
