# テスト環境 (実物の Google) の作り方

実物の Google に、このコネクターを確かめるための環境を一から作る手順です。
範囲は「検証専用の Google Workspace の組織・Google Cloud のプロジェクト・サービス アカウント・検証用のスプレッドシート・Chat の準備を作り、
調査の依頼書 [04-GoogleWorkspace-ResearchRequest.md](04-GoogleWorkspace-ResearchRequest.md) (以下 REQ-01) の実測と、実物を相手にしたテスト (`Live/`) の相手にできる状態にする」までです。

この文書は Claude Code が読んで、担当者と会話しながら進めるためのものです。人が読んで手で進めることもできます。
作りは Microsoft 365 のコネクター (`Codeer.LowCode.Blazor.Connectors.M365`) の `Docs/TestEnvironment.md` に合わせてあります。

> **この手順は、まだ一度も通していません (2026-12-16 に書き、12-17 に「検証専用の組織を新しく契約する」方針に直した)。** Google の画面の項目名・場所と Google の側の動きは、公開資料とこのリポジトリの文書の読みです。
> 進めながら、違っていた所をこの文書に直して書き足します。実物で確かめたのは、下の「進み具合」で「済み」になっている所だけです。

## 進み具合

済んだら日付を入れます。途中で止まったら、止まった所と理由を書きます。

| 手順 | 状態 |
|---|---|
| 3.1 リポジトリの状態を確かめる | 未着手 |
| 3.2 Workspace の組織と利用者 | 未着手 (契約は社内の承認待ち。2026-12-17) |
| 3.3 Google Cloud のプロジェクトと Sheets API | 未着手 |
| 3.4 サービス アカウントと鍵 | 未着手 |
| 3.5 ブックを 2 つ作って共有する | 未着手 |
| 3.6 実測用のタブ | 未着手 |
| 3.7 Live 用のタブ | 未着手 |
| 3.8 コネクターの要求で確かめる | 未着手 |
| 4 Chat の準備 | 未着手 |
| 8 検証を終えたら (鍵を消す・解約するか残すか) | 未着手 |

## Claude Code の進め方

- 最初に、どこまで済んでいるかを担当者に聞きます。済んだ手順は「確かめ方」だけを実行して、通れば次へ進みます
- 手順は上から順に進めます。各手順の「確かめ方」が通ってから次へ進みます。通らなければ先へ進まず、7 章「つまずく所」を見て担当者と相談します
- 画面の操作は担当者がします。画面の項目名・場所が文書と違う、または分からないときは、担当者に見えているものを聞いて合わせます。推測で設定を進めません
- 秘密 (サービス アカウントの鍵・アクセス トークン) は、担当者に聞かず、会話に貼らせず、表示しません。鍵のファイルを開きません (読むのは 5 章のスクリプトの中だけ)
- スプレッドシートの ID・サービス アカウントのメールアドレス・利用者の ID・スペースの ID の実物は、リポジトリのファイル・コミット・ログに書きません。書いてよいのはリポジトリの外の設定ファイル (5 章) だけです
- 書き込みの要求は、この手順で作った検証用のブックと、テスト用のスペースにだけ送ります
- この手順で分かった Google の挙動 (前提と違った所) は、担当者に伝えてから [CLAUDE.md](../CLAUDE.md) の「確認済み・未確認・未実装」と [TODO.md](TODO.md) に REQ-01 の番号で反映します。
  コードを直すときは、コード・モック・文書の 3 か所を揃えます (CLAUDE.md の決め)

## 1. この環境でできるようになること

| できること | 内容 | いつ |
|---|---|---|
| REQ-01 の実測 | REQ-01 の項目の要求を 1 つずつ送り、公開資料の読みで置いた前提を実物で確かめる | 3 章が済んだら (Sheets)。Chat は 4 章の後 |
| 実物を相手にしたテスト (`Live/`) | 環境変数 (5 章) があれば、Live 用のブックに行を入れて読み書きを確かめ、最後に消す。無い環境では飛ばされる | 3 章が済んだら |
| Example の実物接続 | サンプルのアプリを実物のブックにつないで、画面で動かす ([Example.md](Example.md)) | `Live/` の後 |

環境が無くても動くもの: モックと偽物の HTTP を相手にした自動テストと、ビルド。
モックの応答の形は公開資料の読みで作ったものです。実物がどう答えるかは、この環境で初めて分かります。

## 2. 要るもの

Sheets と Chat を、**検証専用に新しく契約する Google Workspace の組織 1 つ**に作ります (2026-12-17 に決めた方針。契約は社内の承認待ち)。
`Live/` のテストは Sheets も Chat も一緒に流すので、環境を 1 つにまとめます。このコネクターを使うのは Workspace の組織なので、利用者の環境にも近くなります。

### Google Workspace の組織 (新しく契約する)

- **会社で使っている Workspace の組織は使いません。** 管理者の設定 (Chat アプリの公開・鍵のポリシー・共有) を何度も変える・断られる場合を試す・消せない投稿が残る・会社の実物のドメインや利用者の ID が応答に出る、のが理由です。Microsoft 365 のときも検証専用のテナントにしました
- Google Workspace の 1 つの契約に、テスト用の環境は付いていません。テスト用には、別のドメインで別の組織を契約します
  (教育機関向けのエディションにはテスト用のドメインの申し込みがありますが、企業向けのものは見当たりませんでした。2026-12-17 に管理者向けヘルプを検索した範囲)
- エディションは Business Starter で足ります (Google Chat が含まれる。料金ページの機能比較表)

料金と条件は、2026-12-17 に公式のページで見た値です。**実際の申し込みでは、まだ確かめていません。** 契約の前に見直します。

