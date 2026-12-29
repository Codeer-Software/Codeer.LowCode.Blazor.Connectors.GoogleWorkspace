# 引き継ぎ (はじめに読む文書)

このリポジトリを引き継ぐ人が最初に読む文書です。今の状態と、どの文書に何があるかを書いてあります。

## これは何か

Elaphos (Codeer.LowCode.Blazor) を Google Workspace につなぐコネクターです。

- **Google スプレッドシート**: モジュールをスプレッドシートのタブに結び付ける (本体の `IDataSourceConnector` の実装)。一覧・検索・集計・リンク・追加・更新・削除
- **Google Chat の通知**: 利用者 1 人の DM か、許可したスペースに、定型文とリンクを投稿する部品 (`GoogleChatNotifier`)

作りは同じシリーズの Microsoft 365 のコネクター (`Codeer.LowCode.Blazor.Connectors.M365`) に揃えてあります。条件・並び・集計・結合をメモリで行う部分は、その写しです。

## いまの状態

| 項目 | 状態 |
|---|---|
| Server (コネクター・Chat の通知・Chat の利用者の一覧) | 実装済み。ビルドの警告 0 |
| Extras (メンションの通知を Google Chat に出す届け方) | 実装済み |
| Designer (メニュー・デザインチェック・AI 用の仕様) | 実装済み (メタ情報の更新は、文字にした列と、型・読み取り専用の変わった列を知らせる。デザインチェックは、列の定義とフィールドの食い違いも見る) |
| モック (`GoogleWorkspace.Mock`) | 実装済み。単独でも動く |
| Example (`Source/Example`) | Web アプリ + デザイナ + サンプルのデザイン + 道具 2 つ |
| テスト (`.Test`) | 402 件、全部通る (3 秒ほど。シンボリック リンクを作れない PC では、1 件が Ignore)。ほかに、実物を相手にする `Live/` が 6 件 (環境変数が無ければ Ignore) |
| SeleniumTest・DesignerTest | 20 件 (1 分半ほど)・11 件 (1 分ほど)。全部通る |
| 実物の Google | 読み書き・Chat の投稿・メンションの通知・Example の画面を、会社の Google Workspace の組織で確かめた ([VerifiedBehavior.md](VerifiedBehavior.md))。残りは [TODO.md](TODO.md) の 1 |
| 検証の環境 | 使える状態で残してある。片付けるのも、検証のためにもらった特権管理者の権限を返すのも、リリースの後 ([TODO.md](TODO.md) の 1 の終わり) |
| NuGet の公開 | していない (0.1.0)。手順は [TODO.md](TODO.md) の 2 |

## 文書の地図

初めての人は、この文書 → [README.md](../README.md) → [CLAUDE.md](../CLAUDE.md) → [TODO.md](TODO.md) の順に読んでください。M365 のコネクターを知っている人は、[ComparisonWithM365.md](ComparisonWithM365.md) を先に読むと早いです。

