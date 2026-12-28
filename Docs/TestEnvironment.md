# テスト環境 (実物の Google) の作り方

実物の Google に、このコネクターを確かめるための環境を一から作る手順です。
範囲は「会社の Google Workspace の組織の中に、検証用の Google Cloud のプロジェクト・サービス アカウント・スプレッドシート・Chat の準備を作り、
調査の依頼書 [04-GoogleWorkspace-ResearchRequest.md](04-GoogleWorkspace-ResearchRequest.md) (以下 REQ-01) の実測と、実物を相手にしたテスト (`Live/`) の相手にできる状態にする」までです。

この文書は Claude Code が読んで、担当者と会話しながら進めるためのものです。人が読んで手で進めることもできます。
作りは Microsoft 365 のコネクター (`Codeer.LowCode.Blazor.Connectors.M365`) の `Docs/TestEnvironment.md` に合わせてあります。
REQ-01 への公開資料による回答は [05-GoogleWorkspace-REQ-01.md](05-GoogleWorkspace-REQ-01.md)、実測で送る要求は検証キット [GoogleWorkspace-REQ-01.http](GoogleWorkspace-REQ-01.http) です。

> この手順は、会社の Google Workspace の組織で一通り通してあります。「公開資料の読み」「確かめていない」と書いてある所は、実物で見ていません。
> 違っている所に出会ったら、この文書を直します。

**環境は、いまもそのまま使える状態で残してあります。** 何があるかは 8 章「いまの環境」です。作り直さずに `Live/` のテストを流すだけなら、5 章と 3.8 で足ります。

| 知りたいこと | 文書 |
|---|---|
| 実物の Google がどう答えるか (章別) | [VerifiedBehavior.md](VerifiedBehavior.md) |
| 送った要求と応答の細部 (行った順) | [Details/TestResults.md](Details/TestResults.md) |
| 環境をいつ作り、何を片付けたか | [Details/EnvironmentLog.md](Details/EnvironmentLog.md) |
| REQ-01 の項目ごとの扱い・残りを進めるときの準備 | [Details/Req01Status.md](Details/Req01Status.md) |

## Claude Code の進め方

- 最初に、どこまで済んでいるかを担当者に聞きます。済んだ手順は「確かめ方」だけを実行して、通れば次へ進みます
- 手順は上から順に進めます。各手順の「確かめ方」が通ってから次へ進みます。通らなければ先へ進まず、7 章「つまずく所」を見て担当者と相談します
- 画面の操作は担当者がします。画面の項目名・場所が文書と違う、または分からないときは、担当者に見えているものを聞いて合わせます。推測で設定を進めません
- 秘密 (サービス アカウントの鍵・アクセス トークン) は、担当者に聞かず、会話に貼らせず、表示しません。鍵のファイルを開きません (読むのは 5 章のスクリプトの中だけ)
- スプレッドシートの ID・サービス アカウントのメールアドレス・利用者の ID・スペースの ID の実物は、リポジトリのファイル・コミット・ログに書きません。書いてよいのはリポジトリの外の設定ファイル (5 章) だけです
- 書き込みの要求は、この手順で作った検証用のブックと、テスト用のスペースにだけ送ります
- REQ-01 の要求は、検証キットの番号で送ります (5 章の `Invoke-GoogleKit`)。キットのファイルは書き換えません (実物の ID は 5 章のファイルに置く)
- 管理者の権限が要る操作は、担当者が会社の管理者に頼みます。Claude Code は、頼む内容 (何を・なぜ・どの範囲で・いつ戻すか) を文にして渡します。組織の設定を広げる回避の方法を勧めません
- この手順で分かった Google の挙動 (前提と違った所) は、担当者に伝えてから、[VerifiedBehavior.md](VerifiedBehavior.md) の当てはまる章と [TODO.md](TODO.md) に反映します。
  コードを直すときは、コード・モック・文書の 3 か所を揃えます (CLAUDE.md の決め)

## 1. この環境でできるようになること

| できること | 内容 | いつ |
|---|---|---|
| REQ-01 の実測 | 検証キットの要求を 1 つずつ送り、公開資料の読みで置いた前提を実物で確かめる | 3 章が済んだら (Sheets)。Chat は 4 章の後 |
| 実物を相手にしたテスト (`Live/`) | 環境変数 (5 章) があれば、Live 用のブックに行を入れて読み書きを確かめ、最後に消す。無い環境では飛ばされる | 3 章が済んだら |
| Example の実物接続 | サンプルのアプリを実物のブックにつないで、画面で動かす ([Example.md](Example.md)) | `Live/` の後 |

環境が無くても動くもの: モックと偽物の HTTP を相手にした自動テストと、ビルド。
モックの応答の形は、実測した所は実物に合わせてあり、残りは公開資料の読みです。まだ見ていない要求に実物がどう答えるかは、この環境で初めて分かります。

## 2. 要るもの

Sheets と Chat を、**会社で使っている Google Workspace の組織**の中に作ります。
検証用のプロジェクト・ブック・Chat アプリを足すだけなので、ふつうの利用者に見えるものはほとんどありません。
代わりに、管理者の権限が要る所は会社の管理者に頼むことになり、組織の設定を切り替えないと確かめられない項目は確かめられません。

### 会社の Google Workspace の組織

- 担当者の会社のアカウント (Google スプレッドシート・Google Chat・Google Cloud コンソールを使えること)
- 会社の管理者の協力。どこで要るかは 3.2 の表です。**組織の設定は、検証のために広げません** (例外を足してもらうときは、検証用のプロジェクトだけに限る)
- 利用者は 2 人です。実在の社員のアカウントを使うので、名前と ID をリポジトリに書きません

  | 利用者 | 役目 | 誰を使うか |
  |---|---|---|
  | 利用者 A | Chat の DM の宛先。Chat アプリを自分で追加する | 担当者本人でよい |
  | 利用者 B | Chat アプリを追加しない対照 (DM を引けないことを確かめる。投稿は届かない) | 検証用のダミーの利用者。無ければ、協力してくれる社員 1 人 (本人に断ってから ID を使う) |

  テスト用のアカウントを足す場合は、管理者がアカウントを作り、ライセンスの費用がかかります

#### 会社の組織を使うときの注意

- **業務のデータに触れません。** サービス アカウントが読めるのは、共有したブックだけです。検証用に新しく作ったブックだけを共有します。業務のブック・業務のスペースを、サービス アカウントと Chat アプリに共有・追加しません
- **会社の実物の値が応答に出ます** (会社のドメイン名・社員の ID とメールアドレス)。リポジトリの文書に貼るときの伏せ字 (6 章「記録」) を、1 件ずつ確かめます
- **本番の組織に、長く使える鍵を作ることになります。** 会社の方針で認められるかを、作る前に管理者に確かめます (3.2)。鍵は検証が終わったら消します (8 章)
- 作るものには、検証用と分かる名前を付けます (プロジェクト・サービス アカウント・ブック・Chat アプリ・スペース)。片付けるときに、業務のものと取り違えないためです
- 組織の設定を切り替えないと確かめられない項目 (組織の外への共有を禁じたときの応答など。REQ-01 の 45) は、確かめません。「確認できず」として、理由と一緒に記録します
- 会社の組織は設定が積み重なっているので、ここで通ったこと・止められたことが、ほかの組織でも同じとは限りません。記録には「会社の組織の設定での結果」と書きます

### Google Cloud

- プロジェクトは、会社の組織の中に、検証用のものを 1 つ作ります (Sheets と Chat で共用)。業務で使っているプロジェクトは使いません
- Sheets API と Chat API そのものに追加の料金は無い、というのが [03-GoogleWorkspace-Test.md](03-GoogleWorkspace-Test.md) の読みです (確かめていません)。会社の組織では、プロジェクトの作成と API の有効化で請求先アカウントを求められず、無いまま読み書きできました

### 担当者の PC

- PowerShell 7 (5 章のひな形が使う。Windows に最初から入っている 5.1 では動きません)・.NET 8 と .NET 10 の SDK・Visual Studio (ビルドの手順は [Handover.md](Handover.md) の「準備」)
- 画面の操作用のブラウザー。会社のアカウントでログインして操作します (個人の Google アカウントと取り違えない)

### 担当者が先に決めること