#### 費用と契約

- 料金: Business Starter は、年間プランで 1 人あたり月額 800 円 (税別。日本向けの料金ページ)。月払い (フレキシブル プラン) は 950 円 (販売代理店の価格表の値。Google のページでは確かめていない)。
  利用者 2 人・月払いで、月額 1,900 円ほど (税別) の見込み。最終の金額は、申し込みの途中で示される
- **契約は月払い (フレキシブル プラン) にします。** いつでも解約できるためです。年間プランは 1 年の契約で、月払いへ切り替えられるのは試用の間か更新のときだけです (管理者向けヘルプの読み)
- 無料試用は 14 日間・10 人まで。**試用を始める時点で支払い情報の登録が要り、試用が終わると、何もしなくても自動で有料に移ります**
- 費用は 1〜2 か月分を見込みます。Microsoft 365 の検証は 9 日ほどでしたが、ドメインの確認の待ち時間と設定のつまずきがあり得るので、試用の 14 日で終わる前提にしません
- ドメインの費用は Workspace とは別です (金額は確かめていない)
- 検証を終えたら解約します (8 章)。解約の手順と課金の止まるタイミングは、契約の前に管理者向けヘルプで確かめます

#### ドメイン

- 検証用のドメインを、会社のドメインとは別に用意します
- ドメインは、組織を会社の組織と別のものにするためと、管理者の機能 (利用者の作成など) を使うために要ります。コネクターはドメインを使いません。メールの受信にも使わないので、所有権の確認ができれば足ります
- 所有権の確認には、DNS にレコードを 1 つ足せることが要ります。反映に最長 48 時間ほどかかることがあります (管理者向けヘルプの読み)
- ドメイン名は中立なものにします (会社名・人名を入れない)。利用者のメールアドレスと応答に出るためです
- 管理者向けヘルプには、ドメインを証明せずに仕事用のメールアドレスで申し込む形も書いてあります。ただし、会社のドメインは会社の Workspace で証明済みなので、会社のメールアドレスではこの形を使えない見込みです
  (証明済みのドメインでは、メールの確認での申し込みができなくなる、という記述がある。2026-12-17 に読んだ範囲。試してはいない)
- 申し込みの途中でドメインを買う・1 年間無料のドメインを選ぶ、という選択肢がヘルプに書いてあります (内容と費用は申し込みの画面で確かめる)

#### 利用者

利用者は 2 人です。名前は作り物にします (実在の人の名前にしない)。

| 利用者 | 役目 |
|---|---|
| 利用者 A (一般の利用者) | Chat の DM の宛先。Chat アプリを自分で追加する |
| 利用者 B (管理者を兼ねる) | 契約・管理コンソール・Google Cloud の操作。Chat アプリを追加しない対照 |

申し込みで最初に作るアカウントが管理者になります (利用者 B)。宛先を一般の利用者にするのは、管理者だけで確かめると、一般の利用者では断られる操作を見落とすためです。

#### 会社のアカウントとの取り違え

会社も Google Workspace を契約しているので、会社のアカウントでログインしたまま操作すると、会社の組織にプロジェクトやブックを作ってしまいます。

- ブラウザーのプロファイルを検証用に分け、検証用の利用者だけでログインします
- Google Cloud のプロジェクトを作るときは、組織が検証用のドメインになっていることを画面で確かめます (3.3)

### Google Cloud

- プロジェクトは、上の組織の中に 1 つ作ります (Sheets と Chat で共用)
- Sheets API と Chat API そのものに追加の料金は無い、というのが [03-GoogleWorkspace-Test.md](03-GoogleWorkspace-Test.md) の読みです (確かめていません)
- **業務のデータのあるブック・業務で使っているプロジェクトは使いません**

### 担当者の PC

- PowerShell 7 (5 章のひな形が使う。Windows に最初から入っている 5.1 では動きません)・.NET 8 と .NET 10 の SDK・Visual Studio ([Handover.md](Handover.md) の「準備」)
- 画面の操作用のブラウザー。検証用のアカウントは、ふだんのアカウントとプロファイルを分けると取り違えません

### 担当者が先に決めること