| 知りたいこと | 文書 |
|---|---|
| 導入する人がする作業 (Google Cloud の操作・共有・タブの直し方・使い始めた後に守ること・Chat アプリ・利用者の情報) | [Admin-GoogleSheets.md](Admin-GoogleSheets.md)・[Admin-GoogleChat.md](Admin-GoogleChat.md) |
| アプリを組み込む人から見た使い方と制限 (接続・組み込み・メタ情報・モジュール・エラー) | [README.md](../README.md)・[GoogleSheets.md](GoogleSheets.md)・[GoogleChat.md](GoogleChat.md) |
| サンプルのアプリの動かし方 | [Example.md](Example.md) |
| 設計と決まり (どのファイルが何をするか・なぜそうしたか・ビルドの手順・守ること) | [CLAUDE.md](../CLAUDE.md)。Claude Code 用の文書ですが、人が読む設計書でもあります |
| 実物の Google がどう答えるか (章別) | [VerifiedBehavior.md](VerifiedBehavior.md) |
| 残っていること・決めて見送ったこと | [TODO.md](TODO.md) |
| モックの使い方と、実物との違い | [GoogleWorkspaceMock.md](GoogleWorkspaceMock.md) |
| 検証の環境の作り方・接続情報の置き方・実物のテストの流し方・片付け | [TestEnvironment.md](TestEnvironment.md) |
| REQ-01 の項目ごとの扱い | [Details/Req01Status.md](Details/Req01Status.md) |
| REQ-01 の実測用のブックに入れた値 (実測の基準) | [Details/Req01Rows.md](Details/Req01Rows.md) |
| M365 のコネクターとの違いと使い分け | [ComparisonWithM365.md](ComparisonWithM365.md) |
| リリース前のレビューの結果 (指摘の文書と、再現テスト) と、その返事 (項目ごとに、確かめたこと・直したこと・採らなかったこと。対応の経過は Details/WorkLog.md の 14) | [Reviews/](Reviews/)。返事は [Reviews/GoogleWorkspace-Review-Reply.md](Reviews/GoogleWorkspace-Review-Reply.md)。Details/WorkLog.md の「2 回目のレビュー」は、これより前の、作業の中で行ったレビューで、別のもの |
| 公開の前の総点検の依頼 (同時編集と 429 の割り込み。レビューで見つかる項目の原因の分析も) | [Reviews/GoogleWorkspace-Inspection-Request.md](Reviews/GoogleWorkspace-Inspection-Request.md)。結果 (埋めた表・基準を破る所・文書に足す所。基準を破る所の A・B は直した。残りは [TODO.md](TODO.md) の 1) は [Reviews/GoogleWorkspace-Inspection-Result.md](Reviews/GoogleWorkspace-Inspection-Result.md)、再現テストは [Reviews/GoogleWorkspaceInspectionTests.cs](Reviews/GoogleWorkspaceInspectionTests.cs)。結果を別のセッションで確かめた記録 (A の直し方の案の変更・キーを変える更新の抜け・本体が画面の保存で送る項目) は [Reviews/GoogleWorkspace-Inspection-Check.md](Reviews/GoogleWorkspace-Inspection-Check.md) |
| リリース前の総点検の繰り返し (経緯を知らない点検役に全体を点検させ、直し、また点検した記録。巡ごとの指摘と、直したこと・直さなかったことと理由) | [Reviews/GoogleWorkspace-PreRelease-Review.md](Reviews/GoogleWorkspace-PreRelease-Review.md) |
| 表の自由な使われ方の点検の依頼 (合計行・型の混ざった列・右に置いた表・数式など。前の総点検で見ていない範囲) | [Reviews/GoogleWorkspace-Usage-Inspection-Request.md](Reviews/GoogleWorkspace-Usage-Inspection-Request.md)。結果 (埋めた表・基準を破る所 8 つ・疑問への答え・「つなぐ前に、表をこう直しておく」の下書き・範囲の外で見つけた所。基準を破る所は GoogleSheets.md に書いた。コードは直していない。決めていないことは [TODO.md](TODO.md)) は [Reviews/GoogleWorkspace-Usage-Inspection-Result.md](Reviews/GoogleWorkspace-Usage-Inspection-Result.md)、再現テストは [Reviews/GoogleWorkspaceUsageInspectionTests.cs](Reviews/GoogleWorkspaceUsageInspectionTests.cs) |
| デザイナの AI に渡す仕様 (スプレッドシートのモジュールの設計のしかた) | `Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer/SpecDocs/GoogleSheets.md` |

**呼び方**: 利用者向けの文書 (README・Admin-GoogleSheets.md・GoogleSheets.md・Example.md・デザイナの AI に渡す仕様) と CLAUDE.md では、Google の画面と同じ「スプレッドシート」と書きます。
検証の文書 (VerifiedBehavior.md・TestEnvironment.md・GoogleWorkspaceMock.md・`Details/` の記録) と調査資料では、スプレッドシートのファイル 1 つを「ブック」と呼んでいます (依頼書 04 の呼び方を引き継いだもの。「Live 用のブック」のように、ファイルを区別して呼ぶため)。同じものです。