| 決めること | 例・既定 |
|---|---|
| 管理者の権限が要る所を、誰が行うか | 担当者が自分で行う (検証のために特権管理者の権限をもらっている)。権限を持っていても、組織の設定は検証のために広げない。特権管理者でなければできない操作は無い見込み (8 章) |
| 本番の組織に鍵を作ってよいか | 作ってよい (担当者が確かめた) |
| 利用者 A・B に誰を使うか | A は担当者本人、B はもとからあるダミーの利用者 |
| Google Cloud のプロジェクトの名前 | `clb-google-test` (検証用と分かる名前) |
| 検証の後、プロジェクトを残すか消すか | 残す (保守と、今後の機能の追加 ([TODO.md](TODO.md) の 3 の BigQuery など) のため。Live 用のブックも残す) |
| 接続情報と鍵を置くフォルダ | `$HOME\.clb-google-test\` (リポジトリの外) |
| 実測の生の記録を置く場所 | `$HOME\.clb-google-test\REQ-01\` (リポジトリの外) |

## 3. 構築の手順 (準備・プロジェクト・Sheets)

管理者への確認を済ませてからプロジェクトを作り、Sheets の側を先に仕上げます。Chat は 4 章で、同じプロジェクトに足します。
サービス アカウントとブックは、役目ごとに分けます。

| 作るもの (名前の例) | 使い道 |
|---|---|
| サービス アカウント `clb-sheets-test` | コネクター・`Live/` のテスト・REQ-01 の実測。プロジェクトのロールは付けない。ブックを編集者で共有する |
| ブック `ClbReq01` (実測用) | REQ-01 の「実測用のスプレッドシート」のとおりに、**画面で**値を入れる。検証キットの `@book`。タブは `Projects`・`Requests`・`Lab`。コネクターではつながない (見出しの無い列・エラーのセルがあり、コネクターは例外にする) |
| ブック `ClbLive` (Live 用) | モック (`mock-data.json`) と同じ見出しのタブ 2 つ。`Live/` のテストと Example の相手 |

- 実測用と Live 用を分けるのは、画面で入れた値の基準を、テストの書き込みで崩さないためです
- 行を変える実測 (追記の位置・目印) は、検証専用の空のタブ **`Lab`** で行います (検証キットの決め)。`Projects` は読むだけ、`Requests` には `clb-live-` で始まる行を足して最後に消します
- 5,000 行のタブ `Load`・ブックのコピー・読み取りだけの共有・別のサービス アカウント・共有していないブックは、その項目を確かめるときに足します (3.9)

### 3.1 リポジトリの状態を確かめる

- **担当者に聞くこと**: どこまで済んでいるか (管理者への確認・プロジェクト・サービス アカウント・ブック)
- **担当者が画面でやること**: なし
- **Claude Code がやること**: `git status` と `git log -5` を見て、未コミットの変更があれば担当者に伝える (触らない)。モック相手のテストを流す ([CLAUDE.md](../CLAUDE.md) の「ビルド・テスト」)
- **確かめ方**: `.Test` が全部成功する (Live は Ignore)

### 3.2 会社の組織での準備 (管理者への確認)

管理者の権限が要るかどうかは、会社の組織の設定で決まります。下の表はどれも「設定によっては要る」もので、必ず要ると分かっているものはありません (公開資料の読み。確かめていません)。
先に管理者に聞いておくと、途中で止まらずに済みます。

担当者が特権管理者の権限を持っているときは、下の「管理者に頼む」を担当者が自分で行います。
そのときも、まず今の設定を見るだけにして、変えるのは検証用のプロジェクトに限った例外だけにします (変えた内容と日付を 7 章に書く)。
Google Cloud の側 (組織のポリシー) は、Workspace の管理者の役割とは別に、Google Cloud の組織の役割が要ることがあります (確かめていません。足りないと表示されたら、その文言を記録する)。

| 場面 | 管理者が要るのは | 頼む内容 |
|---|---|---|
| プロジェクトを作る (3.3) | 利用者がプロジェクトを作る権限を、組織で外しているとき | 検証用のプロジェクトを 1 つ作ってもらう (か、作る権限を付けてもらう)。会社の組織では外していない (8 章の「特権管理者の権限を返した後」) |
| サービス アカウントの鍵を作る (3.4・4 章) | 組織のポリシー (`iam.disableServiceAccountKeyCreation`) で鍵の作成を止めているとき | 検証用のプロジェクトだけを例外にしてもらう。本番の組織に鍵を作ってよいかも、ここで確かめる |
| ブックをサービス アカウントに共有する (3.5) | 組織の外への共有を禁じているか、許可したドメインに限っているとき | 設定を確かめてもらう。**許可したドメインに限る設定では、サービス アカウントを通せない可能性があります** (7 章) |
| Chat アプリを追加する (4 章) | 利用者による Chat アプリの追加を許していないとき | 検証用のアプリを使えるようにしてもらう |
| テスト用の利用者を足す | 足すと決めたとき | アカウントの作成とライセンス |

- 管理者の権限が要らない見込みのもの: API を有効にする・サービス アカウントを作る・Chat アプリを構成する (どれもプロジェクトのオーナーの操作)、ブックを作る、要求を送る、テストを流す
- Microsoft 365 の「管理者の同意」にあたる操作はありません。サービス アカウントが読めるのは、共有されたブックだけです
- Chat アプリの投稿 (スコープ `chat.bot`) と、利用者の `users/数字` を調べること (4 章) にも、管理者の承認は要りません

手順:

- **担当者に聞くこと**: 担当者が管理者の権限を持っているか、持っていなければ誰に頼むか。利用者 A・B に誰を使うか
- **担当者が画面でやること**: 上の表を管理者に見せて、当てはまる行があるかを聞く。本番の組織に鍵を作ってよいかの返事をもらう
- **Claude Code がやること**: 管理者に頼む内容を、頼むつど文にして渡す (何を・なぜ・どの範囲で・いつ戻すか)。分かった設定を 7 章に書く (設定の内容だけ。名前は書かない)
- **確かめ方**: 鍵を作ってよいという返事がある。表のほかの行は、その手順で実際に試して確かめる (通らなければ、そこで管理者に頼む)

### 3.3 Google Cloud のプロジェクトと Sheets API

- **担当者に聞くこと**: プロジェクトの名前
- **担当者が画面でやること**:
  1. 会社のアカウントで Google Cloud コンソールに入り、検証用のプロジェクトを作る (作る画面の「組織」が会社のドメインになっていることを確かめる。「組織なし」にしない)。作れなければ、管理者に頼む (3.2 の表)。請求先アカウントを求められたら、結ばずに進められるかを見て、担当者と相談する
  2. API とサービス > ライブラリ で `Google Sheets API` を有効にする (`Google Drive API` は要らない。コネクターは ID を指定して Sheets API だけを呼ぶ)
- **Claude Code がやること**: 5 章のひな形のファイルをリポジトリの外に作る (`keys`・`REQ-01` のフォルダも)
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
  1. Google スプレッドシートで、空のブックを 2 つ、新しく作る (`ClbReq01`・`ClbLive`。担当者のマイドライブに置く。業務のブックを使わない・業務のデータを入れない)
  2. それぞれ、ファイル > 設定 で、言語と地域を 日本、タイムゾーンを (GMT+09:00) 東京 にする (REQ-01 の「実測用のスプレッドシート」)
  3. それぞれ、**最初からあるタブの名前を `Projects` に変え** (作り直さない。タブの ID が 0 のタブを残すため。REQ-01 の 2)、タブを 1 つ足して `Requests` にする。`ClbReq01` には、空のタブ `Lab` も足す (何も入れない)
  4. それぞれ、共有 から、サービス アカウントのメールアドレスを **編集者** で足す (通知のメールは送らなくてよい)
  5. ブックの ID (URL の `/d/` と `/edit` の間) と、タブの ID (タブを開いたときの URL の `#gid=` の後の数字) を控える。**ブックの ID とタブの ID を取り違えない**
- **Claude Code がやること**: 担当者から聞いた ID を、5 章のファイルの `Req01SpreadsheetId`・`Req01Sheets`・`LiveSpreadsheetId`・`LiveSheets` に書く
- **確かめ方**: 2 つのブックで、タブの一覧が 200 で返り、`timeZone` が `Asia/Tokyo`、タブが揃っていること (`ClbReq01` は 3 つ、`ClbLive` は 2 つ)。この要求は REQ-01 の 1・2 の実測を兼ねます (タブの ID が 0 のタブで `sheetId` が省かれるかを見る)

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
| G | WorkTime | 2 行目と 6 行目は時刻 (メニューの表示は「時間」)、3 行目は経過時間 |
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

入れた後、画面にどう見えているか (エラーの文字・日付の表示・先頭ゼロ) も控えます。API の値と比べる基準になります (グリッドの `formattedValue` でも読める)。
D8 の 19 桁の数は、書式が「自動」のセルに貼り付けても直接入力しても、文字として入ります。入れ直さずに、そのまま使います (実際に入った値は [Details/Req01Rows.md](Details/Req01Rows.md))。