| 決めること | 例・既定 |
|---|---|
| 検証用のドメイン | 会社のドメインとは別の、中立な名前のもの。誰の名義で、どの支払いで買うか |
| 契約の形 | Business Starter・月払い (フレキシブル プラン)・利用者 2 人 |
| Workspace の支払い方法 | 試用を始める時点で登録が要る |
| 検証の後、環境を残すか解約するか | 解約する。今後の機能の追加 ([TODO.md](TODO.md) の 4 の BigQuery など) でも使うなら、残す選択もある |
| 利用者 A・B の名前 | 検証用に作る (実在の人の名前にしない) |
| Google Cloud のプロジェクトの名前 | `clb-google-test` |
| 接続情報と鍵を置くフォルダ | `$HOME\.clb-google-test\` (リポジトリの外) |
| 実測の生の記録を置く場所 | `$HOME\.clb-google-test\REQ-01\` (リポジトリの外) |

## 3. 構築の手順 (組織・プロジェクト・Sheets)

組織とプロジェクトを作り、Sheets の側を先に仕上げます。Chat は 4 章で、同じ組織・同じプロジェクトに足します。
サービス アカウントとブックは、役目ごとに分けます。

| 作るもの (名前の例) | 使い道 |
|---|---|
| サービス アカウント `clb-sheets-test` | コネクター・`Live/` のテスト・REQ-01 の実測。プロジェクトのロールは付けない。ブックを編集者で共有する |
| ブック `ClbReq01` (実測用) | REQ-01 の「実測用のスプレッドシート」のとおりに、**画面で**値を入れる。コネクターではつながない (見出しの無い列・エラーのセルがあり、コネクターは例外にする) |
| ブック `ClbLive` (Live 用) | モック (`mock-data.json`) と同じ見出しのタブ 2 つ。`Live/` のテストと Example の相手 |

- 実測用と Live 用を分けるのは、画面で入れた値の基準を、テストの書き込みで崩さないためです
- 行を変える実測 (追記の位置・目印) は、実測用のタブを**複製した使い捨てのタブ**で行います。元のタブは変えません
- 読み取りだけの共有・別のサービス アカウント・共有していないブックは、その項目を確かめるときに足します (3.9)

### 3.1 リポジトリの状態を確かめる

- **担当者に聞くこと**: どこまで済んでいるか (契約・利用者・プロジェクト・サービス アカウント・ブック)
- **担当者が画面でやること**: なし
- **Claude Code がやること**: `git status` と `git log -5` を見て、未コミットの変更があれば担当者に伝える (触らない)。モック相手のテストを流す ([CLAUDE.md](../CLAUDE.md) の「ビルド・テスト」)
- **確かめ方**: `.Test` が全部成功する (Live は Ignore)

### 3.2 Workspace の組織と利用者

- **担当者に聞くこと**: 契約の承認が済んだか、検証用のドメイン、利用者 A・B の名前
- **担当者が画面でやること**:
  1. ブラウザーに検証用のプロファイルを作る。以降の操作は、このプロファイルでだけ行う (会社のアカウントと取り違えないため)
  2. 検証用のドメインを用意する (中立な名前。2 章「ドメイン」)
  3. Google Workspace の Business Starter を、そのドメインで申し込む (無料試用から始まる)。申し込みの途中で示される金額が 2 章の見込みと合っているかを確かめ、試用の終わる日を控える
  4. ドメインの所有権を確認する (DNS にレコードを足す。画面の案内に従う。反映を待つことがある)
  5. 管理コンソールの お支払い で、プランが月払い (フレキシブル プラン) になっていることを確かめる。**年間プランになっていたら、試用の間に切り替える** (試用が終わると、次に切り替えられるのは更新のとき)
  6. 利用者を 2 人にする (2 章の表の利用者 A・B)
- **Claude Code がやること**: 試用の終わる日を、この文書の「進み具合」に書く (日付だけ。ドメイン名・利用者名は書かない)。申し込みの画面が 2 章の記述 (金額・試用の条件・ドメインの選択肢) と違っていたら、2 章を直す
- **確かめ方**: 利用者 A・B が、Google スプレッドシートと Google Chat を開けることを、担当者に画面で確かめてもらう (この段階では API で確かめる手段がまだ無い)

### 3.3 Google Cloud のプロジェクトと Sheets API

- **担当者に聞くこと**: プロジェクトの名前
- **担当者が画面でやること**:
  1. 利用者 B (管理者) で Google Cloud コンソールに入り、**検証用の組織の中に**プロジェクトを作る (作る画面の「組織」が検証用のドメインになっていることを確かめる。会社の組織・「組織なし」と取り違えない)
  2. API とサービス > ライブラリ で `Google Sheets API` を有効にする (`Google Drive API` は要らない。コネクターは ID を指定して Sheets API だけを呼ぶ)
- **Claude Code がやること**: 5 章のひな形のファイルをリポジトリの外に作る
- **確かめ方**: 担当者に、有効な API の一覧に Google Sheets API があることを画面で確かめてもらう (API での確認は 3.5)

### 3.4 サービス アカウントと鍵

- **担当者に聞くこと**: サービス アカウントの名前
- **担当者が画面でやること**:
  1. IAM と管理 > サービス アカウント で、サービス アカウントを作る。**プロジェクトのロール (オーナー・編集者など) は付けない** (ブックへの権限は、ブックの共有で付ける)
  2. そのサービス アカウントの「鍵」で、JSON の鍵を作る。組織のポリシーで作れないときは、先へ進まず 7 章「プロジェクトと鍵」を見る。ダウンロードされたファイルを `$HOME\.clb-google-test\keys\sheets.json` に移す (ダウンロードのフォルダに残さない)。**中身を会話・ファイルに貼らない**
  3. サービス アカウントのメールアドレスを控える (3.5 の共有に使う。リポジトリには書かない)
- **Claude Code がやること**: なし (鍵のファイルを開かない)
- **確かめ方**: トークンが取れる (取れなければ例外になる。トークンは表示しない)

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; $null = Get-GoogleToken SheetsRead; 'トークンを取得できた'
  ```

  ここで通るのは認証までです (REQ-01 の 40)。ブックを読めるのは次の手順からです

### 3.5 ブックを 2 つ作って共有する

- **担当者に聞くこと**: ブックの名前
- **担当者が画面でやること**:
  1. Google スプレッドシートで、空のブックを 2 つ作る (`ClbReq01`・`ClbLive`)
  2. それぞれ、ファイル > 設定 で、言語と地域を 日本、タイムゾーンを (GMT+09:00) 東京 にする (REQ-01 の「実測用のスプレッドシート」)
  3. それぞれ、**最初からあるタブの名前を `Projects` に変え** (作り直さない。タブの ID が 0 のタブを残すため。REQ-01 の 2)、タブを 1 つ足して `Requests` にする
  4. それぞれ、共有 から、サービス アカウントのメールアドレスを **編集者** で足す (通知のメールは送らなくてよい)
  5. ブックの ID (URL の `/d/` と `/edit` の間) と、タブの ID (タブを開いたときの URL の `#gid=` の後の数字) を控える。**ブックの ID とタブの ID を取り違えない**