次の文書は記録です。作業を始めるだけなら、読まなくて構いません。

| 文書 | 内容 |
|---|---|
| [Details/WorkLog.md](Details/WorkLog.md) | 作業の経過 (いつ・何を確かめ・何を直したか) |
| [Details/TestResults.md](Details/TestResults.md) | 実物に送った要求と応答の細部 (行った順) |
| [Details/EnvironmentLog.md](Details/EnvironmentLog.md) | 検証の環境を作った・片付けた記録 |
| `01`〜`03` ([01-GoogleWorkspace-API.md](01-GoogleWorkspace-API.md) など) | 作り始める前の、外部の調査者の資料。提案であって決定ではありません (食い違う所は CLAUDE.md が正) |
| [04-GoogleWorkspace-ResearchRequest.md](04-GoogleWorkspace-ResearchRequest.md)・[05-GoogleWorkspace-REQ-01.md](05-GoogleWorkspace-REQ-01.md)・[GoogleWorkspace-REQ-01.http](GoogleWorkspace-REQ-01.http) | Google の挙動の調査の依頼 (REQ-01。73 項目)・公開資料だけの回答・実測で送る要求の検証キット。依頼書とキットは書き換えません。食い違う所は実測が正です |
| [REQ-01-PreparationRequest.md](REQ-01-PreparationRequest.md)・[REQ-01-PreparationReply.md](REQ-01-PreparationReply.md) | REQ-01 の公開資料による回答と検証キットを作る依頼と、その回答 (実測の前の準備。コードに照らした所見と、違っていたときに変わる所は、回答の 4 章) |
| `REQ-01-*.md` | 検証キットを作ってもらったときの依頼とやり取り |

## 準備

### 要るもの

- .NET 8 と .NET 10 の SDK (.NET 10 は、Example の Web アプリと SeleniumTest)
- Visual Studio (.NET デスクトップ開発。`.Designer`・Example のデザイナ・`.DesignerTest` が WPF のため)
- Chrome (SeleniumTest)・PowerShell 7 (`start-example.ps1`)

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

## 機能を足す・直すときの進め方

1. **変える所の設計を読む。** CLAUDE.md の「設計」に、どのファイルが何をして、なぜそうなっているかがあります。読み出し・集計・書き込みの組み立てを変えるときは、マニュアルの「データソースのコネクターを作る」(本体との約束) も読みます
2. **Google の答え方を確かめる。** 送りたい要求が [VerifiedBehavior.md](VerifiedBehavior.md) にあれば、その結果を前提にします。無ければ、検証用の環境に直接送って応答を見ます ([TestEnvironment.md](TestEnvironment.md))。公開資料の読みだけで作りません (前提と違っていたことが何度もありました)
3. **モックのテストを書いて、実装する。** モックに無い要求なら、実物で見た形をモックに足し、`MockShapeTest` でその形を見張ります
4. **実物で確かめる。** `Live/` のテスト (接続情報が無ければ飛ばす) か、検証用の環境で流します
5. **文書を直す。** 下の表のとおりです