#### `Requests`

1 行目に見出し `OperationId`・`ProjectId`・`Title`・`Status`・`Amount`・`RequestDate`、データは 3.7 の `Requests` と同じ 2 行。追記の 1 件目 (検証キットの `C19a`) の相手です。足した行は最後に消します (`Z05`・`Z06`)。

#### `Lab`

何も入れません。行を変える実測 (追記の位置・目印・保護と入力規則) の相手です。
初期の状態は、検証キットの要求が作ります (`Z01` で空にする・`Z02` で見出しと 2 行を置く)。キットの「画面で:」の操作は、その要求の直前に担当者が行います。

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

  - 続けて流すときは、1 分ほど空けます (書き込みのテストも流すと、1 回で読み出しの割り当て (1 分に 60 回) の近くまで使います。当たると 429 で失敗します)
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
| タブ `Load` (A1:T5000 に固定の値。A 列は `clb-live-00001` から。数式を入れない) | 応答の大きさと時間。値は Claude Code が API で入れる (キットに入れる要求が無いので `Invoke-GoogleApi` で送る) | 17・64 |
| ブックのコピー (ファイル > コピーを作成 で作り、サービス アカウントに編集者で共有する。キットの `@copyBook`) | 画面の設定を変える実測 (タイムゾーン・非表示・フィルター・タブの改名と作り直し)。`Projects` の L2 に `=ARRAYFORMULA(D2:D7*2)`、M2 に書式を付けずに入れた日付、N2 に `25%`、ほかの種類のエラーになる数式、タブ `O'Brien !東京🦌` を足す | 3・5・13〜16・62 |
| ゴミ箱に入れるブック・存在しない ID | 応答 (403 か 404 か) | 6 |

組織の設定を切り替えないと確かめられない項目 (組織の外への共有を禁じたときの応答など。REQ-01 の 45) は、会社の組織では確かめません。「確認できず」として、理由と一緒に記録します。
足したものの ID は、5 章のファイルの `Kit` (キットの変数 `copyBook`・`unsharedBook` など) に書きます。

## 4. 構築の手順 (Chat)

3 章のプロジェクトに足します。画面の項目の一覧と、設定を変えて試した結果は [Details/TestResults.md](Details/TestResults.md) の「Chat アプリの構成の画面」です。

- **担当者に聞くこと**: Chat アプリの名前 (検証用と分かる名前)、テスト用のスペースの名前
- **担当者が画面でやること**:
  1. 3.3 のプロジェクトで `Google Chat API` を有効にする
  2. Google Chat API の「構成」で、次のとおりに入れて保存する
     - アプリ名と説明 (必須)。アバターは任意
     - 「この Chat アプリを Workspace アドオンとしてビルドします。」は、既定 (オン) のまま
     - **インタラクティブ機能はオン** (オフにすると公開設定ごと消え、利用者がアプリを見つけられない)
     - **「スペースとグループの会話に参加する」はオン** (既定はオフ。オフのままでは、スペースに足せない)
     - 接続設定は HTTP エンドポイント URL で、共通の URL に、どこにもつながらない URL (`https://example.invalid/...`) を入れる (受け口は使わない。つながるかは確かめられない)
     - 公開設定に、**利用者 A だけ**を入れる (組織の全員に見せない)
     - マークアップ構文は、既定 (`MARKDOWN`) のまま (コネクターが投稿ごとに指定する)
  3. サービス アカウント `clb-chat-test` (ロールなし) と JSON の鍵を作り、鍵を `$HOME\.clb-google-test\keys\chat.json` に置く
  4. 利用者 A が、Chat の**「新しいチャット」の宛先の欄**にアプリ名を入れ、候補から選んでインストールする (「アプリを検索」は Marketplace を探す画面で、公開していないアプリは出ない)。DM が開く。追加できなければ、管理者に聞く (3.2 の表)。利用者 B は追加しない
  5. テスト用のスペースを新しく作り (業務のスペースを使わない。メンバーは利用者 A だけ)、入力欄に `@` とアプリ名を打ち、候補から選んで送信する (アプリが足される)
- **Claude Code がやること**: スペースの ID (`spaces/...`) と利用者 A の `users/数字` を API で引き (`GET v1/spaces` → `GET v1/{space}/members`。Example の道具 `Tools/ListChatUsers` でも分かる)、5 章のファイルの `ChatSpace`・`ChatUser` に書く。利用者 B の ID は、B が DM かスペースにアプリを入れるまで引けない
- **確かめ方**: Chat 用の鍵でトークンが取れ、利用者 A との DM が引けること (REQ-01 の 46)

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; Invoke-GoogleApi Chat GET "v1/spaces:findDirectMessage?name=$($GoogleTest.ChatUser)"
  ```

- 利用者 A がアプリに話しかけると「(アプリ名) から応答がありません」と出ます (受け口が無いため。そのままで構いません)
- Chat の `Live/` のテストは、流すたびにテスト用のスペースへ 1 件投稿します (消す口が無いので残ります)。`Set-GoogleTestEnvironment -AllowSend` にしてから流します

## 5. 接続情報の置き方

接続情報は**リポジトリの外**のフォルダ `$HOME\.clb-google-test\` に置きます。

| 場所 | 内容 | 秘密 |
|---|---|---|
| `GoogleTest.ps1` | ブックの ID・タブの ID・スペースと利用者の ID・鍵のファイルのパス。Claude Code が書き込んでよいのはこのファイル | |
| `keys\sheets.json`・`keys\chat.json` | サービス アカウントの JSON の鍵。担当者が置く。**Claude Code は開かない** | ○ |
| `REQ-01\` | 実測の生の記録 (要求と応答。`Invoke-GoogleKit` が 1 件ずつ書く。トークンは伏せてある) | (ID が入る) |

Microsoft 365 のときとの違い: 秘密は鍵のファイルにあり、PowerShell のセッションに入力する値がありません。
このため、Claude Code はコマンドごとに `GoogleTest.ps1` を読み込めば足り、環境変数を受け継ぐために CLI から起動し直す必要は無い見込みです (デスクトップ アプリの会話でも同じ。まだ試していません)。
代わりに、鍵が平文のファイルとして PC に残ります。検証を終えたら、鍵をコンソールのサービス アカウントの鍵の一覧とファイルの両方から消します (8 章)。

### 環境変数

`Set-GoogleTestEnvironment` が、実行した PowerShell のプロセスにだけ入れます。名前は `Live/` のテストが読む名前です。

| 環境変数 | 内容 |
|---|---|
| `ConnectionStrings__GoogleSheetsLive` | コネクターの接続文字列の全体 (Live 用のブック。鍵はパスで指す) |
| `GoogleWorkspaceTest__AllowWrite` | `1` のとき、行の追加・更新・削除のテストも動く (`-AllowWrite`。接続文字列も `AllowWrite=true` になる) |
| `ConnectionStrings__GoogleSheetsLiveArray` | 配列数式の列がある表のテスト (`LiveArrayFormulaTest`) の接続文字列。`Set-GoogleTestEnvironment` は入れないので、流すときに手で入れる (コピーのブックの ID・`Sheets=ArrayLab:<AppendLab のタブの ID>:Key`・`AllowWrite=true`)。無ければ飛ばされる |
| `GoogleWorkspaceTest__ChatKeyFile`・`GoogleWorkspaceTest__ChatSpace` | Chat の投稿のテストの鍵とスペース |
| `GoogleWorkspaceTest__AllowSend` | `1` のとき、Chat へ投稿するテストも動く (`-AllowSend`) |

### ひな形 (`$HOME\.clb-google-test\GoogleTest.ps1`)

`<...>` を埋めます。分かった順に埋めればよく、まだ分からない値は `<...>` のままで構いません。
実物の Google への実測は、このスクリプトで送りました。直したときは、先にモックを相手に動かして確かめます。

```powershell
# リポジトリの外に置く。鍵の中身はこのファイルに書かない (鍵は keys フォルダの JSON のファイル。Claude Code は開かない)
$GoogleTest = @{
    SheetsKeyFile      = "$HOME\.clb-google-test\keys\sheets.json"
    ChatKeyFile        = "$HOME\.clb-google-test\keys\chat.json"
    Req01SpreadsheetId = '<実測用のブックの ID>'
    Req01Sheets        = '<Projects:タブの ID,Requests:タブの ID,Lab:タブの ID>'
    LiveSpreadsheetId  = '<Live 用のブックの ID>'
    LiveSheets         = '<Projects:タブの ID:ProjectId,Requests:タブの ID:OperationId>'
    ChatSpace          = '<spaces/...>'
    ChatUser           = '<users/数字>'
    TokenUrl           = 'https://oauth2.googleapis.com/token'
    SheetsUrl          = 'https://sheets.googleapis.com/'
    ChatUrl            = 'https://chat.googleapis.com/'
    KitFile            = '<リポジトリのフォルダ>\Docs\GoogleWorkspace-REQ-01.http'
    RecordFolder       = "$HOME\.clb-google-test\REQ-01"
}
# 実測用のタブの ID を名前で引けるようにする (例 $GoogleTest.Req01SheetIds.Projects)
$GoogleTest.Req01SheetIds = @{}
& { foreach ($pair in $GoogleTest.Req01Sheets.Split(',')) { $name, $id = $pair.Split(':'); if ($id) { $GoogleTest.Req01SheetIds[$name] = $id } } }