- **Claude Code がやること**: 担当者から聞いた ID を、5 章のファイルの `Req01SpreadsheetId`・`Req01Sheets`・`LiveSpreadsheetId`・`LiveSheets` に書く
- **確かめ方**: 2 つのブックで、タブの一覧が 200 で返り、`timeZone` が `Asia/Tokyo`、タブが 2 つあること。この要求は REQ-01 の 1・2 の実測を兼ねます (タブの ID が 0 のタブで `sheetId` が省かれるかを見る)

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; Invoke-GoogleApi SheetsRead GET "v4/spreadsheets/$($GoogleTest.Req01SpreadsheetId)?fields=spreadsheetId,properties(timeZone),sheets(properties(sheetId,title,gridProperties(rowCount,columnCount)))"
  ```

  403 か 404 なら、共有・ID・API の有効化を見直します (7 章)。その応答も REQ-01 の 6 の材料なので記録します

### 3.6 実測用のタブ (`ClbReq01`)

REQ-01 の「実測用のスプレッドシート」のとおりに作ります。REQ-01 は画面の値と API の値を比べるので、**値は画面で入れます** (API で入れない)。

- **担当者に聞くこと**: 下の表の値で足りるか
- **担当者が画面でやること**: 下の「列」「行」のとおりに入れる。**書式を先に付けてから値を入れる** (文字の列に書式なしテキストを付ける前に `000031` を入れると、数値の 31 になる)
- **Claude Code がやること**: 列と行の表を担当者に示す。入れ終わったら、実際に入れた値を担当者に確かめて `Docs/Details/Req01Rows.md` に記録する (ID は書かない)
- **確かめ方**: グリッドの読み出し (コネクターと同じ形の要求) が 200 で返り、入れた行が返ること。この要求は REQ-01 の 61 の実測を兼ねます

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; $range = [Uri]::EscapeDataString("'Projects'!1:13"); Invoke-GoogleApi SheetsRead GET "v4/spreadsheets/$($GoogleTest.Req01SpreadsheetId)?ranges=$range&fields=sheets(properties(sheetId,title),data(startRow,startColumn,rowData(values(effectiveValue,userEnteredValue,effectiveFormat(numberFormat)))))"
  ```

#### 列 (`Projects`)

| 列 | 見出し (1 行目) | 書式 (値を入れる前に付ける) |
|---|---|---|
| A | ProjectId | 書式なしテキスト (6 行目のセルだけ、数値のカスタムの表示形式 `000000`) |
| B | Title | 指定しない |
| C | Status | 指定しない |
| D | Amount | 指定しない (7 行目のセルだけ通貨) |
| E | DueDate | 日付 (3 行目のセルだけ書式なしテキスト) |
| F | ContactAt | 日時 |
| G | WorkTime | 2 行目と 6 行目は時刻、3 行目は経過時間 |
| H | Active | チェックボックス (挿入 > チェックボックス。4 行目のセルだけ書式なしテキスト) |
| I | Calc | 指定しない |
| J | (見出しを入れない) | 指定しない |

#### 行 (`Projects`)

「空」は何も入れないセルです。

| 行 | A | B | C | D | E | F | G | H | I | J |
|---|---|---|---|---|---|---|---|---|---|---|
| 2 | `000031` | `本社ビル空調点検` | `進行中` | `15000` | `2026/12/20` | `2026/12/14 9:30:00` | `9:30` | オン | `=D2*2` | 空 |
| 3 | `000032` | `記号 ' " = + & # % の行` | 空 | `0` | 文字の `2026-12-14` | `2026/12/31 23:59:59` | `25:00:00` | オフ | `=1/0` | 空 |
| 4 | `000033` | `1 行目` (Ctrl+Enter で改行) `2 行目` | `=""` | `1234.5678` | 空 | 空 | 空 | 文字の `TRUE` | `=NA()` | 空 |
| 5 | 空 | 空 | 空 | 空 | 空 | 空 | 空 | 空 (チェックボックスも置かない) | 空 | 空 |
| 6 | 数値の `34` (表示は `000034`) | 前後に半角の空白を 1 つずつ付けた `前後に空白` | `完了` | `-500` | `2026/01/01` | `2026/01/01 0:00:00` | `0:00` | オン | `=VLOOKUP("x",A:A,2,FALSE)` | `J の値` |
| 7 | `000035` | `通貨の行` | `進行中` | `8000` (通貨) | `2027/01/10` | 空 | 空 | オフ | 文字の `#N/A` (`'#N/A` と入力) | 空 |
| 8 | `000036` | `大きい数の行` | `進行中` | `1234567890123456789` | 空 | 空 | 空 | オフ | `=D8*2` | 空 |
| 9 | `000037` | B9 と C9 を結合して `結合したセル` | (結合) | 空 | `2026/11/30` | 空 | 空 | オフ | `=D9*2` | 空 |
| 10〜12 | 空 | | | | | | | | | |
| 13 | `注記: ここから下は使わない` | 空 | | | | | | | | |

入れた後、画面にどう見えているか (エラーの文字・日付の表示・先頭ゼロ) も控えます。API の値と比べる基準になります。

#### `Requests`

1 行目に見出し `OperationId`・`ProjectId`・`Title`・`Status`・`Amount`・`RequestDate`、データは 3.7 の `Requests` と同じ 2 行。追記 (REQ-01 の C) の相手です。

### 3.7 Live 用のタブ (`ClbLive`)