| 変わったこと・分かったこと | 書く所 |
|---|---|
| 作り (ファイルの役割・要求の組み立て・値の変換・公開の型) | CLAUDE.md の「設計」・「リポジトリ構成」 |
| 実物の Google の答え方 | VerifiedBehavior.md の当てはまる章を、今の結果に書き直す (TODO.md の 1 にあった項目なら、そこから消す)。モックとの違いは GoogleWorkspaceMock.md |
| 送った要求と応答の細部 | Details/TestResults.md の末尾 (REQ-01 の項目なら、Details/Req01Status.md の行も) |
| アプリを組み込む人に見える動き・制限・設定の項目 | GoogleSheets.md・GoogleChat.md・README.md。デザインのしかたに関わることは `SpecDocs/GoogleSheets.md` にも |
| 導入する人がする作業 (Google Cloud コンソールの操作・共有・タブの直し方・スプレッドシートの画面での見え方・使い始めた後に守ること・Chat アプリ・利用者の情報・うまくつながらないとき) | Admin-GoogleSheets.md・Admin-GoogleChat.md。アプリを組み込む人向けの文書とは分ける (導入する人の文書に、コードとデザイナの操作を書かない。組み込む人の文書に、Google Cloud コンソールの手順を書かない)。2 つの間は、導入する人の文書の「渡す値」の表と、組み込む人の文書の「Google の側の準備」の「受け取る値」の表でつなぐ。同じ制限を両方に書くときは、理由つきの説明を片方に置き、もう片方は 1 行と参照にする (スプレッドシートの画面での見え方と台帳の直し方は導入する人の文書、エラーの種類とアプリの作りは組み込む人の文書) |
| Google の応答の細部 (HTTP の状態の違い・応答の項目・やり直しの組み立てと秒数・応答の大きさ・見分けられない理由) | VerifiedBehavior.md と CLAUDE.md の設計。上の 4 つの文書には、読む人に起きること (どのエラーになるか・何をすればよいか) だけを書く |
| 画面の図 (スクリーンショット) | `Docs/Images/` (`Admin/` = Google Cloud コンソール・スプレッドシート・デザイナの画面、`Users/` = 利用者の Google Chat の画面)。ファイル名は、英語の語をハイフンでつなぎ、各語の頭を大文字にする (`Chat-DM-Mention.png`。2 文字の略語は 2 文字とも大文字 = `DM`、3 文字以上の略語と `Id` は頭だけ大文字 = `Url`・`Api`・`Ids`。.NET の名前の付け方と同じ。頭の語は画面の種類: `Cloud-`・`Sheets-`・`Chat-`・`Designer-`・`Example-`)。`<img src>` には、大文字と小文字も同じに書く (Windows では違っていても表示されるが、GitHub では図が出ない)。Admin-GoogleSheets.md・Admin-GoogleChat.md・GoogleSheets.md・GoogleChat.md・Example.md の手順の所に入れる。実物の ID・プロジェクトの名前と番号・メールアドレス・人名が写っていれば、伏せた写しを作って入れる (伏せる前の画像はリポジトリに置かない)。README.md には入れない (NuGet のパッケージの説明にもなり、そこでは相対パスの画像が出ない) |
| 手順書の内容を、いつ・どこまで確かめたか | Admin-GoogleSheets.md・Admin-GoogleChat.md・GoogleSheets.md・GoogleChat.md の終わりの「確認の履歴」 (確かめたことの表と、確かめていないことの箇条書き)。本文には、日付・作業の経過・「確かめました」を書かない (手順と動きだけを書く)。「確認の履歴」は、読む人に分かる言葉で書く (テストの名前と件数・内部の作りの言葉を書かない)。開発用の文書への案内は、GoogleSheets.md・GoogleChat.md にこの文書への 1 行だけ (導入する人の文書には書かない) |
| テストの件数・ビルドの手順 | CLAUDE.md の「ビルド・テスト」と、この文書の「いまの状態」 |
| 残したこと・決めて見送ったこと | TODO.md |
| 人が手でやった手順 (プロジェクト・鍵・Chat アプリの画面の操作など) | TestEnvironment.md |
| 検証の環境を変えた・片付けた | TestEnvironment.md の 8 章「いまの環境」を直し、いつ何をしたかは Details/EnvironmentLog.md の末尾 |
| 残す価値のある経過 (決めた理由・うまくいかなかった道) | Details/WorkLog.md の末尾 |