# 検証キット (Docs/GoogleWorkspace-REQ-01.http) の変数に入れる実物の値。キットのファイルは書き換えない (リポジトリに実物の ID を入れないため)。
# 空の項目と <...> のままの項目は、キットの先頭の定義 (REPLACE-…) のままになり、その変数を使う要求は送られない
$GoogleTest.Kit = @{
    sheets       = $GoogleTest.SheetsUrl.TrimEnd('/') + '/v4/spreadsheets'
    chat         = $GoogleTest.ChatUrl.TrimEnd('/') + '/v1'
    tokenUrl     = $GoogleTest.TokenUrl
    book         = $GoogleTest.Req01SpreadsheetId
    projectsId   = $GoogleTest.Req01SheetIds.Projects
    requestsId   = $GoogleTest.Req01SheetIds.Requests
    testId       = $GoogleTest.Req01SheetIds.Lab
    loadId       = $GoogleTest.Req01SheetIds.Load
    user         = $GoogleTest.ChatUser
    teamSpace    = $GoogleTest.ChatSpace -replace '^spaces/', ''
    # 用意したときに入れる (3.9・4 章): copyBook・unsharedBook・missingBook・trashedBook・space (DM。spaces/ を除く)・userNoDm など
    copyBook     = ''
    unsharedBook = ''
    space        = ''
    userNoDm     = ''
}
# Live/ のテストが読む環境変数を、この PowerShell のプロセスにだけ入れる (値は表示しない)。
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
# -Variant は、認証の失敗の実測 (6 章の順 11) のために JWT の一部を変える:
#   IssLocalPart (iss の @ の前を替える)・Scope・ExpSeconds (既定 3600)・IatOffsetSeconds・WrongKey ($true で、その場で作った別の鍵で署名)・KeyOf ('Chat' / 'Sheets'。鍵だけを別の用途のものにする)
function New-GoogleAssertion([ValidateSet('SheetsRead', 'Sheets', 'Chat')][string]$As, [hashtable]$Variant = @{}) {
    $keyFile, $scope = switch ($As) {
        'SheetsRead' { $GoogleTest.SheetsKeyFile, 'https://www.googleapis.com/auth/spreadsheets.readonly' }
        'Sheets' { $GoogleTest.SheetsKeyFile, 'https://www.googleapis.com/auth/spreadsheets' }
        'Chat' { $GoogleTest.ChatKeyFile, 'https://www.googleapis.com/auth/chat.bot' }
    }
    if ($Variant.KeyOf) { $keyFile = if ($Variant.KeyOf -eq 'Chat') { $GoogleTest.ChatKeyFile } else { $GoogleTest.SheetsKeyFile } }
    if ($Variant.Scope) { $scope = $Variant.Scope }
    if (-not (Test-Path -LiteralPath $keyFile)) { throw "$As の鍵のファイルがありません。担当者が鍵を置いたかを確かめてください (場所は GoogleTest.ps1 の先頭)。" }
    $key = Get-Content -LiteralPath $keyFile -Raw | ConvertFrom-Json
    $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds() + [long]($Variant.IatOffsetSeconds ?? 0)
    $header = ConvertTo-GoogleBase64Url ([Text.Encoding]::UTF8.GetBytes('{"alg":"RS256","typ":"JWT"}'))
    $iss = if ($Variant.IssLocalPart) { $key.client_email -replace '^[^@]+', $Variant.IssLocalPart } else { $key.client_email }
    $claims = [ordered]@{ iss = $iss; scope = $scope; aud = $GoogleTest.TokenUrl; iat = $now; exp = $now + [long]($Variant.ExpSeconds ?? 3600) } | ConvertTo-Json -Compress
    $unsigned = "$header.$(ConvertTo-GoogleBase64Url ([Text.Encoding]::UTF8.GetBytes($claims)))"
    $rsa = [Security.Cryptography.RSA]::Create()
    try {
        if (-not $Variant.WrongKey) { $rsa.ImportFromPem($key.private_key) }   # WrongKey: 作ったばかりの別の鍵のまま署名する
        $signature = $rsa.SignData([Text.Encoding]::ASCII.GetBytes($unsigned), [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    }
    finally { $rsa.Dispose() }
    "$unsigned.$(ConvertTo-GoogleBase64Url $signature)"
}

function Get-GoogleToken([ValidateSet('SheetsRead', 'Sheets', 'Chat')][string]$As, [hashtable]$Variant = @{}) {
    $body = @{ grant_type = 'urn:ietf:params:oauth:grant-type:jwt-bearer'; assertion = (New-GoogleAssertion $As $Variant) }
    (Invoke-RestMethod -Method Post -Uri $GoogleTest.TokenUrl -Body $body).access_token
}

# トークンの口に JWT を送り、応答のステータスと本文を出す (access_token は伏せる)。認証の失敗の実測 (6 章の順 11) に使う
function Invoke-GoogleTokenRequest([ValidateSet('SheetsRead', 'Sheets', 'Chat')][string]$As, [hashtable]$Variant = @{}) {
    $body = @{ grant_type = 'urn:ietf:params:oauth:grant-type:jwt-bearer'; assertion = (New-GoogleAssertion $As $Variant) }
    $r = Invoke-WebRequest -Method Post -Uri $GoogleTest.TokenUrl -Body $body -SkipHttpErrorCheck
    "HTTP $($r.StatusCode)"
    # スコープの綴りを誤った JWT には、access_token でなく id_token が返る (実測)。どちらも伏せる
    $r.Content -replace '("(?:access_token|id_token|refresh_token)"\s*:\s*")[^"]+', '$1<伏せた>'
}

# Claude Code が使う。Path は API の URL からの相対 (例 'v4/spreadsheets/...')。応答のステータスと本文だけを出す (トークンは出さない)。
# -ShowHeaders で応答のヘッダーも出す (Retry-After などを見るとき)
# -Variant は New-GoogleAssertion に渡す (例: Chat 用の鍵で Sheets を読む = 共有していないサービス アカウント)。-Bearer は、鍵から作らずにその文字をトークンとして送る (壊れたトークンの実測)
function Invoke-GoogleApi([ValidateSet('SheetsRead', 'Sheets', 'Chat')][string]$As, [string]$Method, [string]$Path, [string]$Body, [switch]$ShowHeaders, [hashtable]$Variant = @{}, [string]$Bearer) {
    $base = if ($As -eq 'Chat') { $GoogleTest.ChatUrl } else { $GoogleTest.SheetsUrl }
    $params = @{
        Method             = $Method
        Uri                = $base.TrimEnd('/') + '/' + $Path.TrimStart('/')
        Headers            = @{ Authorization = "Bearer $(if ($Bearer) { $Bearer } else { Get-GoogleToken $As $Variant })"; Accept = 'application/json' }
        SkipHttpErrorCheck = $true
    }
    if ($Body) { $params.Body = [System.Text.Encoding]::UTF8.GetBytes($Body); $params.ContentType = 'application/json' }
    $r = Invoke-WebRequest @params
    "HTTP $($r.StatusCode)"
    if ($ShowHeaders) { foreach ($h in $r.Headers.GetEnumerator()) { "$($h.Key): $($h.Value -join ', ')" } }
    $r.Content
}

# 検証キットの要求を 1 つ、番号で送る (例 Invoke-GoogleKit H61a)。変数は、キットの先頭の定義 → $GoogleTest.Kit → -Set の順に上書きする
# (例 -Set @{ r = 5; start = 4; end = 5; mid = 123 })。トークンは鍵から作り、表示しない。
# 要求と応答の記録 (トークンは伏せる) を RecordFolder に残す。-Preview は、送らずに要求を表示する (トークンも取らない)
function Invoke-GoogleKit([Parameter(Mandatory)][string]$Id, [hashtable]$Set = @{}, [switch]$Preview, [switch]$ShowHeaders) {
    $lines = [IO.File]::ReadAllLines($GoogleTest.KitFile)
    $vars = @{}
    foreach ($line in $lines) { if ($line -match '^@(\w+)\s*=\s*(.*)$') { $vars[$Matches[1]] = $Matches[2].Trim() } }
    foreach ($k in $GoogleTest.Kit.Keys) { $v = "$($GoogleTest.Kit[$k])"; if ($v -and $v -notmatch '^<.*>$') { $vars[$k] = $v } }
    foreach ($k in $Set.Keys) { $vars[$k] = "$($Set[$k])" }

    # 番号の要求を取り出す (次の ### まで。コメントの行は除く)
    $at = -1
    for ($i = 0; $i -lt $lines.Length; $i++) { if ($lines[$i] -match ('^###\s+' + [regex]::Escape($Id) + '(\s|$)')) { $at = $i; break } }
    if ($at -lt 0) { throw "検証キットに $Id がありません。" }
    $block = [Collections.Generic.List[string]]::new()
    for ($i = $at + 1; $i -lt $lines.Length -and $lines[$i] -notmatch '^###'; $i++) {
        if ($lines[$i] -notmatch '^\s*(#|//)' -and $lines[$i] -notmatch '^@\w+\s*=') { $block.Add($lines[$i]) }
    }
    while ($block.Count -gt 0 -and -not $block[0].Trim()) { $block.RemoveAt(0) }
    while ($block.Count -gt 0 -and -not $block[$block.Count - 1].Trim()) { $block.RemoveAt($block.Count - 1) }
    if ($block.Count -eq 0) { throw "$Id に要求がありません。" }

    # 変数を入れる。{{$processEnv ...}} はトークンで、鍵から作る (用意していない条件のものは環境変数から)
    $secrets = [Collections.Generic.List[string]]::new()
    $text = $block -join "`n"
    for ($n = 0; $n -lt 10 -and $text.Contains('{{'); $n++) {
        $text = [regex]::Replace($text, '\{\{\s*(\$?\w+)(?:\s+(\w+))?\s*\}\}', {
                param($m)
                $name = $m.Groups[1].Value
                if ($name -eq '$guid') { return [guid]::NewGuid().ToString() }
                if ($name -eq '$processEnv') {
                    $envName = $m.Groups[2].Value
                    if ($Preview) { return "<$envName>" }
                    $value = switch ($envName) {
                        'CLB_GOOGLE_SHEETS_TOKEN' { Get-GoogleToken Sheets }
                        'CLB_GOOGLE_SHEETS_READONLY_TOKEN' { Get-GoogleToken SheetsRead }
                        'CLB_GOOGLE_CHAT_TOKEN' { Get-GoogleToken Chat }
                        'CLB_GOOGLE_ASSERTION_JWT' { New-GoogleAssertion Sheets }
                        default { [Environment]::GetEnvironmentVariable($envName) }
                    }
                    if (-not $value) { throw "$envName の条件は用意していません (この要求は送りません)。" }
                    $secrets.Add($value)
                    return $value
                }
                if (-not $vars.ContainsKey($name)) { throw "検証キットの変数 $name がありません。" }
                return $vars[$name]
            })
    }
    if ($text -match 'REPLACE-[A-Z0-9-]+') { throw "変数がまだ入っていません: $($Matches[0])。GoogleTest.ps1 の Kit に足すか、-Set で渡してください。" }

    $parts = $text -split "`n"
    $method, $url = $parts[0].Trim() -split '\s+', 2
    $headers = [ordered]@{}
    $i = 1
    for (; $i -lt $parts.Length -and $parts[$i].Trim(); $i++) { $name, $value = $parts[$i] -split ':\s*', 2; $headers[$name.Trim()] = "$value".Trim() }
    $body = if ($i -lt $parts.Length - 1) { ($parts[($i + 1)..($parts.Length - 1)] -join "`n").Trim() } else { '' }

    $mask = {
        param([string]$t)
        foreach ($s in $secrets) { $t = $t.Replace($s, '<伏せた>') }
        [regex]::Replace($t, '("(?:access_token|id_token|refresh_token)"\s*:\s*")[^"]+', '$1<伏せた>')
    }
    $requestText = (@("$method $url") + @($headers.Keys | ForEach-Object { "${_}: $($headers[$_])" }) + @('', $body)) -join "`n"
    if ($Preview) { return (& $mask $requestText) }

    # コネクターと同じく、リダイレクトに従わない・Cookie を使わない
    $handler = [Net.Http.HttpClientHandler]::new()
    $handler.AllowAutoRedirect = $false
    $handler.UseCookies = $false
    $client = [Net.Http.HttpClient]::new($handler)
    try {
        $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::new($method), $url)
        foreach ($name in $headers.Keys) { if ($name -ne 'Content-Type') { [void]$request.Headers.TryAddWithoutValidation($name, $headers[$name]) } }
        if ($body) {
            $request.Content = [Net.Http.ByteArrayContent]::new([Text.Encoding]::UTF8.GetBytes($body))
            $contentType = if ($headers.Contains('Content-Type')) { $headers['Content-Type'] } else { 'application/json' }
            [void]$request.Content.Headers.TryAddWithoutValidation('Content-Type', $contentType)
        }
        $watch = [Diagnostics.Stopwatch]::StartNew()
        $response = $client.SendAsync($request).GetAwaiter().GetResult()
        $bytes = $response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
        $watch.Stop()
        $status = "HTTP $([int]$response.StatusCode)"
        $responseHeaders = @(
            foreach ($h in $response.Headers) { "$($h.Key): $($h.Value -join ', ')" }
            foreach ($h in $response.Content.Headers) { "$($h.Key): $($h.Value -join ', ')" }
        )
    }
    finally { $client.Dispose() }
    $responseBody = & $mask ([Text.Encoding]::UTF8.GetString($bytes))

    $stamp = [DateTimeOffset]::Now
    New-Item -ItemType Directory -Force $GoogleTest.RecordFolder | Out-Null
    $file = Join-Path $GoogleTest.RecordFolder "$Id-$($stamp.ToString('yyyyMMdd-HHmmss-fff')).txt"
    $record = @("要求 $Id / $($stamp.ToString('yyyy-MM-dd HH:mm:ss.fff zzz'))", '', (& $mask $requestText), '', $status) + $responseHeaders +
        @('', $responseBody, '', "経過 $($watch.ElapsedMilliseconds) ms / 応答 $($bytes.Length) バイト")
    [IO.File]::WriteAllLines($file, $record)

    $status
    if ($ShowHeaders) { $responseHeaders }
    $responseBody
    "(経過 $($watch.ElapsedMilliseconds) ms・$($bytes.Length) バイト・記録 $(Split-Path $file -Leaf))"
}

# 担当者が VS Code の REST Client でキットを送るとき用。トークンを、この PowerShell のプロセスの環境変数にだけ入れる (表示しない)。
# この後、同じ PowerShell から code を起動する。有効なのは 1 時間ほど
function Set-GoogleKitTokens([switch]$Chat) {
    $env:CLB_GOOGLE_SHEETS_TOKEN = Get-GoogleToken Sheets
    $env:CLB_GOOGLE_SHEETS_READONLY_TOKEN = Get-GoogleToken SheetsRead
    $env:CLB_GOOGLE_ASSERTION_JWT = New-GoogleAssertion Sheets
    if ($Chat) { $env:CLB_GOOGLE_CHAT_TOKEN = Get-GoogleToken Chat }
    Write-Host '設定しました (値は表示しません)。'
}
```

使い方:

- Claude Code のコマンドは毎回新しいシェルで動くので、使うたびに `. "$HOME\.clb-google-test\GoogleTest.ps1"` で読み込みます。`Live/` のテストを流すときは、同じコマンドの中で `Set-GoogleTestEnvironment` を呼びます
- REQ-01 の要求は、検証キットの番号で送ります。先に `-Preview` で送る要求を見ます

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; Invoke-GoogleKit H61a -Preview
  ```

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; Invoke-GoogleKit H66a -Set @{ r = 5; start = 4; end = 5 }
  ```

  - 変数は、キットの先頭の定義 → `GoogleTest.ps1` の `Kit` → `-Set` の順に上書きされます。前の応答で決まる値 (`mid`・`r`・`start`・`end`) は `-Set` で渡します
  - `REPLACE-…` のままの変数を使う要求と、用意していないトークンを使う要求は、送らずに断ります
  - 1 件ごとに、要求と応答の記録が `REQ-01` のフォルダにできます (`Authorization`・JWT・`access_token` は伏せてあります。ID は入ります)
  - リダイレクトには従いません (コネクターと同じ)
- キットに無い要求 (`Load` に値を入れる・確かめ方の要求) は `Invoke-GoogleApi` で送ります。`As` は、`SheetsRead` (読み取りのスコープ)・`Sheets` (読み書きのスコープ)・`Chat` です
- 範囲 (`'Projects'!A1:F10` など) は `[Uri]::EscapeDataString(...)` で包んでから URL に入れます
- PowerShell の二重引用符の中の `$` は変数として読まれます。JSON の本文は、ハッシュテーブルを `ConvertTo-Json -Depth 10` で作ると安全です
- 応答の本文には ID が入ります。会話で見るのは構いませんが、リポジトリのファイルには貼りません (6 章)
- 05 の 4.3 の `gcloud` で署名する方法は使いません。コネクターと同じ JWT (`kid` なし) にならず、`Live/` のテストとコネクターには鍵のファイルが要るためです

## 6. 最初に確かめること

実測で送る要求は、検証キット [GoogleWorkspace-REQ-01.http](GoogleWorkspace-REQ-01.http) にまとまっています (要求 166 個。番号は「章の文字 + REQ-01 の番号 + 枝番」。`Z` で始まるものは準備と片付け)。

- 項目ごとの公開資料の読みと、何を見れば決着するかは [05-GoogleWorkspace-REQ-01.md](05-GoogleWorkspace-REQ-01.md) (6 章の表)
- コードに照らした所見と、違っていたときに変わる所は [REQ-01-PreparationReply.md](REQ-01-PreparationReply.md) (4 章)
- 回答 (05) とキットは、公開資料の読みで作られたものです。実物に送ったものと結果は [Details/TestResults.md](Details/TestResults.md)、送っていない要求を含む項目ごとの扱いは [Details/Req01Status.md](Details/Req01Status.md)
- 05 の 4 章 (実測の準備) は、個人の Google アカウントと `gcloud` での署名を前提にしています。環境とトークンの取り方は、この文書の方を使います (会社の組織・鍵のファイル)。実測の順と証跡の書式は、05 の 4.4 を使います

### 送り方

Claude Code が、キットの番号で 1 つずつ送ります (5 章の `Invoke-GoogleKit`)。キットの「画面で:」の行は、その要求の直前に担当者が画面で行う操作です。

1. `-Preview` で、送る要求を見る (変数が入っているか・相手が `Lab` か)
2. 「画面で:」があれば、担当者に操作を頼む
3. 送る。応答の値 (`metadataId`・行番号) を次の要求の `-Set` に渡す
4. 応答を、キットの「見る:」「前提:」の行と比べて、担当者に伝える

**キットのファイルの `REPLACE-…` は書き換えません** (実物の ID がリポジトリに入るため)。値は 5 章のファイルの `Kit` に置きます。
担当者が VS Code の REST Client で送る場合は、キットをリポジトリの外 (`$HOME\.clb-google-test\`) に写してから `REPLACE-…` を書き換え、`Set-GoogleKitTokens` を実行した PowerShell から `code` を起動します。

### 順

下の順 1〜12 は、済んでいます。環境を作り直したときや、別の組織で確かめるときは、この順に送ります (想定と違うと作りが変わるものから)。
行を変える要求の相手は、タブ `Lab` と、`Requests` の `clb-live-` で始まる行だけです。

| 順 | 確かめること | REQ-01 | キットの要求 |
|---|---|---|---|
| 1 | タブの一覧の形・タブの ID が 0 のときの `sheetId` | 1・2 | `A01a`・`A01b`・`A02a` |
| 2 | グリッドの読み出しの形 (`startRow`・`startColumn`・空の行・末尾の空のセル・`errorValue`・日付と真偽の入り方) | 61〜63 | `H61a`〜`H61e`・`H62a`・`H63a` |
| 3 | 列の型の推定に使う `numberFormat.type`・数式の見え方 | 13・14 | `H61b`・`B13a`・`B13b` (`B13c`・`B14a` はコピーの後) |
| 4 | 書かない列を `null` で飛ばせるか (**書き込みの最初に見る。更新の作り全体が乗っている**) | 29・71 | `Z01` → `D29a` → `H66a` → `H71b` → `D29b` → `H71b` → `D29c` |
| 5 | 目印に合う行が無いときの応答 (エラーか・0 件か) | 30・67 | `H67a` (2 回) → `D30a` → `H68a` |
| 6 | 行を消した後に、目印を読んだときの応答 (404 か) | 69 | `H66a` → `H69a` → `H68b` → `Z04` → `H69a` → `H69b` |
| 7 | 目印の行を読んだ応答の `range` の形・位置を数値で読めるか | 66・68 | `H66a`・`H66b`・`H68a`・`H68b` |
| 8 | 目印が行と一緒に動くか (行の挿入・削除・並べ替え・フィルター・切り取りと貼り付けなど。操作 1 つごとに目印を付け直す) | 28 | `D28a`〜`D28w` |
| 9 | 追記の位置と `updatedRows`・`RAW` の保存のされ方 | 19・20・22 | `C19a`・`C19b`・`Z02` → `C20a`〜`C20e`・`C22a` |
| 10 | `Live/` の書き込みのテスト (`Set-GoogleTestEnvironment -AllowWrite`) | | (相手は `ClbLive`) |
| 11 | エラーの応答の形・認証の失敗の形 | 6・40〜42・56 | `A06a`〜`A06c`・`E40a`・`E41a`〜`E41f`・`E42a`・`E42b`・`G56a`・`G56b` |
| 12 | Chat (設定・DM・`requestId`・`messageId`) | 55・46・49・50 | `F55a`・`F46a`〜`F46c`・`F49a`〜`F49c`・`F50a`〜`F50f` |

- 4〜7 は、要求を数回送るだけで決まり、違っていたときの直しが大きい所です (REQ-01-PreparationReply.md の 5 章の順)
- 表の「キットの要求」の並びは、キットのコメントの読みです。送る前に、その要求のコメント (前の要求で決まる変数) を読み直します
- ほかの項目は、その後に 05 の 6 章の表の順で確かめます。Example を実物につないで画面で確かめるのは、10 の後です ([Example.md](Example.md))
- 最後に、キットの片付け (`Z05`・`Z06` で `Requests` の使い捨ての行を消す・`Z01` で `Lab` を空にする・`H73d` で目印を消す) を送ります

### 会社の組織では送らない要求

用意していない条件の要求は、`Invoke-GoogleKit` が送る前に断ります (変数かトークンが入っていないため)。「確認できず」として、理由と一緒に記録します。

| キットの要求 | 送らない理由 |
|---|---|
| `E44b`・`E45a` | 組織のポリシー・共有の設定を切り替えないと作れない条件 |
| `F46d` | ほかの組織の利用者・アプリをブロックした利用者が要る |
| `G60a`・`G60b`・`D39a` | 管理者の承認の要るスコープ・Drive API が要る (任意) |

### 記録

- 1 件ごとに、REQ-01 の番号・日付・「実測」の別・要求 (メソッド・URL・本文)・応答 (ステータス・本文) を記録します。生の応答はリポジトリの外 (`$HOME\.clb-google-test\REQ-01\`) に置きます (`Invoke-GoogleKit` が書く記録。画面で行った操作と判定は、担当者と確かめて書き足す。書式は 05 の 4.4)
- リポジトリの文書に貼るときは、ID・名前を伏せます (REQ-01 の「回答の形」の置き換え: `<spreadsheet-id>`・`users/000000000000000000001`・`example.com` など)。同じ値には同じ伏せ字を当てます。`Authorization` ヘッダー・トークン・鍵は書きません
- 記録は「実物で確かめたこと」「公開資料で前提どおりと分かったこと」「まだ見ていないこと」を分けて書きます
- 実測の結果は、[Details/TestResults.md](Details/TestResults.md) の末尾に、「題 (日付)」の見出しを付けて足します。表の列は、REQ-01 の番号・送った要求・結果・前提との違いです
- 前提と違った所は、担当者に伝えてから [VerifiedBehavior.md](VerifiedBehavior.md) の当てはまる章と [TODO.md](TODO.md) に反映し、コード・モック・文書を直す作業に移ります

## 7. つまずく所

公開資料の読みで書いた所と、実物で出会った所があります (実物で見たものは、そう分かるように書いてあります)。実物で出会ったものは、ここに足してください。
組織の設定でつまずく所 (鍵のポリシー・組織の外への共有・Chat アプリの公開) は、このコネクターの利用者も同じ所でぶつかります。変えた設定と手順を記録して、利用者向けの文書の材料にします。

### 会社の組織で進めるとき

- 管理者の権限が要る所は、3.2 の表です。通らない操作があったら、回避の方法を探す前に、表の行に当てはまるかを見て管理者に頼みます。**組織の設定を、検証のために広げてもらいません** (例外は検証用のプロジェクトに限る)
- 管理コンソールの設定を変えてもらったときは、反映に時間がかかることがあります (最長 24 時間ほど、という記述が管理者向けヘルプにある)
- 個人の Google アカウントでログインしたブラウザーで操作すると、会社の組織の外に作ってしまいます。作ったものが見当たらないときは、まずログインしているアカウントを確かめます
- 会社の組織の設定 (担当者が画面で見た。何も変えていない):
  - ドライブの組織の外との共有: オン (3.5 の共有は通った)
  - 利用者による Chat アプリの追加: オン (4 章の追加は通った)
  - 鍵の作成を止める組織のポリシー (`iam.disableServiceAccountKeyCreation` と `iam.managed.disableServiceAccountKeyCreation`): どちらも「非アクティブ」 (3.4 の鍵の作成は通った)。検証用のプロジェクトを選んで「組織のポリシー」を開き、一覧を `disableServiceAccountKeyCreation` で絞り込むと見られる。
    リソースを選ばずに開くと「このページを表示するには、プロジェクトを選択してください。」と表示され、見られない
- 設定を変えたときの履歴が残る所 (公開資料の読み。この組織では確かめていない): 管理コンソールは レポート > 監査と調査 > 管理ログイベント、Google Cloud は Cloud Audit Logs の管理アクティビティのログ (ログ エクスプローラ)。
  変えた設定は、履歴とは別に、この章にも内容と日付を書く

### プロジェクトと鍵

- プロジェクトを作れないときは、組織で利用者の作成の権限を外しています (組織ができたときはドメインの全員に付くが、通常の運用では外すもの、と Google Cloud の資料にある)。管理者に頼みます
- サービス アカウントの鍵の作成が、組織のポリシー (`iam.disableServiceAccountKeyCreation`) で止められていることがあります。2024-05-03 以降にできた組織には、既定で安全側のポリシーが付く、と Google Cloud の資料にあります。それより古い組織でも、会社が自分で付けていることがあります。
  コネクターは鍵での認証しか持っていないので、止められていたら、管理者に検証用のプロジェクトだけを例外にしてもらいます。認められなければ、会社の組織では進められません (回避せずに、担当者と相談する)。
  例外にしてもらった手順は、利用者向けの文書 ([Admin-GoogleSheets.md](Admin-GoogleSheets.md) の「先に管理者に確かめること」) の材料になるので記録します
- API を有効にしていないプロジェクトの鍵で呼ぶと、403 `PERMISSION_DENIED` になります (REQ-01 の 44。実物で見た。`error.details` の `reason` は `SERVICE_DISABLED` で、文言に有効にする画面の URL が入る)
- PC の時計が 5 分より進んでいると、JWT が断られます (REQ-01 の 40。実物で見た。遅れは 65 分ほどまで通る)

### ブックとタブ

- ブックの共有は、サービス アカウントのメールアドレスに対して行います。サービス アカウントのメールアドレスは組織のドメインの外なので、組織の外への共有を禁じている設定では共有できないことがあります (REQ-01 の 45)。
  共有できなければ、管理者に共有の設定を確かめてもらいます。許可したドメインに限る設定は Workspace のドメインが対象なので、サービス アカウントを通せない可能性があります (管理者向けヘルプの読み。確かめていません)。
  通せなければ、会社の組織では Sheets を確かめられません。組織の設定を広げてもらわずに、担当者と相談します
- 会社の組織の設定 (組織の外との共有がオン) では、サービス アカウントを足すときに次の警告が出て、そのまま共有できました (設定は変えていない)。
  「`<サービス アカウントのメールアドレス>` は、このアイテムを所有している `<会社のドメイン>` に属していません。この組織では、外部と共有する場合に注意するよう促しています。」
  コネクターの利用者も同じ警告に出会います。押す前に、メールアドレスがコンソールのサービス アカウントのものと同じかを確かめます
- ブックの ID (URL の `/d/` の後) と、タブの ID (`#gid=` の後) は別の値です。接続文字列の `Sheets` に書くのはタブの ID です
- 書式なしテキストにする前に入れた `000031` は、数値の 31 になります。入れ直すときは、書式を付けてから入れます
- タブを消して作り直すと、タブの ID が変わります (REQ-01 の 3)。5 章のファイルの ID を直します
- 検証キットの `REPLACE-…` を、リポジトリの中のファイルで書き換えません。書き換えたまま置くと、実物の ID がコミットに入ります (値は 5 章のファイルの `Kit` に置く)
- 実測用の `Projects` は、コネクターでは読めません (見出しの無い列に値がある・エラーのセルがある)。コネクターでつなぐのは Live 用のブックです

### Chat

- 利用者がアプリとの DM を開いていないと、DM を引けません (コネクターは `DirectMessageNotFound` で失敗にし、共有スペースへ回しません)
- スペースへの投稿は、アプリをそのスペースに追加してからです
- スペースの入力欄の `@` の候補にアプリが出ないときは、Chat アプリの構成の「スペースとグループの会話に参加する」を見ます。インタラクティブ機能をオフにしてオンに戻すと、オフに戻っています (実物で見た)
- 投稿は消せません。テスト用のスペースにだけ送ります

## 8. いまの環境と、片付け

### いまの環境

**リリースまで片付けません** (担当者の判断。リリースの前に前任者のレビューがあり、1 回で通らない見込みが高いので、直すたびに実物で確かめ直せるようにしておく)。
変えたら、この表を直します。いつ何を変えたかは [Details/EnvironmentLog.md](Details/EnvironmentLog.md) に書きます。

| もの | いまの状態 |
|---|---|
| 検証用の Google Cloud のプロジェクト | ある。Google Sheets API と Google Chat API が有効 |
| Sheets 用のサービス アカウントと鍵 | 有効。鍵は、コンソールの鍵の一覧と、手元 (`$HOME\.clb-google-test\keys\sheets.json`) にある |
| Chat 用のサービス アカウントと鍵 | 有効。鍵は、コンソールの鍵の一覧と、手元 (`keys\chat.json`) にある |
| Chat アプリの構成 | 4 章の 2 のとおり (インタラクティブ機能と「スペースとグループの会話に参加する」はオン・公開設定は担当者と利用者 B) |
| Chat アプリ | 担当者がインストールしてある (DM が 1 つ)。利用者 B は、一度インストールして、アンインストールした |
| テスト用のスペース | 1 つ (メンバーは担当者と利用者 B。アプリを足してある)。ID は、検証用のスクリプトの `ChatSpace` |
| Live 用のブック | 担当者のマイドライブ。`Projects`・`Requests` と、連絡のタブ `Notes` (見出しだけ)。`Notes` のタブの ID は `$HOME\.clb-google-test\notes-sheet-id.txt`。`Live/` のテストと Example の期待値が、このブックの行に合わせてある |
| REQ-01 用・コピーのブック | 担当者がゴミ箱から戻してある (サービス アカウントへの共有も付いたまま。ゴミ箱の外にあることは、担当者の操作の知らせによる: API では見分けられない)。`LiveArrayFormulaTest` は、コピーのブックを使う。REQ-01 用のブックには、表の自由な使われ方の点検の実測のタブが 6 つある (`ClbUsage1`〜`ClbUsage6`。作り物の値。行を消した後・結合を解いた後の形のまま。`ClbUsage6` にはテーブル `ClbUsageTable`) |
| 利用者 B (もとからあるダミーの利用者) | 担当者がログインできるようにしてある。Chat アプリは入れていない (公開設定には入っているので、入れ直せる)。テスト用のスペースのメンバー。`users/数字` は控えていない (要るときは `Tools/ListChatUsers` で引く) |
| 担当者の特権管理者の権限 | 付いたまま (リリースの後に返す) |
| 組織の設定 | 検証のために変えていない |
| 担当者の PC の `$HOME\.clb-google-test\` | 検証用のスクリプト・鍵 2 つ・`Notes` のタブの ID。実測の生の記録は無い |

- 鍵は、平文のファイルとして PC に残っています。Claude Code は開きません。使わない期間が長くなるなら、鍵だけ先に消すことを考えます
- `Live/` のテストは、`Set-GoogleTestEnvironment` で環境変数を入れれば、そのまま流せます (配列数式の表のテストは、接続文字列を手で入れる。5 章)

### 片付けるとき (リリースの後)

プロジェクトと Live 用のブックは、保守のために残すつもりです (担当者)。残すものを変えるときは、何を・なぜ残すかを担当者が決めます。

1. **Chat**: 担当者がアプリをアンインストールし、テスト用のスペースを消す。Chat アプリの構成のインタラクティブ機能をオフにする (公開設定も消え、誰にも見つけられなくなる)。投稿は、API からは消せない
2. **鍵**: 2 つのサービス アカウントの鍵を、コンソールの鍵の一覧から消し、`$HOME\.clb-google-test\keys\` のファイルも消す。消えたかは、手元のファイルを消す前に、トークンの要求が 400 `invalid_grant` になることで確かめる
3. **Sheets 用のサービス アカウント**: 無効にする (共有したブックが残っていても、API から読めなくなる)
4. **REQ-01 用・コピーのブック**: ゴミ箱に入れるか、完全に削除するかを担当者が決める (ゴミ箱に入れただけでは、サービス アカウントが有効な間は、読めて書ける。完全に削除すると、REQ-01 の実測と配列数式の表のテストは、ブックの作り直しから)
5. **実測の生の記録** (`REQ-01` のフォルダに残していれば): 会社の実物の値が入っているので、TestResults.md に伏せ字で反映し終えたかを確かめてから消す
6. **特権管理者の権限**: 会社の管理者に頼んで、外してもらう。特権管理者のほかに付いた役割が無いかも確かめる (管理コンソールの「アカウント > 管理者ロール」)。返した後のことは、下の「特権管理者の権限を返した後」
7. **組織の設定**: いまは戻すものが無い (何も変えていない)。例外にしたポリシー・変えた設定があるときは、元に戻す (管理者に頼んだものは、戻してもらう)
8. 上の「いまの環境」の表を直し、したことと確かめた結果を [Details/EnvironmentLog.md](Details/EnvironmentLog.md) に書く

### 片付けた後に、もう一度使うとき

- **Sheets**: Sheets 用のサービス アカウントを有効に戻して鍵を作り直し (3.4)、鍵のファイルを 5 章の場所に置く。Live 用のブックは、共有が付いたままなので、そのまま使える
- **Chat**: 鍵を作り直し、構成のインタラクティブ機能をオンに戻す (公開設定に利用者 A を入れ直す。「スペースとグループの会話に参加する」もオンにし直す)。利用者 A がアプリを入れ直し、テスト用のスペースを作り直して、スクリプトの `ChatSpace` を書き換える (4 章)
- **REQ-01 の実測**: REQ-01 用とコピーのブックを、ゴミ箱から戻す (完全に削除していれば、3.5・3.6 から作り直す)

残りの項目ごとに要る準備 (スプレッドシートの側だけなら、スペースと DM は要らない) と、管理者の権限が要るかは [Details/Req01Status.md](Details/Req01Status.md) の「実測をやり直すときに要るもの」。

### 特権管理者の権限を返した後

検証用のプロジェクトは、保守のために、リリースの後も残すつもりです (担当者)。特権管理者の権限を返しても、このプロジェクトでテストを続けられるかを調べました。
**続けられる見込みです。** Google Cloud の操作は、Google Workspace の管理者の役割でなく、Google Cloud の IAM のロールで決まります。担当者がコンソールの「IAM と管理 > IAM」で見た結果は、次のとおりです (権限を返した後に実際に通るかは、まだ確かめていません)。

| 見た所 | 結果 | 分かること |
|---|---|---|
| 検証用のプロジェクトの IAM | 担当者のアカウントが「オーナー」 | プロジェクトの中の操作 (API・サービス アカウント・鍵・プロジェクトの削除) は、このロールでできる見込み |
| 組織の IAM (上のバーの選択欄の「すべて」で、会社のドメイン名の行を選ぶ) | 「プロジェクト作成者」が、会社のドメイン全体に付いている | 特権管理者でなくても、プロジェクトを作り直せる |

操作ごとのロール (Google Cloud の公開資料の読み。† は、読んだ資料には書かれておらず、一般的な知識によるもの):

| 操作 | ロール |
|---|---|
| プロジェクトを作る | プロジェクト作成者 (`roles/resourcemanager.projectCreator`)。既定では、組織のドメイン全体に付く |
| プロジェクトを消す | `resourcemanager.projects.delete` の権限を持つロール (オーナー†・プロジェクト削除者 `roles/resourcemanager.projectDeleter`†) |
| API を有効にする | Service Usage 管理者 (`roles/serviceusage.serviceUsageAdmin`)・オーナー |
| サービス アカウントを作る | サービス アカウントの作成 (`roles/iam.serviceAccountCreator`)・オーナー† |
| サービス アカウントの鍵を作る・消す | サービス アカウント キー管理者 (`roles/iam.serviceAccountKeyAdmin`)・オーナー† |
| 鍵の作成を止める組織のポリシーを変える | 組織ポリシー管理者 (`roles/orgpolicy.policyAdmin`)。オーナーではできない† |

権限を返した後の見込み:

| 操作 | 見込み |
|---|---|
| サービス アカウントを有効に戻す・鍵を作り直す・Chat アプリの構成を変える | できる (プロジェクトのオーナーの操作) |
| Live 用のブックを使う・Chat アプリを入れ直す・テスト用のスペースを作り直す | できる (ブックの持ち主と、ふつうの利用者の操作。Chat アプリの追加は、組織で許されている) |
| 利用者 B のパスワードをリセットする・利用者を足す | できない (管理者に頼む)。要るのは、2 人目の利用者で確かめる項目だけ |
| 組織の設定 (共有・Chat アプリの追加・鍵の作成のポリシー) を変える | できない (管理者に頼む)。これまでの検証では変えていない |

- 権限を返した直後に、鍵の作り直しと `Live/` の Sheets のテストを 1 回通すと、上の見込みを確かめられます。通らなければ、その場で管理者に相談できます
- 会社が後から組織の設定を厳しくすると (鍵の作成・組織の外との共有を止めるなど)、オーナーでも検証できなくなります。そのときは、検証用のプロジェクトだけを例外にしてもらうよう、管理者に頼みます
- 担当者の異動に備えて、プロジェクトのオーナーと Live 用のブックの編集者をもう 1 人足すことは、しません (担当者の判断。ブックは担当者のマイドライブにあります)

### 全部を元に戻すとき (プロジェクトも残さない場合)

いまは行いません (プロジェクトは残すつもり)。**プロジェクトとブックを消すだけでは、全部は元に戻りません。** 次の順に片付けます。

1. **Chat**: 担当者がアプリをアンインストールし、テスト用のスペースを消す。プロジェクトを消した後にアプリと DM がどう見えるかは確かめていないので、プロジェクトより先に行う
2. **ブック 3 つ** (Live 用・REQ-01 用・コピー): ゴミ箱からも完全に削除する (ゴミ箱の中のブックは、API から読めて書ける)。サービス アカウントへの共有も、ブックと一緒に無くなる
3. **プロジェクト**: 消す (シャットダウンする)。サービス アカウント 2 つと鍵・API の有効化・Chat アプリの構成も一緒に無くなる。すぐに使えなくなり、30 日の間は元に戻せて、その後に完全に消える。同じプロジェクトの ID は、もう使えない (公開資料の読み)
4. **担当者の PC**: `$HOME\.clb-google-test\` をフォルダごと消す (鍵のファイル 2 つ・検証用のスクリプト・タブの ID のメモ)
5. **特権管理者の権限**: 最後に返す

- 利用者 B (もとからあるダミーの利用者): テスト用のスペースと公開設定から外して、パスワードをリセットする (1 の Chat と一緒に)
- することが無いもの: 組織の設定 (変えていない)・共有ドライブ (消してある)
- プロジェクトを残す場合は、Live 用のブックも残します (`Live/` のテストと Example の期待値が、このブックの行に合わせてあるため)。リリースの後にすることは、上の「片付けるとき」です

## 9. 守ること

- **公開リポジトリです。** 会社のドメイン名・ブックの ID・タブの ID・プロジェクトの ID・サービス アカウントのメールアドレス・鍵・トークン・接続文字列・利用者の名前と ID・スペースの ID の実物を、コード・テスト・文書・コミット・ログに入れません (例は作り物)
- 実物の値を置くのは、リポジトリの外 (`$HOME\.clb-google-test\`) だけです
- 業務のデータのあるブック・プロジェクト・スペースを使いません。書き込みは検証用のブックとテスト用のスペースにだけ送ります
- 実物で確かめていないことを「確認済み」と書きません