モックの初期データ (`Source/GoogleWorkspace.Mock/mock-data.json`) と同じ見出しと行にします。`Live/` のテストは、モックのテストと同じモジュールのデザインで実物を読み書きします。

- **担当者に聞くこと**: なし
- **担当者が画面でやること**: 下の表のとおりに入れる。`ProjectId` の列 (`Projects` の A 列・`Requests` の B 列) は、先に書式なしテキストにする。日付の列は日付の書式にする
- **Claude Code がやること**: なし
- **確かめ方**: 3.8

`Projects`

| ProjectId | Name | Owner | Status | Amount | DueDate |
|---|---|---|---|---|---|
| `000031` | 本社ビル空調点検 | U01 | 進行中 | 15000 | 2026/12/20 |
| `000032` | 倉庫照明交換 | U01 | 進行中 | 0 | 2027/01/10 |
| `000033` | 支店防火設備点検 | U02 | 完了 | 8000 | 2026/11/30 |

`Requests`

| OperationId | ProjectId | Title | Status | Amount | RequestDate |
|---|---|---|---|---|---|
| demo-op-0001 | `000031` | 見積依頼 | 新規 | 5000 | 2026/12/01 |
| demo-op-0002 | `000033` | 報告書提出 | 完了 | 3000 | 2026/12/05 |

`Live/` のテストが足す行はキーが `clb-live-` で始まり、テストの最後に消えます。上の行は消えません。

### 3.8 コネクターの要求で確かめる

- **担当者に聞くこと**: なし
- **担当者が画面でやること**: なし
- **Claude Code がやること**: 5 章のファイルの ID が埋まっていることを確かめる。下の順に流す
- **確かめ方**: 読み出しだけの `Live/` のテストが成功する

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; Set-GoogleTestEnvironment
  cd Source
  $env:MSBUILDDISABLENODEREUSE = '1'; dotnet build Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test -m:1
  dotnet test Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test --no-build --filter "FullyQualifiedName~.Live."
  dotnet build-server shutdown
  ```

  - この段階で動くのは読み出しの 2 件です。書き込みの 1 件は `Set-GoogleTestEnvironment -AllowWrite` にしてから流します (6 章の順で、目印の実測の後)
  - 環境変数が無ければ、失敗ではなく Ignore になります
  - **通らない所があっても、テストを直しません。** 原因を実測で確かめ、コネクターを直します ([TODO.md](TODO.md) の 1)

ここまでで、Sheets の側は REQ-01 の実測と `Live/` のテストの相手にできます。

### 3.9 後で足すもの (任意)

その項目を確かめるときにだけ足します。

| 足すもの | 確かめること | REQ-01 |
|---|---|---|
| サービス アカウントに共有していないブック | 共有が無いときの応答 (403 か 404 か) | 6 |
| 閲覧者で共有したブック (か、別のサービス アカウント) | 読めて書けないこと・書き込みを断る応答 | 6・38 |
| 同じプロジェクトの別のサービス アカウント | `visibility: PROJECT` の目印が見えるか | 27・70 |
| 保護した範囲・入力規則のある列 | 書き込みの応答 | 38 |
| 5,000 行 × 20 列のタブ | 応答の大きさと時間 | 17・64 |

## 4. 構築の手順 (Chat)

3 章の組織とプロジェクトに足します。**この章は、3 章より根拠が薄いです。** 進めながら書き足します。Chat アプリの設定で何が必須か (対話の受け口が要るか) は、それ自体が REQ-01 の 55 の実測の対象です。

- **担当者に聞くこと**: Chat アプリの名前、テスト用のスペースの名前
- **担当者が画面でやること**:
  1. 3.3 のプロジェクトで `Google Chat API` を有効にする
  2. Google Chat API の「構成」で、Chat アプリの名前・アイコン・説明を入れ、公開する相手を検証用の利用者に限る。接続の設定 (受け口) を空のまま保存できるかを見る (55)
  3. サービス アカウント `clb-chat-test` と JSON の鍵を作り、鍵を `$HOME\.clb-google-test\keys\chat.json` に置く
  4. 利用者 A が、Chat でアプリを検索して追加し、アプリとの DM を開く。利用者 B は追加しない
  5. テスト用のスペースを作り、アプリを追加する。スペースの ID (`spaces/...`) を控える
  6. 利用者 A の `users/数字` を調べる。調べ方は決まっていません (REQ-01 の 48。03 の案は、管理者が Directory API で引く・アプリが受けた対話のイベントから取る)
- **Claude Code がやること**: 5 章のファイルの `ChatSpace`・`ChatUser` に書く
- **確かめ方**: Chat 用の鍵でトークンが取れ、利用者 A との DM が引けること (REQ-01 の 46 の実測を兼ねる)

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; Invoke-GoogleApi Chat GET "v1/spaces:findDirectMessage?name=$($GoogleTest.ChatUser)"
  ```

Chat の `Live/` のテストは、流すたびにテスト用のスペースへ 1 件投稿します (消す口が無いので残ります)。`Set-GoogleTestEnvironment -AllowSend` にしてから流します。

## 5. 接続情報の置き方