**CLAUDE.md・TODO.md・この文書には、今の状態だけを書きます。** 日付つきの経過を書き足すと、決まりが埋もれて読めなくなります。

## 知っておくこと

### 公開資料の読みと、実物が違った所

コネクターもモックも、初めは Google の公開資料を読んで作りました。実物で違っていて、作りに効いている所です (細部は VerifiedBehavior.md)。

- **配列数式の列**: 値を流し込まれたセルには数式の印が無く、そこに値や空の文字を書くと、列の値が全部消えます。追加で書かない列には `null` を送り、流し込み先の列は読み取り専用にします
- **追加の位置**: `values:append` は「最後の行の下」でなく、見出しから続く行のかたまりのすぐ下に行を挿し込みます
- **保護された範囲**: 403 でなく 400 で断られます。文言で見分けて `Forbidden` にします
- **数値**: 計算の結果は 17 桁まで返ります。15 桁に丸めて読みます
- **割り当て**: 429 に `Retry-After` がありません。1 分ごとの割り当てなら、間を延ばしてやり直します
- **Chat の書式**: 新しい Chat アプリは、本文を Markdown として読みます。投稿ごとに Chat 構文を指定します
- **Chat の重なり**: 同じ `messageId` は、409 でなく 400 で断られます。400 のときも投稿を読んで確かめます

### 行は目印 (Developer Metadata) で指す

スプレッドシートには行の ID がありません。更新・削除は、タブを読んでキーで行を探し、その行に一時の目印 (Developer Metadata) を付けて、目印の行を読み直してキーを確かめてから書きます。
更新は目印で指して書くので、確かめた後に行が動いても目印の行に書きます。削除は Google の行の削除が番号でしか指せないため、消す要求を「目印がその行にあるときだけ通る」形で送ります (目印の位置を読んでから消すまでの短い間に行が動いていれば、何も消さずに `Conflict`)。
その間に、ほかの人が同じ行を消したときは防げず、詰まって同じ番号に来た行を消します (応答で気づき、「別の行を消した」エラーにします)。
更新・削除とも、確かめた直後に、上書きの貼り付けなどで行の中身が別のレコードに入れ替わる形も防げません (更新は、書く要求の応答の行のキーで気づいて、「別のレコードに書いた」エラーにします。削除は気づけず、成功になります)。`Docs/GoogleSheets.md` の「制限」。

### メンションの通知は、宛先の人が Chat アプリを入れていることが要る

届け方は `.Extras` の `GoogleChatMentionNotifier` です (手本は M365 の `TeamsMentionNotifier`)。宛先は `users/数字` で、メールアドレスは使えません。
宛先の人が、先に自分で Chat アプリをインストールして DM を開いておく必要があります。DM が無い人の分は、サーバーのログに理由が出るだけで、保存は成功します (`Docs/GoogleChat.md`。本人にしてもらう操作は `Docs/Admin-GoogleChat.md` の 3)。

## 次にやること

[TODO.md](TODO.md) にあります。公開の前にすることは、その 2 です。

## 守ること

- 公開リポジトリです。実物のスプレッドシートの ID・鍵・サービスアカウントのメールアドレス・利用者の ID・ホスト名・人名を、コード・テスト・文書・ログ出力に書かない (例は作り物。テストの鍵はテストの中で作る)
- 実物で確かめていないことを「確認済み」と書かない
- 本体・Extras・ほかのコネクターのリポジトリはここから編集しない。本体の口が足りなければ回り込まずに「未対応」にして TODO に書き、相談する
- 文書は日本語。会社名は Codeer

## Claude Code で作業するとき

このフォルダで Claude Code を立ち上げれば、`CLAUDE.md` を読んで続きができます。最初に「Docs/Handover.md と Docs/TODO.md を読んで、TODO の N をやって」と頼むのが早いです。
コミット・push・ブランチの作成・NuGet の公開は、人がします (Claude Code に頼むときは明示してください)。