接続情報は**リポジトリの外**のフォルダ `$HOME\.clb-google-test\` に置きます。

| 場所 | 内容 | 秘密 |
|---|---|---|
| `GoogleTest.ps1` | ブックの ID・タブの ID・スペースと利用者の ID・鍵のファイルのパス。Claude Code が書き込んでよいのはこのファイル | |
| `keys\sheets.json`・`keys\chat.json` | サービス アカウントの JSON の鍵。担当者が置く。**Claude Code は開かない** | ○ |
| `REQ-01\` | 実測の生の記録 (要求と応答) | (ID が入る) |

Microsoft 365 のときとの違い: 秘密は鍵のファイルにあり、PowerShell のセッションに入力する値がありません。
このため、Claude Code はコマンドごとに `GoogleTest.ps1` を読み込めば足り、環境変数を受け継ぐために CLI から起動し直す必要は無い見込みです (デスクトップ アプリの会話でも同じ。まだ試していません)。
代わりに、鍵が平文のファイルとして PC に残ります。検証を終えたら、鍵をコンソールのサービス アカウントの鍵の一覧とファイルの両方から消します。

### 環境変数

`Set-GoogleTestEnvironment` が、実行した PowerShell のプロセスにだけ入れます。名前は `Live/` のテストが読む名前です。

| 環境変数 | 内容 |
|---|---|
| `ConnectionStrings__GoogleSheetsLive` | コネクターの接続文字列の全体 (Live 用のブック。鍵はパスで指す) |
| `GoogleWorkspaceTest__AllowWrite` | `1` のとき、行の追加・更新・削除のテストも動く (`-AllowWrite`。接続文字列も `AllowWrite=true` になる) |
| `GoogleWorkspaceTest__ChatKeyFile`・`GoogleWorkspaceTest__ChatSpace` | Chat の投稿のテストの鍵とスペース |
| `GoogleWorkspaceTest__AllowSend` | `1` のとき、Chat へ投稿するテストも動く (`-AllowSend`) |

### ひな形 (`$HOME\.clb-google-test\GoogleTest.ps1`)

`<...>` を埋めます。分かった順に埋めればよく、まだ分からない値は `<...>` のままで構いません。
トークンを取る所と要求を送る所は、このリポジトリのモックを相手に動かして確かめてあります (2026-12-16。JWT の署名は公開鍵で検証)。実物の Google では、まだ動かしていません。

```powershell
# リポジトリの外に置く。鍵の中身はこのファイルに書かない (鍵は keys フォルダの JSON のファイル。Claude Code は開かない)
$GoogleTest = @{
    SheetsKeyFile      = "$HOME\.clb-google-test\keys\sheets.json"
    ChatKeyFile        = "$HOME\.clb-google-test\keys\chat.json"
    Req01SpreadsheetId = '<実測用のブックの ID>'
    Req01Sheets        = '<Projects:タブの ID,Requests:タブの ID>'
    LiveSpreadsheetId  = '<Live 用のブックの ID>'
    LiveSheets         = '<Projects:タブの ID:ProjectId,Requests:タブの ID:OperationId>'
    ChatSpace          = '<spaces/...>'
    ChatUser           = '<users/数字>'
    TokenUrl           = 'https://oauth2.googleapis.com/token'
    SheetsUrl          = 'https://sheets.googleapis.com/'
    ChatUrl            = 'https://chat.googleapis.com/'
}
# 実測用のタブの ID を名前で引けるようにする (例 $GoogleTest.Req01SheetIds.Projects)
$GoogleTest.Req01SheetIds = @{}
& { foreach ($pair in $GoogleTest.Req01Sheets.Split(',')) { $name, $id = $pair.Split(':'); if ($id) { $GoogleTest.Req01SheetIds[$name] = $id } } }

# Live/ のテストと Example が読む環境変数を、この PowerShell のプロセスにだけ入れる (値は表示しない)。
# -AllowWrite で行の追加・更新・削除のテスト、-AllowSend で Chat への投稿のテストも動く
function Set-GoogleTestEnvironment([switch]$AllowWrite, [switch]$AllowSend) {
    $b = [System.Data.Common.DbConnectionStringBuilder]::new()
    $b['Provider'] = 'GoogleSheets'
    $b['SpreadsheetId'] = $GoogleTest.LiveSpreadsheetId
    $b['Sheets'] = $GoogleTest.LiveSheets
    $b['ServiceAccountKeyFile'] = $GoogleTest.SheetsKeyFile
    $b['AllowWrite'] = if ($AllowWrite) { 'true' } else { 'false' }
    $env:ConnectionStrings__GoogleSheetsLive = $b.ConnectionString
    $env:GoogleWorkspaceTest__AllowWrite = if ($AllowWrite) { '1' } else { $null }
    $env:GoogleWorkspaceTest__ChatKeyFile = $GoogleTest.ChatKeyFile
    $env:GoogleWorkspaceTest__ChatSpace = $GoogleTest.ChatSpace
    $env:GoogleWorkspaceTest__AllowSend = if ($AllowSend) { '1' } else { $null }
    Write-Host '設定しました (値は表示しません)。'
}

function ConvertTo-GoogleBase64Url([byte[]]$Bytes) {
    [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

# サービス アカウントの鍵で署名した JWT (コネクターと同じ形) を作る。鍵は表示しない
function New-GoogleAssertion([ValidateSet('SheetsRead', 'Sheets', 'Chat')][string]$As) {
    $keyFile, $scope = switch ($As) {
        'SheetsRead' { $GoogleTest.SheetsKeyFile, 'https://www.googleapis.com/auth/spreadsheets.readonly' }
        'Sheets' { $GoogleTest.SheetsKeyFile, 'https://www.googleapis.com/auth/spreadsheets' }
        'Chat' { $GoogleTest.ChatKeyFile, 'https://www.googleapis.com/auth/chat.bot' }
    }
    if (-not (Test-Path -LiteralPath $keyFile)) { throw "$As の鍵のファイルがありません。担当者が鍵を置いたかを確かめてください (場所は GoogleTest.ps1 の先頭)。" }
    $key = Get-Content -LiteralPath $keyFile -Raw | ConvertFrom-Json
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    $header = ConvertTo-GoogleBase64Url ([Text.Encoding]::UTF8.GetBytes('{"alg":"RS256","typ":"JWT"}'))
    $claims = [ordered]@{ iss = $key.client_email; scope = $scope; aud = $GoogleTest.TokenUrl; iat = $now; exp = $now + 3600 } | ConvertTo-Json -Compress
    $unsigned = "$header.$(ConvertTo-GoogleBase64Url ([Text.Encoding]::UTF8.GetBytes($claims)))"
    $rsa = [Security.Cryptography.RSA]::Create()
    try {
        $rsa.ImportFromPem($key.private_key)
        $signature = $rsa.SignData([Text.Encoding]::ASCII.GetBytes($unsigned), [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    }
    finally { $rsa.Dispose() }
    "$unsigned.$(ConvertTo-GoogleBase64Url $signature)"
}

function Get-GoogleToken([ValidateSet('SheetsRead', 'Sheets', 'Chat')][string]$As) {
    $body = @{ grant_type = 'urn:ietf:params:oauth:grant-type:jwt-bearer'; assertion = (New-GoogleAssertion $As) }
    (Invoke-RestMethod -Method Post -Uri $GoogleTest.TokenUrl -Body $body).access_token
}

# Claude Code が使う。Path は API の URL からの相対 (例 'v4/spreadsheets/...')。応答のステータスと本文だけを出す (トークンは出さない)。
# -ShowHeaders で応答のヘッダーも出す (Retry-After などを見るとき)
function Invoke-GoogleApi([ValidateSet('SheetsRead', 'Sheets', 'Chat')][string]$As, [string]$Method, [string]$Path, [string]$Body, [switch]$ShowHeaders) {
    $base = if ($As -eq 'Chat') { $GoogleTest.ChatUrl } else { $GoogleTest.SheetsUrl }
    $params = @{
        Method             = $Method
        Uri                = $base.TrimEnd('/') + '/' + $Path.TrimStart('/')
        Headers            = @{ Authorization = "Bearer $(Get-GoogleToken $As)"; Accept = 'application/json' }
        SkipHttpErrorCheck = $true
    }
    if ($Body) { $params.Body = [System.Text.Encoding]::UTF8.GetBytes($Body); $params.ContentType = 'application/json' }
    $r = Invoke-WebRequest @params
    "HTTP $($r.StatusCode)"
    if ($ShowHeaders) { foreach ($h in $r.Headers.GetEnumerator()) { "$($h.Key): $($h.Value -join ', ')" } }
    $r.Content
}
```

使い方:

- Claude Code のコマンドは毎回新しいシェルで動くので、使うたびに `. "$HOME\.clb-google-test\GoogleTest.ps1"` で読み込みます。`Live/` のテストを流すときは、同じコマンドの中で `Set-GoogleTestEnvironment` を呼びます
- `Invoke-GoogleApi` の `As` は、`SheetsRead` (読み取りのスコープ)・`Sheets` (読み書きのスコープ)・`Chat` です。読むだけの要求は `SheetsRead` で送ります (読み取りのスコープで通るかも実測の対象。REQ-01 の 35・65)
- 範囲 (`'Projects'!A1:F10` など) は `[Uri]::EscapeDataString(...)` で包んでから URL に入れます
- PowerShell の二重引用符の中の `$` は変数として読まれます。JSON の本文は、ハッシュテーブルを `ConvertTo-Json -Depth 10` で作ると安全です
- `Invoke-GoogleApi` の応答の本文には ID が入ります。会話で見るのは構いませんが、リポジトリのファイルには貼りません (6 章)

## 6. 最初に確かめること

想定と違うと作りが変わるものから確かめます。行を変える要求は、実測用のタブを複製した使い捨てのタブに送ります。

| 順 | 確かめること | REQ-01 | 相手 |
|---|---|---|---|
| 1 | タブの一覧の形・タブの ID が 0 のときの `sheetId` | 1・2 | 3.5 の確かめ方 |
| 2 | グリッドの読み出しの形 (`startRow`・`startColumn`・空の行・末尾の空のセル・`errorValue`・日付と真偽の入り方) | 61〜63・65 | `ClbReq01` の `Projects` |
| 3 | 列の型の推定に使う `numberFormat.type`・数式の見え方 | 13・14 | 同上 |
| 4 | 目印を付ける・読む・書く・外す (応答の形・`null` で列を飛ばせるか・0 件のとき) | 66〜68・71・29・30 | 使い捨てのタブ |
| 5 | 目印が行と一緒に動くか (担当者が画面で行を挿入・並べ替え・削除し、その前後に目印を引く) | 28・69 | 使い捨てのタブ |
| 6 | 追記の位置と `updatedRows`・`RAW` の保存のされ方 | 19・20・22 | 使い捨てのタブ |
| 7 | `Live/` の書き込みのテスト (`-AllowWrite`) | | `ClbLive` |
| 8 | エラーの応答の形・認証の失敗の形 | 6・41・42・56 | 3.9 で足したもの |
| 9 | Chat (DM・`requestId`・`messageId`) | 46・49・50 | 4 章の後 |

ほかの項目は、その後に番号の順で確かめます。Example を実物につないで画面で確かめるのは、7 の後です ([Example.md](Example.md))。

実測で送る要求をまとめた検証キットは、まだありません (用意を [REQ-01-PreparationRequest.md](REQ-01-PreparationRequest.md) で頼んでいる)。届くまでは、REQ-01 の各項目の要求を Claude Code が `Invoke-GoogleApi` で送ります。

### 記録

- 1 件ごとに、REQ-01 の番号・日付・「実測」の別・要求 (メソッド・URL・本文)・応答 (ステータス・本文) を記録します。生の応答はリポジトリの外 (`$HOME\.clb-google-test\REQ-01\`) に置きます
- リポジトリの文書に貼るときは、ID・名前を伏せます (REQ-01 の「回答の形」の置き換え: `<spreadsheet-id>`・`users/000000000000000000001`・`example.com` など)。同じ値には同じ伏せ字を当てます。`Authorization` ヘッダー・トークン・鍵は書きません
- 記録は「実物で確かめたこと」「公開資料で前提どおりと分かったこと」「まだ見ていないこと」を分けて書きます
- 前提と違った所は、担当者に伝えてから CLAUDE.md と TODO.md に番号で反映し、コード・モック・文書を直す作業に移ります

## 7. つまずく所

公開資料とリポジトリの文書の読みだけです (実物では、まだどれにも出会っていません)。実物で出会ったものは、ここに足してください。
組織の設定でつまずく所 (鍵のポリシー・組織の外への共有・Chat アプリの公開) は、このコネクターの利用者も同じ所でぶつかります。変えた設定と手順を記録して、利用者向けの文書の材料にします。

### 契約とアカウント

- 試用が終わると、自動で有料に移ります。試用の終わる日は「進み具合」に書いてあります。続けないと決めたら、その日より前に解約します (8 章)
- 年間プランで申し込んでしまうと、1 年の契約になります。申し込みの直後に、管理コンソールでプランを確かめます (3.2)
- 会社のアカウントでログインしたブラウザーで操作すると、会社の組織に作ってしまいます。作ったものが検証用の組織に無いときは、まずログインしているアカウントを確かめます
- ドメインの所有権の確認は、DNS の反映を待つことがあります。待っている間は、3.1 と 5 章のひな形の用意までを進めます

### プロジェクトと鍵

- 組織に属するプロジェクトでは、サービス アカウントの鍵の作成が組織のポリシー (`iam.disableServiceAccountKeyCreation`) で止められていることがあります。新しく作った組織では、既定で止められている可能性があります。
  コネクターは鍵での認証しか持っていないので、検証用の組織では、管理者 (利用者 B) がこのプロジェクトについてポリシーを外します (組織のポリシーを変えるロールが要る見込み。確かめていません)。
  外した手順は、利用者向けの文書 ([GoogleSheets.md](GoogleSheets.md) の「準備」) の材料になるので記録します
- API を有効にしていないプロジェクトの鍵で呼ぶと 403 になる見込みです (REQ-01 の 44)。応答を記録します
- PC の時計がずれていると、JWT が断られることがあります (REQ-01 の 40)

### ブックとタブ

- ブックの共有は、サービス アカウントのメールアドレスに対して行います。サービス アカウントのメールアドレスは組織のドメインの外なので、組織の外への共有を禁じている設定では共有できないことがあります (REQ-01 の 45)。
  検証用の組織で共有できなければ、管理コンソールの共有の設定を見ます。設定を変えたら、変えた内容を記録します
- ブックの ID (URL の `/d/` の後) と、タブの ID (`#gid=` の後) は別の値です。接続文字列の `Sheets` に書くのはタブの ID です
- 書式なしテキストにする前に入れた `000031` は、数値の 31 になります。入れ直すときは、書式を付けてから入れます
- タブを消して作り直すと、タブの ID が変わります (REQ-01 の 3)。5 章のファイルの ID を直します
- 実測用の `Projects` は、コネクターでは読めません (見出しの無い列に値がある・エラーのセルがある)。コネクターでつなぐのは Live 用のブックです

### Chat

- 利用者がアプリとの DM を開いていないと、DM を引けません (コネクターは `DirectMessageNotFound` で失敗にし、共有スペースへ回しません)
- スペースへの投稿は、アプリをそのスペースに追加してからです
- 投稿は消せません。テスト用のスペースにだけ送ります

## 8. 検証を終えたら

環境を残すか解約するかは、担当者が決めます (2 章「担当者が先に決めること」)。どちらの場合も、鍵は消します。

- **鍵を消す**: Google Cloud コンソールのサービス アカウントの鍵の一覧から消し、`$HOME\.clb-google-test\keys\` のファイルも消す。鍵は平文のファイルなので、使わない間は残さない
- **解約する場合**: 管理コンソールで Google Workspace のサブスクリプションを解約する。課金が止まったことを、お支払いの画面で確かめる。ドメインを続けて持つかどうかも決める (持たないなら、ドメインの自動の更新を止める)
- **残す場合**: 毎月の費用がかかり続けることと、誰が管理者のアカウントを持つかを、リポジトリの外に記録する。次に使うときは、鍵を作り直す
- 実測の生の記録 (`$HOME\.clb-google-test\REQ-01\`) は、リポジトリの文書に伏せ字で反映し終えたかを確かめてから、残すか消すかを決める
- この文書の「進み具合」に、解約した日 (か、残すと決めた日) を書く

## 9. 守ること

- **公開リポジトリです。** 検証用のドメイン名・ブックの ID・タブの ID・プロジェクトの ID・サービス アカウントのメールアドレス・鍵・トークン・接続文字列・利用者の名前と ID・スペースの ID の実物を、コード・テスト・文書・コミット・ログに入れません (例は作り物)
- 実物の値を置くのは、リポジトリの外 (`$HOME\.clb-google-test\`) だけです
- 業務のデータのあるブック・プロジェクト・スペースを使いません。書き込みは検証用のブックとテスト用のスペースにだけ送ります
- 実物で確かめていないことを「確認済み」と書きません
