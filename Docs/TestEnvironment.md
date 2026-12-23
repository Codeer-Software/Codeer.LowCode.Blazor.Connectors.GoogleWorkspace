# テスト環境 (実物の Google) の作り方

実物の Google に、このコネクターを確かめるための環境を一から作る手順です。
範囲は「会社の Google Workspace の組織の中に、検証用の Google Cloud のプロジェクト・サービス アカウント・スプレッドシート・Chat の準備を作り、
調査の依頼書 [04-GoogleWorkspace-ResearchRequest.md](04-GoogleWorkspace-ResearchRequest.md) (以下 REQ-01) の実測と、実物を相手にしたテスト (`Live/`) の相手にできる状態にする」までです。

この文書は Claude Code が読んで、担当者と会話しながら進めるためのものです。人が読んで手で進めることもできます。
作りは Microsoft 365 のコネクター (`Codeer.LowCode.Blazor.Connectors.M365`) の `Docs/TestEnvironment.md` に合わせてあります。
REQ-01 への公開資料による回答は [05-GoogleWorkspace-REQ-01.md](05-GoogleWorkspace-REQ-01.md)、実測で送る要求は検証キット [GoogleWorkspace-REQ-01.http](GoogleWorkspace-REQ-01.http) です (2026-12-17 に受け取った。どちらも実測は 0 件)。

> **この手順は、2026-12-17〜21 に会社の Google Workspace の組織で通しました** (2026-12-16 に書き、12-17 に「会社の既存の Workspace の組織を使う」方針に直した。通した範囲は下の「進み具合」)。「済み」になっていない所の Google の画面の項目名・場所と Google の側の動きは、公開資料とこのリポジトリの文書の読みです。
> 進めながら、違っていた所をこの文書に直して書き足します。実物で確かめたのは、下の「進み具合」で「済み」になっている所だけです。

## 進み具合

済んだら日付を入れます。途中で止まったら、止まった所と理由を書きます。

| 手順 | 状態 |
|---|---|
| 3.1 リポジトリの状態を確かめる | 済み (2026-12-17。`.Test` 128 件成功・Live の 4 件は Ignore) |
| 3.2 会社の組織での準備 (管理者への確認) | 済み (2026-12-17。鍵を作ってよい・利用者 A は担当者本人。組織の設定で見た結果は 7 章) |
| 3.3 Google Cloud のプロジェクトと Sheets API | 済み (2026-12-17。会社の組織の中に作れた。請求先アカウントは求められなかった) |
| 3.4 サービス アカウントと鍵 | 済み (2026-12-17。鍵を作れた。読み取り・読み書きのスコープでトークンを取得できた) |
| 3.5 ブックを 2 つ作って共有する | 済み (2026-12-17。2 つとも 200・`Asia/Tokyo`・タブが揃っている。REQ-01 の 1・2 は `A01a`・`A01b` を送った: タブの ID が 0 のタブでも `sheetId: 0` が応答に入っていた。モックは省いていたので、2026-12-18 に実物に合わせた。コードは「無ければ 0」で読むので、直していない) |
| 3.6 実測用のタブ | 済み (2026-12-17。入った値は [Details/Req01Rows.md](Details/Req01Rows.md)。D8 の 19 桁の数だけ、数値でなく文字で入った) |
| 6 最初に確かめること (REQ-01 の実測) | 途中 (順 1〜10 は 2026-12-17、順 12 (Chat) は 2026-12-18 に済ませた。結果は 6 章「実測の結果」。順 12 で、前提と違う所が出た: 本文が Markdown として読まれる・同じ `messageId` の重なりは 409 でなく 400。同じ日に、コード・モック・テスト・文書を直した。コピーのブック `ClbReq01Copy` も作った。順 11 (エラーの応答の形) も 2026-12-18 に済ませた (前提どおり)。コピーのブックで見る項目も 2026-12-18 に済ませ、配列数式の列で問題が 2 つ見つかり、同じ日にコード・モック・テスト・文書を直した (配列数式の列がある表への `Live/` のテストも成功)。5,000 行のタブも 2026-12-18 に測った (前提どおり。コードは直していない)。Chat の残りのうち協力者の要るもの (利用者 B) は保留。**REQ-01 の 73 項目のうち、実測したのは 26 項目・小問の一部が残るのが 20 項目で、結果の記載が無かった項目が 8 つある** (2026-12-21 のレビュー。項目ごとの扱いと、残りを進めるときの準備は [Details/Req01Status.md](Details/Req01Status.md)))。**2026-12-21 に、環境を戻して 2 回目の実測を行った** (保護・API の無効・共有ドライブ・目印の上限・配列数式のほかの形・Chat の利用者 B など。REQ-01 の実測は 73 項目のうち 40 項目 (2 回目のレビューで分け方を直し、2026-12-22 に 10・21・33 を足した後の数。`Docs/Details/Req01Status.md`)。結果は 6 章の「2 回目の実測」。コードは直していない・モックを 1 か所直した) |
| 3.7 Live 用のタブ | 済み (2026-12-17。書式を付けてから「値のみ貼り付け」で入れた。グリッドで読むと、`ProjectId` は文字 (`TEXT`)・金額は数値・日付は `DATE` のシリアル値。範囲が 1 行目・A 列から始まる応答に `startRow`・`startColumn` は無かった) |
| 3.8 コネクターの要求で確かめる | 済み (2026-12-17。`Live/` の読み出しの 2 件が成功: 表の定義の推定・一覧の読み出し。書き込みの 1 件 (追加・更新・削除) も、同じ日に順 10 として流して成功。Chat の 1 件は、2026-12-18 に流して成功) |
| 4 Chat の準備 | 済み (2026-12-18。Chat アプリの構成 (受け口は届かない URL)・Chat 用の鍵・利用者 A との DM・テスト用のスペース。Chat 用の鍵でトークンが取れ、利用者 A との DM を引けた。見たことは 4 章の「「構成」の画面で見たこと」と「準備の後に API で確かめたこと」。利用者 B は未定。投稿の実測 (6 章の順 12) と Live の Chat の 1 件も、同じ日に済ませた) |
| Example の実物接続 ([Example.md](Example.md)) | 済み (2026-12-18。Live 用のブックにつないで、画面で読み出しと追加・更新・削除を確かめた。結果は 6 章「実測の結果」の最後) |
| メンションの通知の通し ([Example.md](Example.md)) | 済み (2026-12-22。Chat の側と Sheets 用のサービス アカウントを戻し、Example の画面でメンションして保存 → Chat アプリとの DM に投稿 → リンクで連絡の画面が開く、を通した。同じ日に、[Example.md](Example.md) の手順 (デザイナの設定・`sql`・メタ情報の更新・デプロイ・`start-example.ps1 -Https`) のとおりにも通した。結果は 6 章「実測の結果」の「メンションの通知の通し」と「手順書のとおりの通し」) |
| 8 検証を終えたら (鍵を消す・片付け) | **リリースの後にする** (2026-12-22 に担当者が決めた。リリースの前に前任者のレビューがあり、1 回で通らない見込みが高いので、直すたびに実物で確かめ直せるようにしておく)。2026-12-18・21・22 は、実測のたびに片付けた (結果は 8 章「片付けた結果」)。2026-12-22 に、メンションの通知の通しのために、Chat の側と Sheets 用のサービス アカウントを戻し、そのまま残してある (8 章「2026-12-22 に戻したもの」)。検証のためにもらった特権管理者の権限も、まだ返していない |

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
モックの応答の形は公開資料の読みで作ったものです。実物がどう答えるかは、この環境で初めて分かります。

## 2. 要るもの

Sheets と Chat を、**会社で使っている Google Workspace の組織**の中に作ります (2026-12-17 に決めた方針。それまでは、検証専用の組織を新しく契約する案だった)。
検証用のプロジェクト・ブック・Chat アプリを足すだけなので、ふつうの利用者に見えるものはほとんどありません。
代わりに、管理者の権限が要る所は会社の管理者に頼むことになり、組織の設定を切り替えないと確かめられない項目は確かめられません。

### 会社の Google Workspace の組織

- 担当者の会社のアカウント (Google スプレッドシート・Google Chat・Google Cloud コンソールを使えること)
- 会社の管理者の協力。どこで要るかは 3.2 の表です。**組織の設定は、検証のために広げません** (例外を足してもらうときは、検証用のプロジェクトだけに限る)
- 利用者は 2 人です。実在の社員のアカウントを使うので、名前と ID をリポジトリに書きません

  | 利用者 | 役目 | 誰を使うか |
  |---|---|---|
  | 利用者 A | Chat の DM の宛先。Chat アプリを自分で追加する | 担当者本人でよい |
  | 利用者 B | Chat アプリを追加しない対照 (DM を引けないことを確かめる。投稿は届かない) | 協力してくれる社員 1 人。本人に断ってから ID を使う |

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
- Sheets API と Chat API そのものに追加の料金は無い、というのが [03-GoogleWorkspace-Test.md](03-GoogleWorkspace-Test.md) の読みです (確かめていません)。プロジェクトの作成と Sheets API の有効化は、請求先アカウントを求められずにできました (2026-12-17。会社の組織の設定での結果)。請求先アカウントの無いまま、Sheets API の読み出しも通りました (3.5)

### 担当者の PC

- PowerShell 7 (5 章のひな形が使う。Windows に最初から入っている 5.1 では動きません)・.NET 8 と .NET 10 の SDK・Visual Studio ([Handover.md](Handover.md) の「準備」)
- 画面の操作用のブラウザー。会社のアカウントでログインして操作します (個人の Google アカウントと取り違えない)

### 担当者が先に決めること

| 決めること | 例・既定 |
|---|---|
| 管理者の権限が要る所を、誰が行うか | 担当者が自分で行う (検証のために特権管理者の権限をもらった。2026-12-17)。権限を持っていても、組織の設定は検証のために広げない |
| 本番の組織に鍵を作ってよいか | 作ってよい (2026-12-17 に担当者が確かめた) |
| 利用者 A・B に誰を使うか | A は担当者本人 (2026-12-17 に決めた)、B は協力してくれる社員 (未定。4 章までに決める) |
| Google Cloud のプロジェクトの名前 | `clb-google-test` (検証用と分かる名前) |
| 検証の後、プロジェクトを残すか消すか | 消す。今後の機能の追加 ([TODO.md](TODO.md) の 3 の BigQuery など) でも使うなら、鍵だけ消して残す選択もある |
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
| プロジェクトを作る (3.3) | 利用者がプロジェクトを作る権限を、組織で外しているとき | 検証用のプロジェクトを 1 つ作ってもらう (か、作る権限を付けてもらう)。会社の組織では外していない (2026-12-22 に見た。8 章の「特権管理者の権限を返した後」) |
| サービス アカウントの鍵を作る (3.4・4 章) | 組織のポリシー (`iam.disableServiceAccountKeyCreation`) で鍵の作成を止めているとき | 検証用のプロジェクトだけを例外にしてもらう。本番の組織に鍵を作ってよいかも、ここで確かめる |
| ブックをサービス アカウントに共有する (3.5) | 組織の外への共有を禁じているか、許可したドメインに限っているとき | 設定を確かめてもらう。**許可したドメインに限る設定では、サービス アカウントを通せない可能性があります** (7 章) |
| Chat アプリを追加する (4 章) | 利用者による Chat アプリの追加を許していないとき | 検証用のアプリを使えるようにしてもらう |
| 利用者の `users/数字` を調べる (4 章) | 管理者の API (Directory API) で引くとき | 利用者 A・B の ID を引いてもらう。本人の分をほかの方法で調べられるかは決まっていない (REQ-01 の 48) |
| テスト用の利用者を足す | 足すと決めたとき | アカウントの作成とライセンス |

- 管理者の権限が要らない見込みのもの: API を有効にする・サービス アカウントを作る・Chat アプリを構成する (どれもプロジェクトのオーナーの操作)、ブックを作る、要求を送る、テストを流す
- Microsoft 365 の「管理者の同意」にあたる操作はありません。サービス アカウントが読めるのは、共有されたブックだけです
- Chat アプリの投稿 (スコープ `chat.bot`) に管理者の承認が要るかは、確かめていません (一部の操作には管理者の承認が要る、と管理者向けヘルプにある)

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
- **Claude Code がやること**: 5 章のひな形のファイルをリポジトリの外に作る (2026-12-17 に作成済み。`keys`・`REQ-01` のフォルダも)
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
D8 の 19 桁の数は、書式が「自動」のセルに貼り付けても直接入力しても、文字として入りました (2026-12-17)。入れ直さずに、そのまま使います。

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

3 章のプロジェクトに足します。**この章は、3 章より根拠が薄いです。** 進めながら書き足します。Chat アプリの設定で何が必須か (対話の受け口が要るか) は、それ自体が REQ-01 の 55 の実測の対象です。

- **担当者に聞くこと**: Chat アプリの名前 (検証用と分かる名前)、テスト用のスペースの名前
- **担当者が画面でやること**:
  1. 3.3 のプロジェクトで `Google Chat API` を有効にする
  2. Google Chat API の「構成」で、Chat アプリの名前・アイコン・説明を入れ、**公開する相手を利用者 A だけに限る** (組織の全員に見せない)。接続の設定 (受け口) を空のまま保存できるかを見る (55)
  3. サービス アカウント `clb-chat-test` と JSON の鍵を作り、鍵を `$HOME\.clb-google-test\keys\chat.json` に置く
  4. 利用者 A が、Chat でアプリを検索して追加し、アプリとの DM を開く。追加できなければ、管理者に聞く (3.2 の表)。利用者 B は追加しない
  5. テスト用のスペースを新しく作り (業務のスペースを使わない。メンバーは利用者 A だけ)、アプリを追加する。スペースの ID (`spaces/...`) を控える
  6. 利用者 A・B の `users/数字` を調べる。調べ方は決まっていません (REQ-01 の 48。03 の案は、管理者が Directory API で引く・アプリが受けた対話のイベントから取る)
- **Claude Code がやること**: 5 章のファイルの `ChatSpace`・`ChatUser` に書く
- **確かめ方**: Chat 用の鍵でトークンが取れ、利用者 A との DM が引けること (REQ-01 の 46 の実測を兼ねる)

  ```powershell
  . "$HOME\.clb-google-test\GoogleTest.ps1"; Invoke-GoogleApi Chat GET "v1/spaces:findDirectMessage?name=$($GoogleTest.ChatUser)"
  ```

Chat の `Live/` のテストは、流すたびにテスト用のスペースへ 1 件投稿します (消す口が無いので残ります)。`Set-GoogleTestEnvironment -AllowSend` にしてから流します。
利用者 B には、DM を引けないことを確かめる要求のほかに、テスト用のスペースでのメンションつきの投稿を送りました (2026-12-21。B は検証用の利用者。6 章の「2 回目の実測の Chat」)。

### 「構成」の画面で見たこと (2026-12-18。REQ-01 の 55。会社の組織での結果)

Chat API を有効にした後の、Google Chat API の「構成」のタブです。上の手順 2 の読みと違う所があります。

- 項目 (上から):
  - 「この Chat アプリを Workspace アドオンとしてビルドします。」のチェック (既定でオン。オフにすると元に戻せない、と画面に書かれている)。オンのままにした
  - アプリケーション情報: アプリ名 (必須)・アバターの URL (任意。無ければ既定のアバター)・説明 (必須。40 字まで)・App overview (任意。250 字まで)。プロジェクト番号が「アプリ ID」として出る
  - インタラクティブ機能 (スイッチ。既定でオン)。オンのとき、その下に次が出る:
    - 機能: 「スペースとグループの会話に参加する」「アプリのホームをサポートする」(どちらも既定でオフ)
    - エージェント機能 (スイッチ。既定でオフ)
    - 接続設定: HTTP エンドポイント URL (既定)・Apps Script・Cloud Pub/Sub・Dialogflow
    - トリガー: 共通の URL を 1 つ、またはトリガーごとの URL (アプリのコマンド・スペースへの追加・メッセージ・スペースからの削除が必須。システム コマンドは任意)
    - コマンド・スターター プロンプト・リンク プレビュー (どれも任意)
    - 公開設定: 「特定のユーザーとグループが使用できるようにします」のチェックと、メールアドレスの欄 (必須)
  - マークアップ構文 (既定は `MARKDOWN`。依頼書にも手順にも無かった項目。投稿の本文の見え方に関わるかは、投稿の実測で見る)
  - ログ: 「エラーを Logging に記録する」(既定でオン)
- 試行 1 (受け口なし): アプリ名と説明を入れ、インタラクティブ機能をオフにして保存 → **保存できた。** オフにすると「機能」から「公開設定」までの項目が画面から消える (受け口も、公開する相手も指定できない)。
  この状態で、利用者 A が Chat でアプリを検索すると、Marketplace を検索する画面になり、**アプリは見つからなかった**
  - 分かったこと: 受け口なしで保存はできるが、その状態では公開する相手を指定できず、利用者がアプリを見つけられない。DM を開くには、インタラクティブ機能をオンにして受け口を何か指定する必要がありそう (試行 2 で確かめる)
  - この状態 (インタラクティブ機能がオフ) での投稿は、後で確かめた (6 章「実測の結果」の「インタラクティブ機能をオフにした後の投稿」。オンのときに開いた DM・入れたスペースへは、オフにしても投稿できる)
- 試行 2 (受け口に届かない URL): インタラクティブ機能をオン・「スペースとグループの会話に参加する」をオン・接続設定は HTTP エンドポイント URL・共通の URL に `https://example.invalid/...` (どこにもつながらないドメイン)・公開設定に利用者 A → **保存できた** (URL がつながるかは、保存のときに確かめられない)。
  アプリを検索する画面 (Marketplace を検索する画面) では、**まだ見つからない**
  - 公開資料の読み (2026-12-18。Chat API の構成の説明とクイックスタート): 公開していないアプリは、「新しいチャット」で宛先の欄にアプリ名を入れて探す、と書かれている。Marketplace を検索する画面に出るかどうかは、書かれていない。
    前提に「OAuth 同意画面の構成」が挙がっている (見つかることとの関係は書かれていない)。管理者が Marketplace のアプリを許可リストに限っている組織では、公開設定に書けるのは個人のメールアドレス 5 つまで、とある
  - **「新しいチャット」の宛先の欄にアプリ名を入れると、候補にアプリが出た** (試行 2 の設定のまま。OAuth 同意画面は構成していない)。公開していないアプリは、アプリを検索する画面でなく、ここで探す
  - 画面の表示: ボタンは「新しいチャット」、宛先の欄は「ユーザーを 1 人以上追加してください」。同じメニューの「アプリを検索」は Marketplace を検索する画面で、公開していないアプリは出ない
  - 候補のアプリを選ぶと「アプリのインストール」の確認が出る (開発元は「ドメインのデベロッパー」。インストールすると [アプリ] のセクションに表示され、会話に追加したり、ほかの Workspace サービスで使えるようになる、という説明)。
    利用者ごとに、自分でインストールする操作が要る。「その他の詳細」に並ぶのは、会話の中でアプリができること 3 つ:
    「呼び出し元のメッセージ内のデータにアクセスする」「利便性を高めるためにリンクを自動的に開く」「通知やメッセージを送信する」(メールやドライブなど、会話の外への許可は並ばない。「Workspace アドオンとしてビルド」がオンのままでの表示)
  - インストールすると DM が開く。利用者 A が DM にメッセージを 1 通送ると、「(アプリ名) から応答がありません」と表示された (受け口がつながらないため。メッセージは送れる)。
    受け口を持たない使い方では、利用者がアプリに話しかけるたびにこの表示が出る
  - スペースへの追加: テスト用のスペース (メンバーは利用者 A だけ) の入力欄に `@` とアプリ名を打ち、候補から選んで送信すると、確認なしでアプリが追加された
    (「(利用者) さんが (アプリ名) アプリ さんを追加しました」と、「詳細」「アプリを削除」のリンクが出る)。
    そのメンションにも「(アプリ名) から応答がありません」が返るが、「あなたにだけ表示されます」と付いていて、送った本人にしか見えない
  - まだ見ていないこと: 試行 1 の設定 (インタラクティブ機能がオフ) でも、宛先の欄からなら見つかるか (試行 1 で探したのは、アプリを検索する画面だった)
    → 2026-12-21 に見た: オフのままでは、宛先の欄からも見つからない (6 章の「2 回目の実測の Chat」)

### 準備の後に API で確かめたこと (2026-12-18。読むだけ。投稿はしていない)

Chat 用のサービス アカウント `clb-chat-test` (ロールなし) の鍵で、スコープ `chat.bot` のトークンを取って送りました。

| 要求 | 結果 |
|---|---|
| トークンの取得 | 取れた (プロジェクトのロールも、管理者の承認も要らなかった) |
| `GET v1/spaces` | 200。アプリが入っている所が 2 つ: 利用者 A との DM (`spaceType: DIRECT_MESSAGE`・`singleUserBotDm: true`) と、テスト用のスペース (`spaceType: SPACE`・`displayName` あり)。どちらも `name` は `spaces/...` |
| `GET v1/{space}/members` (DM とスペース) | 200。人のメンバーが `member.name: users/数字`・`type: HUMAN` で返る (`displayName` も入る)。アプリ自身は一覧に出ない。**利用者の `users/数字` は、ここから引ける** (REQ-01 の 48。管理者の Directory API を使わずに済む。ただし、その利用者がアプリを DM かスペースに入れた後でないと引けない) |
| `GET v1/spaces:findDirectMessage?name=users/数字` (利用者 A) | 200。DM のスペースがそのまま返る (`GET v1/spaces` の DM と同じ `name`) (REQ-01 の 46) |
| 同じ要求を、居ない利用者の ID で | 404 `NOT_FOUND` (`The specified direct message doesn't exist.`)。アプリを入れていない実在の利用者 (利用者 B) では、この時点では見ていない (→ 2026-12-21 に見た: 同じ 404。6 章の「2 回目の実測」) |

- スペースの ID と利用者 A の `users/数字` は、5 章のファイルの `ChatSpace`・`ChatUser` に書きました (リポジトリには書かない)
- スペースの ID は、画面の URL から控えなくても `GET v1/spaces` で分かります

## 5. 接続情報の置き方

接続情報は**リポジトリの外**のフォルダ `$HOME\.clb-google-test\` に置きます。

| 場所 | 内容 | 秘密 |
|---|---|---|
| `GoogleTest.ps1` | ブックの ID・タブの ID・スペースと利用者の ID・鍵のファイルのパス。Claude Code が書き込んでよいのはこのファイル | |
| `keys\sheets.json`・`keys\chat.json` | サービス アカウントの JSON の鍵。担当者が置く。**Claude Code は開かない** | ○ |
| `REQ-01\` | 実測の生の記録 (要求と応答。`Invoke-GoogleKit` が 1 件ずつ書く。トークンは伏せてある) | (ID が入る) |

Microsoft 365 のときとの違い: 秘密は鍵のファイルにあり、PowerShell のセッションに入力する値がありません。
このため、Claude Code はコマンドごとに `GoogleTest.ps1` を読み込めば足り、環境変数を受け継ぐために CLI から起動し直す必要は無い見込みです (デスクトップ アプリの会話でも同じ。まだ試していません)。
代わりに、鍵が平文のファイルとして PC に残ります。検証を終えたら、鍵をコンソールのサービス アカウントの鍵の一覧とファイルの両方から消します。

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
トークンを取る所と要求を送る所は、このリポジトリのモックを相手に動かして確かめてあります (2026-12-16。JWT の署名は公開鍵で検証)。検証キットの要求を番号で送る所 (`Invoke-GoogleKit`) も、モックを相手に 14 個の要求で確かめました (2026-12-17。トークンが表示と記録に出ないこと・用意していない条件の要求を断ることも)。
実物の Google では、トークンを取る所だけ動かしました (2026-12-17。3.4。コネクターと同じ形の JWT でトークンが返った)。要求を送る所と `Invoke-GoogleKit` は、実物ではまだ動かしていません。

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
- 回答 (05) とキットは、公開資料の読みで作られたものです (作られた時点の実測は 0 件)。キットの要求のうち実物に送ったものと結果は、下の「実測の結果」。送っていない要求も残っています (項目ごとの扱いは [Details/Req01Status.md](Details/Req01Status.md))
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

想定と違うと作りが変わるものから確かめます。行を変える要求の相手は、タブ `Lab` と、`Requests` の `clb-live-` で始まる行だけです。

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

### 実測の結果

実物に送って見た結果です (会社の組織の設定での結果)。生の応答の記録は、片付けのときに消しました (8 章「片付けた結果」。ここに書いたことが、残っている記録の全部です)。
**REQ-01 の項目の側から引くときは、[Details/Req01Status.md](Details/Req01Status.md)** (項目ごとに、実測したか・残っている小問・進めるときの準備。2026-12-21 のレビュー)。この章の表に番号の無い項目は、送っていません。
**順 1〜10 の結果は、2026-12-18 にモック・テスト・文書へ反映しました** (モック `Source/GoogleWorkspace.Mock` の応答の形、`.Test` の `MockShapeTest`、CLAUDE.md・TODO.md・Handover.md・README・`GoogleSheets.md`・`GoogleWorkspaceMock.md`)。
コネクターのコード (`.Server`) を直す所は出ていません。反映の後、`.Test` は 145 件成功 (Live の 4 件は Ignore)。SeleniumTest (12 件) と DesignerTest (5 件) は、Chat の直しも入った状態で 2026-12-18 に流して、どちらも全部成功しました。

2026-12-17 (順 1〜3。読み出しだけ。相手は `ClbReq01` の `Projects`):

| REQ-01 | 送った要求 | 結果 | 前提との違い |
|---|---|---|---|
| 1 | `A01a`・`A01b` | 200。タブの `sheetType` は `GRID`。`timeZone` は `Asia/Tokyo` | なし |
| 2 | `A01a`・`A02a` | タブの ID が 0 のタブでも `sheetId: 0` が入る。`index: 0` も入る。`merges` の 0 は見ていない (`Lab` の A1:B1 を結合して送る分が残っている。→ 2026-12-18 にコピーのブックで見た: 0 でも省かれない) | **違う** (省かれる前提だった)。コードは「無ければ 0」で読むので動く。モックは 0 のとき省いている |
| 61 | `H61a`・`H61d`・`H61e` | `startRow`・`startColumn` は 0 のとき無く、1 のときは入る。全部が空の行は `{}`、途中の空のセルは `{}`。行の末尾の空のセルとタブの末尾の空の行は無い (13 行目まで値のあるタブで `rowData` は 13 個)。`numberValue: 0` と `boolValue: false` は入る | なし |
| 61 | `H61b`・`H61c` | `fields` に書式を足すと、書式だけのセルも返る。列全体に書式を付けたタブでは、タブの全部の行が返る (値は 13 行目までで `rowData` は 1000 個・約 726 KB)。`userEnteredValue/formulaValue` の指定では、数式でないセルに `userEnteredValue: {}` が付く | 前提に無かった。型の推定 (メタ情報の更新) の応答が、行の数に比例して大きくなる |
| 62 | `H62a` (コピーのブックが無いので、`copyBook` に実測用のブックを入れて送った) | `DIVIDE_BY_ZERO` (`message` あり・表示 `#DIV/0!`)・`N_A` (`message` なし・表示 `#N/A`)・`REF` (`message` あり・表示 `#REF!`)。文字で入れた `#N/A` は `stringValue` | なし。ほかの種類 (`VALUE`・`NAME`・`NUM`・`NULL_VALUE` など) は見ていない (→ 2026-12-18 にコピーのブックで見た。`LOADING` だけが残り) |
| 63 | `H63a` | 日付・日時・時刻・経過時間・通貨は `numberValue`。チェックボックスは `boolValue` (オフは `false` が入る)。数式 `=""` のセルは `effectiveValue` が無い (`stringValue: ""` ではない) | `=""` だけ違う (どちらも空として読むので動く) |
| 13 | `B13a`・`B13b` | 数式は、`values.get` の `FORMULA` では `=` で始まる文字、グリッドでは `userEnteredValue.formulaValue` | なし |
| 13・14 | `H61b` | `numberFormat.type` は `TEXT`・`NUMBER`・`CURRENCY`・`DATE`・`DATE_TIME`・`TIME`。画面の「経過時間」も `TIME` (`pattern` が `[h]:mm:ss`)。書式が「自動」のセルとチェックボックスには `numberFormat` が無い | なし。`B13c`・`B14a` (コピーのブック) は送っていない (→ 2026-12-18 に送った。下の「コピーのブック」の表) |

2026-12-17 (順 4〜7。書き込みの土台。相手は `ClbReq01` の `Lab` の使い捨ての行だけ):

| REQ-01 | 送った要求 | 結果 | 前提との違い |
|---|---|---|---|
| 29・71 | `Z01` → `D29a` → `H66a` → `H71b` → `D29b` → `H71b` → `D29c` → `H71b` | `null` の列は書かれない。A のキー・C と E の数式・C と E の書式 (太字と背景色) が残り、B と D だけ変わった。応答は `totalUpdatedCells: 2`・`updatedRange: "Lab!A5:D5"`。`""` を入れた列は値と数式が消える (書式は残る。更新したセルに数えられる) | なし |
| 66 | `H66a`・`H66b` | `metadataId` は数値。`location` は `locationType: "ROW"` と `dimensionRange` (`sheetId`・`startIndex`・`endIndex`)。2 行を指すと 400 `INVALID_ARGUMENT` (`DimensionRange must represent a single row or column.`) | なし |
| 68 | `H68a`・`H68b` | 目印の行を読むと `range` は `Lab!A5:Z5` (タブの名前に引用符が付かない。列はタブの幅の Z まで)。`values` は行の末尾の空の列を省く。数式は `=` で始まる文字。`developerMetadata:search` は位置を数値 (`dimensionRange`) で返す | 引用符が無い (前提は `'Lab'!A5:Z5`)。コードは `!` の後ろから行番号を取るので動く。引用符の要る名前のタブは見ていない (→ 後で見た: 空白を含む名前と、セルの番地に見える名前 `R2` には引用符が付く) |
| 30・67 | `H67a` (2 回)・`D30a`・`H68a`・`H68b`・`H69a` | 外すと `deletedDeveloperMetadata` に外した目印が入る。もう一度外すと 200 で `deleteDeveloperMetadata: {}`。合う目印が無い書き込みは 200 で `spreadsheetId` だけ (`totalUpdatedCells` も `responses` も無い)。読み出しも `spreadsheetId` だけ (`valueRanges` が無い)。検索は `{}`。`GET developerMetadata/{id}` は 404 `NOT_FOUND` | なし |
| 69 | `H66a` → `H69a` → `H68b` → `Z04` → `H69a` → `H69b` | 行を消すと目印も消える。`GET developerMetadata/{id}` は 404 `NOT_FOUND` (`No developer metadata with ID ….`)、キーと値の検索は `{}`。消した後の書き込みと読み出しも 0 件の形 | なし |

2026-12-17 (順 9。追記。相手は `ClbReq01` の `Requests` の使い捨ての 1 行と `Lab`):

| REQ-01 | 送った要求 | 結果 | 前提との違い |
|---|---|---|---|
| 19 | `C19a` → `C19b` → `Z05` → `Z06` → `Z05` | 200。`tableRange` は `Requests!A1:F3`、`updatedRange` は `Requests!A4:F4`、`updatedRows: 1`・`updatedColumns: 5`・`updatedCells: 5` (`null` の列は数えない。`""` の列は数える)。足した行では、`null` の列も `""` の列も値の無いセル (`{}`)。日付の列に送ったシリアル値は、列の書式 (`DATE`) で日付になる | なし |
| 20 | `Z01` → `Z02` → `C20a`〜`C20e` (それぞれ作り直してから) | 基準: 表のすぐ下 (4 行目) に入る。**途中に全部が空の行があるとき: `tableRange` は空の行の上まで (`Lab!A1:F2`) で、新しい行は空の行の上 (3 行目) に挿入され、空の行とその下の行が 1 行ずれる。** 表の下に離れた注記: 表のすぐ下に入り、注記が 1 行ずれる。結合したセル: 変わらない。見出しのない H 列の値: 表は伸びず 4 行目に入り、H の値の行が 1 行ずれる。A が空で B に値のある行: 表に含まれ、その下 (5 行目) に入る。どの場合も、既にある値を上書きしなかった | 途中に空の行があると「最後の行の下」でなく、最初のかたまりの下に入る。コネクターは空の行を飛ばして全部の行を読むので、足した行は読める |
| 22 | `C22a` | `RAW` で送った文字は文字のまま (`000034`・`=1+1`・`2026-12-14`・`TRUE` はどれも `stringValue`。数式・日付・真偽に変わらない)。JSON の数値は数値、`true` は真偽。末尾の `null` の列は `updatedRange` に入らない (`Lab!A4:G4`) | なし |

- 見たままの記録: `C19a` で足した行の B には、列全体に付けてあった `TEXT` の書式が見えませんでした (F の `DATE` は付いていた)。足した行が書式をどう引き継ぐかは `C24a` で見ます (→ 2026-12-18 に見た。下の「コピーのブック」の表の 24・23)
- `C20b`〜`C20e` の「画面で:」(空の行の挿入・注記・結合・H6 と B4 の値) は、画面でなく API で用意しました
- `D29a` の「画面で:」(C5 と E5 に太字と背景色) は、画面でなく API (`repeatCell`) で付けました
- 送り終えた後、`Lab` は空で、このキーの目印は残っていません (`H73a` が `{}`)。`Requests` は元の 2 行に戻しました。行の挿入と削除で、`Lab` は 1006 行になっています

2026-12-17 (順 10。`Live/` の書き込みのテスト。相手は `ClbLive` の `Projects`):

- `Set-GoogleTestEnvironment -AllowWrite` で流し、`Live/` の Sheets の 3 件が成功しました (Chat の 1 件は飛ばされる)。
  書き込みの 1 件は、本体の `ModuleDataIO` を通して、`clb-live-` で始まるキーの行を追加 → 読み直し (文字・0・日付) → `Status` だけ更新 → ほかの行が変わっていないこと → 削除 → 読めないこと、までです
- 流した後、`ClbLive` は元の行 (`Projects` 3 行・`Requests` 2 行) だけで、目印 (`codeer.lowcode.row`) は残っていません。タブの行の数も 1000 のままです
- 順 8 (目印が行と一緒に動くか) より先に流しました。順 4〜7 で、更新と削除の土台の前提を確かめた後です

2026-12-17 (順 8。REQ-01 の 28。目印が行と一緒に動くか。操作は担当者が画面で行った):

キットは `Lab` を操作ごとに作り直す作りですが、往復を減らすために、`ClbReq01` に操作ごとの使い捨てのタブを足して行いました
(どのタブも `D28a` と同じ 3 行。目印はキットの `D28v` で 2 行目 = `clb-live-d28-2` と 3 行目 = `clb-live-d28-3` に 1 つずつ。読むのは `D28w` の検索と `D28c` の形)。

| キット | 画面の操作 | 結果 | 前提との違い |
|---|---|---|---|
| `D28c` | 1 行目と 2 行目の間に行を挿入 | 目印は 3 行目・4 行目に動いた (キーと同じ行) | なし |
| `D28e` | 1 行目を行ごと削除 | 目印は 1 行目・2 行目に動いた | なし |
| `D28g` | 範囲を並べ替え (B 列の昇順。2 行目と 3 行目が入れ替わる) | 目印はキーと一緒に入れ替わった | なし |
| `D28i` | フィルターを作って A 列を降順に並べ替え → 動く 2 行にも目印を足して (`H66a`)、昇順に並べ替え (メニューの表示は「昇順で並べ替え」) | 目印はキーと一緒に入れ替わった (3 つとも、付けたときと同じキーの行にある)。フィルターを外した後も同じ (外すのは API の `clearBasicFilter` で行った) | なし。キットの `D28i` の目印 (`clb-live-d28-2` だけ) は 3 行の真ん中で、降順にしても動かないので、それだけでは決まらない |
| `D28k` | 2 行目を行ごと切り取り、空の 5 行目に貼り付け | 目印は 5 行目に動いた (キーと同じ行)。空になった 2 行目には残らない | なし |
| `D28m` | 2 行目の行見出しを 1 行目の上へドラッグ | 目印は 1 行目に動いた | なし |
| `D28o` | 2 行目を行ごとコピーし、空の 5 行目に貼り付け | 目印は複製されない (2 行目に 1 つのまま。5 行目には無い) | なし |
| `D28q` | 2 行目を行ごと削除 | その行の目印は消えた。3 行目の目印は 2 行目に動いた | なし |
| `D28s` | タブを複製 | 複製したタブに目印は付かない | なし |
| `D28w` | 2 行目を行ごとコピーし、3 行目に上書きで貼り付け | 目印は動かず、複製もされない。3 行目の目印は 3 行目のままで、その行のキーが `clb-live-d28-2` に変わる。コードは、目印の行を読み直してキーが同じかを確かめるので、ここで気づく (`Conflict`) | なし |
| `D28t`・`D28u` | ファイル > コピーを作成 | コピーのブックに、目印が全部 (`PROJECT` も `DOCUMENT` も) 同じ `metadataId`・同じ値・同じ位置で入る。タブの ID も元と同じ | 前提に無かった。コピーしたブックには、その時に残っていた目印が付いてくる (コードは書くたびに新しい値の目印を付けて `metadataId` で指すので、残りがあっても混ざらない) |

- 目印の行を読んだ `range` は、空白を含む名前のタブでは `'1 挿入'!A3:H3` のように引用符が付きました (`Lab` のような名前では付かない。REQ-01 の 68)
- タブの ID が 0 のタブの 1 行目に目印を付けると (2026-12-18。コピーのブックの `Projects`。`H66a`・`H68a`・`H68b`・`H69a`・`H67a`)、位置の `dimensionRange` に `sheetId` は無く、`startIndex: 0` は入っていました (REQ-01 の 2・66)。
  0 の項目の省かれ方は所によって違います: タブの一覧とグリッドの `properties.sheetId` は 0 でも入る・グリッドの `startRow` / `startColumn` は 0 だと無い・目印の位置の `sheetId` は 0 だと無い・`startIndex` は 0 でも入る。コードはどれも「無ければ 0」で読みます
- タブを消すと、そのタブの目印も消えました (コピーのブックで、使い捨てのタブを消す前は 20、消した後は 0)
- 使い捨てのタブは全部消しました。`ClbReq01` は `Projects`・`Requests`・`Lab` だけで、目印は残っていません (`H73a` が `{}`)。コピーのブック (`ClbReq01Copy`。5 章の `Kit.copyBook`) からも消してあります

2026-12-18 (順 12。Chat。相手は利用者 A との DM と、テスト用のスペースだけ。アプリの構成は 4 章の試行 2 のまま = マークアップ構文は既定の `MARKDOWN`):

| REQ-01 | キット | 結果 | 前提との違い |
|---|---|---|---|
| 55 | `F55a` | 4 章の「準備の後に API で確かめたこと」のとおり。DM は `spaceType: DIRECT_MESSAGE` | 受け口なしの設定では、公開する相手を指定できない (4 章)。受け口に届かない URL を入れた設定で DM ができた |
| 46 | `F46a`・`F46c` | DM のある利用者は 200 でスペースが返る。キットの `users/999999999999999999999` (9 が 21 個) は 400 `INVALID_ARGUMENT` (`Invalid user resource name`)。21 桁の別の作り物の ID (`users/100000000000000000001`) は 404 `NOT_FOUND` (`The specified direct message doesn't exist.`) | 居ない利用者の ID は、値によって 400 にも 404 にもなる。コードは 404 を `DirectMessageNotFound` にする (400 は別の失敗になる)。`F46b` (アプリを入れていない実在の利用者) は、利用者 B が未定なので、まだ (→ 2026-12-21 に見た: 404) |
| 49 | `F49a` → `F49b` → `F49c` | 投稿は 200。応答に `name` (`spaces/.../messages/サーバーの ID`)・`sender` (`type: BOT`)・`createTime`・`text`・`formattedText`・`thread`・`space`・`clientAssignedMessageId`・`markupSyntax` が入る。同じ `requestId` と `messageId` でもう一度送ると、200 で同じ `name` の投稿が返り、新しい投稿はできない。本文を変えて送っても、返るのは初めの投稿 (本文も初めのまま) | なし |
| 50 | `F50a` | 同じ `messageId` を別の `requestId` で送ると、**400 `INVALID_ARGUMENT`** (文言は `Failed to create a message with the specified request id ... A message may have already been created with the same request id, but a different thread key.`)。投稿はできない | **前提は 409 (`ALREADY_EXISTS`)。** コードは 409 のときだけ投稿を読んで確かめる。400 は失敗として返すので、`RequestId` だけを変えて送り直した呼び出し側には「失敗」と伝わる (投稿は 1 件のまま。重なりはしない) |
| 50 | `F50b`・`F50f` | `client-...` の ID で、DM の投稿もスペースの投稿も読める (200)。応答の `name` はサーバーの ID で、`clientAssignedMessageId` に `client-...` が入る。**無い ID を読むと 403 `PERMISSION_DENIED`** (`... or the resource doesn't exist.`) | 無い投稿は 404 でなく 403。コードは「読めなければ `Unknown`」なので、結果は同じ |
| 50 | `F50c`・`F50d`・`F50e` | 63 文字は通る。64 文字・大文字・下線は 400 `INVALID_ARGUMENT` (`Client assigned message IDs must be less than 64 characters and start with "client-", containing only lower-case letters, numbers, and hyphens.`) | なし (コードは送る前に同じ形を確かめている) |

本文の書式 (キットに無い要求。構成の「マークアップ構文」が投稿の本文に効くかを見た。REQ-01 の 51 に関わる):

| 送った本文 | 結果 |
|---|---|
| 題 + 改行 1 つ + URL (コードが DM に送る形) | **改行が空白になる** (`text` は `題 URL`。`formattedText` は `題 <URL>` と末尾の改行)。`markupSyntax: MARKUP_SYNTAX_MARKDOWN` |
| メンション `<users/数字>` + 題 + 改行 1 つ + URL (コードがスペースに送る形) | メンションは効く (`annotations` に `USER_MENTION`)。改行は同じく空白になる |
| 題に `*星*`・`_下線_`・`~波~`・`` `逆引用符` ``・`[角かっこ](URL)`・`1*2*3`・`#見出し`・`- `・`1. ` | Markdown として解釈される: 記号は消えて書式になり (`1*2*3` は `123`)、**`[文字](URL)` はリンクになる**。空行 (改行 2 つ) は段落の区切りとして残る |
| 題 + 改行 2 つ + URL / 題 + 行末の空白 2 つ + 改行 + URL (Markdown のまま) | どちらも改行が残る |
| 本文に `"markupSyntax": "MARKUP_SYNTAX_CHAT"` を付けて、題 (上の記号入り) + 改行 1 つ + URL | **要求ごとに指定できる。** 応答は `markupSyntax: MARKUP_SYNTAX_CHAT` で、`text` は送ったまま (改行も記号も残る)。メンションも効く |

- 分かったこと: 新しく作った Chat アプリは、構成の「マークアップ構文」の既定が `MARKDOWN` で、API で送る本文も Markdown として読まれる (公開資料: 新しいアプリは Markdown、前からあるアプリは Chat。要求ごとに `markupSyntax` で上書きできる)。
  コードは本文を「題 + 改行 + URL」で送り、題に使えない文字は `<`・`>`・改行以外の制御文字だけなので、既定のままだと ① 題とリンクが 1 行につながる ② 題の中の記号が書式になる ③ 題に `[文字](URL)` があると、`AllowedLinkOrigins` に無い宛先のリンクが投稿に入る
- 画面での見え方 (担当者の画面。応答の JSON の読みと同じだった):
  - 既定 (Markdown): 題と URL が 1 行につながる (URL はリンクになる)。`*星*`・`_下線_` は斜体、`` `逆引用符` `` は等幅、`[角かっこ](URL)` は「角かっこ」だけが見えるリンク (宛先は見えない)、`1*2*3` は `123`、`- `・`1. ` は箇条書きと番号の一覧。
    改行 2 つは間に空行のある 2 行、行末の空白 2 つ + 改行は詰まった 2 行。メンションは名前の入った印になる
  - `MARKUP_SYNTAX_CHAT` を指定: 題と URL が 2 行に分かれる。`[角かっこ](URL)` は文字のままで、中の URL だけがリンクになる (宛先が見える)。**`*星*` は太字、`_下線_` は斜体、`1*2*3` は 2 が太字になる** (Chat 構文でも `*`・`_` は書式)。`#見出し` はそのまま
  - Markdown のときの `<URL|文字>` (キットの `F49a`) は、`URL|文字` の全体が 1 つのリンクになる (宛先が `|文字` 込みの URL になる)。コードはこの書き方を使っていない (URL をそのまま書く)
  - Live テストの投稿 (いまのコードの形) は、題と URL が 1 行につながって見える
- Live テストの Chat の 1 件 (`スペースに投稿できて同じメッセージIDの再送は重ならない`) は成功 (同じ `RequestId`・`MessageId` で送り直すと、同じ投稿の名前が返る)
- 送った投稿は、DM に 7 件、テスト用のスペースに 4 件 (どれも「REQ-01 検証」か「Elaphos の通知の確認 (テスト)」で始まる。コネクターには消す口が無いので残る)。直した後の Live テストで、スペースにもう 1 件
- 反映 (2026-12-18): コードは、投稿に `markupSyntax: MARKUP_SYNTAX_CHAT` を付け、400 で断られたときも投稿を読んで確かめるようにした (あれば `Sent`、無ければ `Failed`・`Rejected`)。モックは、重なりの 400・無い投稿の 403・書式の種類と Markdown の改行を実物に合わせた (`MockShapeTest`)。
  直した後に Live テストの Chat の 1 件をもう一度流して成功 (`RequestId` だけを変えた送り直しが `Sent` で同じ投稿を返すことも見る)。`.Test` は 151 件成功。
  直した後の投稿は、担当者の画面で、題とリンクが 2 行に分かれて見えた
- 順 12 のうち、まだのもの: `F46b` (利用者 B。→ 2026-12-21 に見た)。キットのほかの Chat の要求のうち `F51`・`F52b` は、下の「Chat の残り」で送った

2026-12-18 (Chat の残りのうち、担当者の操作が要らないもの。投稿には `markupSyntax: MARKUP_SYNTAX_CHAT` を付けた = コネクターが送る形):

| REQ-01 | キット | 結果 | 前提との違い |
|---|---|---|---|
| 51 | `F51c` | **本文 (`text`) は UTF-8 で 32,000 バイトまで通り、32,001 バイトで 400 `INVALID_ARGUMENT`** (`After markup processing, the total message size (text and cards) is too large.`)。半角だけの本文でも、日本語 (1 文字 3 バイト) の本文でも同じ境目 = 文字数でなくバイト数で数える | なし (コードは 32,000 バイトを超えたら送らない)。文言は「マークアップを処理した後の大きさ」と言っている。メンションつきの本文で境目がずれるかは見ていない (→ 同じ日に見た: 境目は同じ。下の「Chat の残りの続き」) |
| 52 | `F52b` | **存在しないスペースへの投稿は、404 でない。** 実在の ID の 1 文字を替えた ID (形は実物と同じ) は 403 `PERMISSION_DENIED` (`Permission denied to perform the requested action on the specified resource, or the resource doesn't exist.`)。キットの作り物の ID (`spaces/AAAAclbreq01absent`) と `spaces/clb-req01-absent` は 400 `INVALID_ARGUMENT` (`Missing or malformed space resource name in the request. ...`)。スペースを読む要求 (`GET v1/{space}`) と投稿を読む要求でも、同じ分かれ方 | 前提は「404 → `SpaceNotFound`」。実物では、形の合う無いスペースは `Forbidden` になる (無いスペースと、権限の無いスペースは見分けられない)。**形の合わない ID は 400 で、そのときのコードでは `Unknown` になった** (下。同じ日に直した) |
| 51 | (キットに無い) | コネクターが送る形 (題 + 改行 + URL)。URL にクエリ (`?tab=detail&id=000031`) があるものと、`_`・`*`・`~`・かっこ・エンコードした日本語と空白を含むものを送った。どちらも 200 で、応答の `text` と `formattedText` は送ったまま。`annotations` は無い (リンクの範囲は応答から分からない)。**画面では、どちらも URL の全体が 1 つのリンクになった** (クエリの最後まで。URL の中の `_`・`*`・`~`・かっこは書式にならず、リンクも切れない) | なし (コードは `Uri.AbsoluteUri` を送るので、日本語・空白・`|`・`<`・`>` はエンコードされている) |
| 51 | `F51a`・`F51b` | `<URL|文字>` の形 (コネクターは使っていない)。200。応答の `text` は見える文字だけになり、`formattedText` に送ったままの形が入る。画面では、`F51a` は「記録を開く」のリンクになる。`F51b` は、エンコードした URL の行は「エンコード」のリンクになり、`|`・`>`・空白をそのまま入れた行はリンクが崩れる (初めの `|` から初めの `>` までの「b」だけがリンクになり、残りは文字のまま出る) | コードはこの形を使っていない。使うときは URL をエンコードする |

- **コードの不具合を 1 つ直した (同じ日に入れた「400 のときに投稿を読む」の直しで生じていた)**: 形の合わないスペースの ID (設定の書き誤り) へ送ると、投稿が 400 → 投稿を読む要求も 400 → `Unknown` (`NotConfirmed`・やり直せる) になっていた。
  投稿を読む要求が 400 で断られたときも「投稿は無い」として、`Failed` (`Rejected`) を返すようにした (断られた宛先に、投稿はできていない)
- モックは、無いスペースに 404 を返していた。実物に合わせて、形の合う ID は 403、形の合わない ID は 400 にした (`MockShapeTest`)。大きすぎる本文の文言も実物のものにした。
  直した後、`.Test` は 155 件成功。Live テストに 1 件足して (`無いスペースへの投稿は断られてFailed`: 形の合わない ID は `Rejected`、テスト用のスペースの ID の 1 文字を替えた ID は `Forbidden`)、Chat の 2 件を実物で流して成功
- 送った投稿は、DM に 6 件 (32,000 バイトの本文が 2 件・リンクの形が 4 件)。断られた要求は投稿になっていない。DM の投稿は合わせて 13 件、テスト用のスペースは 6 件 (直した後の Live テストで 1 件増えた)
- まだのもの: `F48` (メールアドレスでの指定。担当者のメールアドレスを要求に入れるので、断ってから)・`F52a`・`F52c`・`F52d` (アプリのいないスペース・外したスペース・メンバーでない利用者。準備が要る)・`F52e`・`F53`・`F54` (`F52e` とメンションつきの本文の大きさは、下の「Chat の残りの続き」で送った。`F52d` は 2026-12-21 に送った)

2026-12-18 (Chat の残りの続き。担当者の操作が要らないもの。相手はテスト用のスペース):

| REQ-01 | キット | 結果 | 前提との違い |
|---|---|---|---|
| 51 | (キットに無い) | **メンションつきの本文も、境目は同じ。** 先頭に `<users/数字> ` (30 文字) を付けて、送る本文の合計を 32,000 バイトにすると 200、32,001 バイトで 400 `INVALID_ARGUMENT`。文言は、メンションの無いときと違って `Message text with citations text is too long.`。通った投稿の応答は、`text` が 31,984 バイト (メンションが `@表示名` に置き換わる)・`formattedText` が送ったままの 32,000 バイト・`annotations` に `USER_MENTION` (`startIndex: 0`・`length` は `@表示名` の長さ) | なし (コードは、メンションを含めた本文で 32,000 バイトを数える)。表示名が `<users/数字>` より長い利用者で境目がずれるかは見ていない |
| 52 | `F52e` | 全員へのメンション `<users/all>` は 200。応答の `text` は `@all` になり、`annotations` に `USER_MENTION` が入る。Chat 構文を指定したときは `formattedText` が送ったまま、指定しないとき (キットの形) は `<chat-user data-user="users/all"></chat-user>` になる | コードには関係しない (メンションの宛先は `users/数字` だけを受け付けるので、`users/all` は送る前に断る) |
| 48 | `F48a` | **メールアドレスでは DM を引けない。** `users/メールアドレス` で `findDirectMessage` を送ると、403 `PERMISSION_DENIED` (`Service account authentication doesn't support access to user information using email aliases. To get user information using email aliases, authenticate as a user.`)。組織のアカウントのアドレス (利用者 A) でも、組織の外のアドレスでも同じ。同じ送り方で `users/数字` は 200 | なし (コードは `users/数字` だけを受け付け、メールアドレスは送る前に断る)。メールアドレスを URL に入れないために、`POST` + `X-HTTP-Method-Override: GET` で引数を本文に入れて送った (キットの形は `GET` のクエリ) |
| 48 | `F48b` | 本文の `<users/メールアドレス>` は、どれも 200 で投稿になる。**メンションになるかは、書式とアドレスで変わる** (下の表) | なし (コードは Chat 構文を指定し、メンションの宛先は `users/数字` だけ)。Chat 構文では、メールアドレスでのメンションは効かない |

  | アドレス | 書式 | 結果 |
  |---|---|---|
  | 組織のアカウント (利用者 A) | Chat 構文を指定 (コネクターの形) | メンションにならない。送った文字のまま出る (`annotations` が無い。メールアドレスがそのまま本文に見える) |
  | 組織のアカウント (利用者 A) | 指定なし (キットの形。既定の Markdown) | **メンションになる。** `text` は `@表示名`、`formattedText` は `<chat-user data-user="users/数字"></chat-user>`、`annotations` に `USER_MENTION` (宛先は利用者 A の `users/数字`) |
  | 組織の外のアドレス | Chat 構文を指定 | メンションにならない。送った文字のまま出る |
  | 組織の外のアドレス | 指定なし | メンションにならない。`text` が `<chat-user>` という文字になる (画面でもそう出る) |
| 52 | `F52a` | **アプリを入れていない実在のスペースへの投稿は、403 `PERMISSION_DENIED`** (`This Chat app is not a member of this space.`)。その投稿を読む要求・スペースを読む要求・メンバーを読む要求も、同じ 403 と文言。`GET v1/spaces` の一覧にも入らない。相手は、担当者がこのために作った 2 つ目のテスト用のスペース (メンバーは担当者だけ) | なし (コードは 403 を `Failed`・`Forbidden` にする)。無いスペース (形の合う ID) も 403 だが、文言が違う (`Permission denied to perform the requested action on the specified resource, or the resource doesn't exist.`)。文言を見れば、アプリが入っていないことは分かる |
| 52 | `F52c` | 同じスペースに、担当者がアプリを入れてから外した後の投稿も、`F52a` と同じ 403 と文言 (投稿を読む要求・スペースを読む要求も同じ)。アプリが入っていた間の投稿は試していない | なし。入れたことのないスペースと、外されたスペースは見分けられない |
| 53 | `F53a` | **送れたことと、通知が出たことは、応答から見分けられない。** 担当者との DM に、3 つの状態で 1 件ずつ送った (コネクターが送る形)。応答は 3 回とも 200 で、項目の形も同じ (`name`・`sender`・`createTime`・`text`・`formattedText`・`thread`・`space`・`argumentText`・`markupSyntax`)。画面 (ブラウザーの Chat) での見え方は、下の表 | なし (コードは、投稿できたら `Sent` を返す。通知が出たかどうかは持っていない) |

  | 受け取る人の状態 | 通知 | 画面での見え方 |
  |---|---|---|
  | ふつう | 出た | (通知のほかは控えていない) |
  | アプリとの DM をミュート (会話のメニューの「ミュート」) | 出ない | 一覧のアプリの名前が斜体になるだけ (未読の印も付かない) |
  | 自分のステータスを「通知を一時的にミュート」(30 分間) | プッシュ通知は出ない | 一覧のアプリの名前が太字になり、未読の印と件数が付く。ブラウザーのタブのアイコンにも印が付く。ホームの一覧でも太字で出る |

- 送った投稿は、テスト用のスペースに 5 件 (32,000 バイトの本文が 1 件・全員へのメンションが 2 件・メールアドレスでのメンションが 4 件 = 送り直しを含む)、担当者との DM に 3 件 (通知の確かめ)。断られた要求は投稿になっていない
- 2 つ目のテスト用のスペース (`F52a`・`F52c` のために担当者が作ったもの。アプリは外してある) は、片付け (8 章) で消す
- **インタラクティブ機能をオフにした後の投稿** (同じ日。担当者が、Chat API の構成で「インタラクティブ機能」をオフにして保存した。利用者 A との DM とテスト用のスペースは、オンのときに開いた・入れたもの。オフにして数分のうちに送った):

  | 要求 | 結果 |
  |---|---|
  | `chat.bot` のトークン | 取れる |
  | `GET v1/spaces` | 200。DM とテスト用のスペースの 2 つが、前と同じに見える |
  | `findDirectMessage` (利用者 A) | 200 |
  | DM への投稿 (コネクターが送る形)・その投稿を `client-...` の ID で読む | どちらも 200。応答の項目は、オンのときと同じ |
  | テスト用のスペースへの投稿 (メンションつき)・メンバーを読む | どちらも 200。`annotations` に `USER_MENTION` が入る |

  前提との違いは無い (コードは、構成の設定を見ていない)。**既に開いてある DM・アプリが入っているスペースへは、インタラクティブ機能をオフにしても投稿できる。** オフのままで、新しい利用者がアプリを見つけて DM を開けるかは、見ていない (4 章の試行 1 では、検索の画面で見つからなかった。→ 2026-12-21 に見た: 見つからない。「2 回目の実測」の 55)。
  時間がたってからも同じかは、見ていない。投稿は、表示の誤りで送り直した分を含めて、DM に 2 件・テスト用のスペースに 2 件
- Chat の残りで、まだのもの: `F54` (429。わざと超えさせないので、出たときに控える)・スマートフォンで、ミュートしたとき・通知を止めたときの通知の出方 (→ ミュートしたときは 2026-12-21 に見た: 通知なし。残りは「通知を一時的にミュート」。ミュートしていないときの投稿は、担当者のスマートフォンの Gmail アプリで、どれも通知が出て投稿が見えた。担当者が見た。Chat アプリは入れていない)・表示名の長い利用者へのメンションつきの本文の大きさ
- **`F48` の注 (初めに送ったアドレスの誤り)**: 担当者に断ってから送ったが、初めに送ったのは、担当者の会社のアカウントのアドレスではなく、PC の git の設定 (`user.email`) にあった担当者の別のドメインのアドレスだった (Claude Code が、確かめずに同じものとして使った。後で担当者に聞かれて気づいた)。
  担当者に断って、会社のアカウントのアドレスで送り直した (同じ日)。上の表の「組織の外のアドレス」が初めの分、「組織のアカウント」が送り直した分。
  メールアドレスは、リポジトリのファイルに書いていない。テスト用のスペースの投稿のうち 2 件に、アドレスが文字のまま見えている (メンバーは担当者だけ)
- `F46b`・`F52d` (アプリを入れていない実在の利用者 = 利用者 B) は、保留にした (初めは「行わないことにした」と書いていたが、担当者のつもりは保留で、利用者 B を用意すれば行える。2026-12-21 に確かめた。片付けの後なので、行うには Chat の準備 (4 章: 鍵・テスト用のスペース) をやり直す。担当者の判断。利用者 B の ID を調べるには、B をスペースへ入れてもらう必要がある)。「確認できず」。居ない利用者の ID で 404 になることは確かめてある (4 章)。→ 2026-12-21 に利用者 B を用意して、どちらも実測した (「2 回目の実測」の 46・52)

2026-12-18 (順 11。エラーの応答の形・認証の失敗の形。読むだけの要求と、トークンの口への要求。書き込みはしていない):

| REQ-01 | キット | 結果 | 前提との違い |
|---|---|---|---|
| 6 | `A06b` | 存在しないブックの ID は 404 `NOT_FOUND` (`Requested entity was not found.`。ID は文言に入らない) | なし (コードは `NotFound`) |
| 6 | `A06a` | 共有していないサービス アカウントで読むと 403 `PERMISSION_DENIED` (`The caller does not have permission`)。共有していないブックを作るかわりに、Chat 用のサービス アカウントの鍵で Sheets のトークンを取って `ClbReq01` を読んだ | なし (コードは `Forbidden`)。存在しない ID (404) と、共有していない (403) は見分けられる |
| 56 | `G56a`・`G56b` | 範囲の誤りも、存在しないタブも 400 `INVALID_ARGUMENT` (`Unable to parse range: 'タブ名'!A1`)。コードの読み出しの形 (グリッドの `ranges`) でも同じ。文言にタブの名前と範囲が入る (ブックの ID は入らない)。`error.details` は無い | なし (コードは `InvalidRequest`。コードはタブの今の名前を引いてから読むので、ふつうは起きない) |
| 42 | (`E42a` の代わり) | 壊れたトークンは 401 `UNAUTHENTICATED` (`Request had invalid authentication credentials. ...`)。ヘッダーは `WWW-Authenticate: Bearer realm="https://accounts.google.com/", error="invalid_token"` | なし (コードは 401 で 1 回だけトークンを取り直す)。1 時間たって期限の切れたトークン (`E42a`) と、取り消したトークン (`E42b`) は見ていない (→ 片付けのときに見た。下の「片付けのときに見たこと」) |
| - | (キットに無い) | `Authorization` のヘッダーなしは、401 でなく 403 `PERMISSION_DENIED` (`Permission denied on the service.`・`details` に `reason: ACCESS_DENIED`) | コードは必ずトークンを付けるので、起きない |
| 35 | (`D35` の代わり) | 読むだけのトークンで書くと 403 `PERMISSION_DENIED` (`Request had insufficient authentication scopes.`・`details` に `reason: ACCESS_TOKEN_SCOPE_INSUFFICIENT` と `metadata.method`) | なし (モックも同じ文言)。コードは `AllowWrite=false` のとき書き込みを送らない |
| 40 | `E40a`・`E40c` | トークンの応答は `access_token`・`expires_in: 3599`・`token_type: Bearer` の 3 つだけ (`kid` なしの JWT で通る)。`exp` が `iat` + 3601 秒でも通る | なし |
| 41 | `E41f` と、`iat` をずらした JWT | `exp` が `iat` + 2 時間・`iat` が 10 分未来・`iat` が 2 時間過去は、どれも 400 `invalid_grant` (`Invalid JWT: Token must be a short-lived token (60 minutes) and in a reasonable timeframe. Check your iat and exp values in the JWT claim.`)。`iat` が 10 分過去は通る | なし。**サーバーの時計が進んでいると、トークンが取れない** (10 分の進みで失敗した。どこまで許されるかの境目は見ていない。→ 2026-12-21 に見た: `iat` は 5 分先まで。「2 回目の実測」の 40) |
| 41 | `E41a` | 別の鍵で署名した JWT は 400 `invalid_grant` (`Invalid JWT Signature.`) | なし (コードは `Authentication`) |
| 41 | `E41b` | 居ないサービス アカウントの `iss` は 400 `invalid_grant` (`Invalid grant: account not found`) | なし |
| 41 | `E41e` | **スコープの綴りを誤ると、エラーにならない。** 200 で `id_token` だけが返り、`access_token` は無い | 前提は「失敗の応答」。コードはスコープを自分で決めている (設定で変えられない) ので起きない。`access_token` の無い 200 は `Authentication` の例外にしていて、応答の本文は文言に入れない |

- まだのもの: `E40b` (`kid` 付き。→ 2026-12-21 に見た: 付けても、合わない値でも通る)。`A06c` (ゴミ箱に入れたブック)・`E41c` (無効にしたサービス アカウント)・`E41d` (消した鍵)・`E42a`・`E42b` にあたることは、片付けのときに見た (下の「片付けのときに見たこと」。キットを通さずに、同じ形の要求を送った)
- この実測のために、5 章のスクリプトに JWT の一部を変える口 (`New-GoogleAssertion` の `-Variant`)・トークンの口の応答を見る `Invoke-GoogleTokenRequest`・`Invoke-GoogleApi` の `-Variant` / `-Bearer` を足しました
- **実測の途中で、`E41e` の応答の `id_token` が伏せられずに、Claude Code の画面に 1 回表示されました** (伏せる処理が `access_token` だけを見ていたため。すぐに `id_token` も伏せるように直した)。
  表示されたのは、宛先 (`aud`) が綴りを誤ったスコープの文字になっている ID トークンで、有効なのは 1 時間。サービス アカウントの鍵ではなく、Google の API を呼べるアクセス トークンでもありません。リポジトリと記録フォルダには書かれていません

2026-12-18 (コピーのブック `ClbReq01Copy` で見る項目。画面では入れず、API で用意した: タブ `CopyLab`・`AppendLab`・`O'Brien !東京🦌` を足し、値と数式は `USER_ENTERED` (画面で打つのと同じ解釈) で入れ、結合・非表示・フィルター・書式・入力規則は `batchUpdate` で付けた):

| REQ-01 | キット | 結果 | 前提との違い |
|---|---|---|---|
| 62 | `H62a` の形 | エラーの種類: `="a"+1` は `VALUE`、`=NOSUCHFUNC()` は `NAME`、`=SQRT(-1)` は `NUM`、解析できない数式 (`=A1:A2 B1:B2`) は `ERROR` (表示 `#ERROR!`)、自分を指す数式は `REF` (`Circular dependency detected. ...`)。どれも `effectiveValue.errorValue` に `type` と `message`。`=IFERROR(1/0,"")` は `effectiveValue` が無い (空) | なし (コードは `errorValue` があれば、種類を問わず例外)。`LOADING` は見ていない |
| 62 | (キットに無い) | **エラーの文字 (`#N/A`・`#VALUE!`・`#REF!`・`#NAME?`・`#NUM!`・`#NULL!`・`#ERROR!`・`#DIV/0!`) を `USER_ENTERED` で書式なしのセルに入れると、文字でなくエラーの値になる** (`userEnteredValue` も `effectiveValue` も `errorValue`。`type` だけで `message` は無い。`#NULL!` は `NULL_VALUE`)。`'#REF!` (先頭にアポストロフィ) と、`RAW` で入れたものは `stringValue` | 順 2 の記録「文字で入れた `#N/A` は `stringValue`」は、**貼り付けで入れたセル** (`Projects` の I7。書式なし) の結果。入れ方で変わる。画面で直に打ったときは見ていない (→ 同じ日に見た。下の「画面で直に打ったエラーの文字」)。コードは `RAW` で書くので、コネクターが書いた `#N/A` は文字のまま |
| 13 | `B13c` | 配列数式 (`Projects` の L2 に `=ARRAYFORMULA(D2:D7*2)`): 起点の L2 だけ `userEnteredValue.formulaValue` があり、**流し込み先 (L3〜L7) は `userEnteredValue` が無く `effectiveValue` だけ** | 前提どおり (`formulaValue` があれば数式の列)。ただし、起点がデータの行に無い配列数式 (見出しの行に起点を置く書き方・ほかの列から横に流し込む書き方) の列は、数式の列と推定されていなかった (下の「見つかった問題」。直した) |
| 14 | `B14a` | 書式を付けずに入れた `2026-12-14` は `numberValue: 46370`・`numberFormat.type: DATE` (`pattern: yyyy-mm-dd`)。`25%` は `0.25`・`PERCENT` (`0%`) | なし (日付は Date、`PERCENT` はほかの数値と同じ Number) |
| 15 | `B15a` | ブックのタイムゾーンを `Asia/Tokyo` → `America/New_York` に変えても、入力した日付・日時の `numberValue` は変わらない。`=NOW()` は、ブックのタイムゾーンの壁時計の時刻に変わる (14 時間ずれた)。戻した | なし (壁時計の時刻) |
| 16・2 | `B16a`・`A02a` | 結合 (A1:B2 を `MERGE_ALL`): 左上のほかのセルの値は消える。グリッドでは `{}`、`values.get` では `""`。`merges` には `startRowIndex: 0`・`startColumnIndex: 0` が入る (0 でも省かれない)。タブの ID が 0 のタブの `merges` には `sheetId` が無い | なし (コードは `merges` を読まない。結合で消えたセルは空として読む) |
| 16 | `B16b` | 非表示の行・非表示の列・フィルターで隠れた行は、グリッドにも `values.get` にも、そのまま返る (`rowMetadata` の `hiddenByUser`・`hiddenByFilter` で分かるが、コードは見ない) | なし。**コネクターは、画面で隠れている行も読む** |
| 5 | `A05a`・`A05b` | タブ名 `O'Brien !東京🦌` は、`'O''Brien !東京🦌'!A1` で読める (グリッドの `ranges` でも `values.get` でも)。応答の `range` も同じ書き方。引用符を重ねない `'O'Brien !東京🦌'!A1` も 200 で通った | なし (コードは重ねて送る) |
| 3 | `A03` | タブの ID は、改名しても変わらない。複製は新しい ID。消して同じ名前で作り直すと、別の新しい ID (使い回されない)。改名の後に古い名前で読むと 400 (`Unable to parse range`) | なし (タブを ID で結ぶ理由のとおり。作り直したタブは、接続文字列の ID を直す必要がある) |
| 24・23 | `C24a`・`C23a` | 足した行は、すぐ上の行の書式 (`CURRENCY`・`DATE`)・入力規則 (リスト)・チェックボックスを引き継ぐ。`RAW` のシリアル値 46370 は、日付として表示される。**列全体に付けた `TEXT` の書式は、足した行のセルに付かない** (`000034` は文字のまま保存されるが、`numberFormat` が無い。すぐ下の空の行には `TEXT` が残っている)。「入力を拒否」のリストに無い値 (`zzz`) も、そのまま書かれる | 書式を引き継ぐかは前提に無かった。読み出しには影響しない。足した行のキーを、後から画面で打ち直すと、先頭のゼロが落ちる (`TEXT` の書式が無いため) |
| 25 | `C25a`・`C25b` | 同時に 2 つずつ・10 回 (20 行) 足した。20 行とも別の行に入り、欠けも上書きも無い。**応答の `updatedRange` は、同時の 2 つで同じ行を指すことがある** (20 個のうちに重なりがあった) | なし (コードは `updatedRows` だけを見る)。応答の `updatedRange` を「足した行の位置」として使ってはいけない |

- **見つかった問題 (2 つ。同じ日に、コード・モック・テスト・文書を直した)**:
  1. **配列数式の列がある表に行を足すと、配列数式が壊れていた。** 直す前のコードは、数式の列 (読み取り専用) に空の文字 `""` を入れて足していた。足した行が配列数式の流し込み先に当たると、その `""` が邪魔をして、起点のセルが `#REF!` (`Array result was not expanded because it would overwrite data in H6.`) になり、列の全部の値が消える。
     その後の読み出しは、起点のセルのエラーで例外になる (表が読めなくなる)。`""` は、グリッドを読んでも見えない (`userEnteredValue` が無い)。その列を `null` にして足すと、壊れずに、足した行にも流し込まれた (実測)。
     **直し**: 追加では、読み取り専用の列と値の無い列に `null` を送る (書かない。`GoogleSheetsConnector.InsertAsync`)
  2. **起点がデータの行に無い配列数式の列は、読み取り専用と推定されていなかった。** 流し込み先のセルに `formulaValue` が無いため。その列に値を書く (追加・更新) と、同じように配列数式が壊れる。
     **直し**: 型の推定 (`GoogleSheetsConnection.InferColumnsAsync`) で `userEnteredValue` の全体を読み、「`effectiveValue` があって `userEnteredValue` が無いセル」のある列と、見出しのセルが数式の列を、読み取り専用にする。
     応答の大きさは、ほとんど変わらない (`ClbReq01` の `Projects` の 1000 行で、725,680 → 729,077 文字)
- 直すときに足した実測 (`AppendLab`。キットに無い要求):
  - 見出しの行に起点を置いた配列数式 (I1 に `={"Arr2";ARRAYFORMULA(IF(A2:A="",,C2:C*3))}`): 見出しのセルに `formulaValue` があり、データの行は `effectiveValue` だけ (`userEnteredValue` が無い)
  - `fields` が `userEnteredValue/formulaValue` のとき、入力のあるセルは `userEnteredValue: {}`、流し込み先は `userEnteredValue` 自体が無い。`userEnteredValue` の全体を求めても、流し込み先には無い
  - 流し込み先に `values:batchUpdate` (`RAW`) で `""` を書いても、値 (`999`) を書いても、起点が `#REF!` になる。`""` で上書きし直しても戻らず、`values:clear` で消すと戻る
  - **`RAW` の `""` を書いたセルは、空のセルにならない。** グリッドでは何も無いセルと同じに見える (`{}`) が、`ISBLANK` は FALSE・`COUNTA` は 1・`=J2=""` は TRUE (見えない空の文字が入る)。
    コネクターが更新で値を消す (`""` を送る) と、空のセルでなく、空の文字のセルになる (読み出しは空として読む。**これは直していない**。`Docs/GoogleSheets.md` の「制限」に書いた)
  - チェックボックス (`setDataValidation` の `BOOLEAN`) を付けたセルには、`userEnteredValue.boolValue: false` が入る (「値があって入力が無いセル」にはならない)。`ClbReq01` の `Projects` には、値があって入力が無いセルは 1 つも無い
  - 直した後に、`Live/` の `LiveArrayFormulaTest` (配列数式の列がある `AppendLab` に、コネクターで行を足して消す) と、Sheets の 3 件が成功した。流した後の `AppendLab` に、エラーのセル・足した行・目印は残っていない。
    モックと型の推定を変えたので、SeleniumTest (12 件) と DesignerTest (5 件) も流し直し、全部成功した
- 直していない所 (制限として `Docs/GoogleSheets.md` に書いた): メタ情報を更新した後で配列数式を足した列は、読み取り専用にならない (更新の前の確かめは、目印の行を数式のまま読んで数式のセルを断るが、流し込み先は値として返るので見分けられない)
- 用意したタブ (`CopyLab`・`AppendLab`・`O'Brien !東京🦌`) と、`Projects` の L1:N2 は、コピーのブックに残してある。タイムゾーンは `Asia/Tokyo` に戻した。目印は残っていない
- まだのもの: `LOADING` のエラー
- **画面で直に打ったエラーの文字** (同じ日。担当者が、REQ-01 用のブックの `Lab` のタブに、キーボードで打って Enter で確定した。確かめの後、セルは空に戻した):

  | セルの書式 | 打った文字 | グリッドで読んだ結果 |
  |---|---|---|
  | 自動 | `#N/A` | **エラーの値** (`userEnteredValue` も `effectiveValue` も `errorValue`・`type: N_A`。`message` は無い)。中央寄せで表示される |
  | 書式なしテキスト (`TEXT`) | `#N/A` | 文字 (`stringValue`)。左寄せ |
  | 自動 | `#DIV/0!` | エラーの値 (`type: DIVIDE_BY_ZERO`) |

  `USER_ENTERED` で書いたとき (上の表の REQ-01 の 62) と同じ。前提との違いは無く、コードは直していない: 書式が自動のセルに利用者がエラーの文字を打つと、数式のエラーと同じ扱いになり、コネクターは行と列を示して例外にする (文字として持たせたいときは、セルを書式なしテキストにするか、アポストロフィを付ける)。
  `values.get` で読むと、エラーの値は `UNFORMATTED_VALUE` と `FORMULA` で `#N/A ()`・`#DIV/0! ()`、文字は `#N/A` になる (コードは `values.get` で読まない)

2026-12-18 (大きいタブ。コピーのブックに API で作った: キットの形の `Load` (5,000 行 × 20 列。見出しなし・文字と数値と真偽) と、コネクターで読む `BigLab` (見出し + 4,999 行 × 6 列。`mock-data.json` の `Projects` と同じ見出し。A 列の全体に `TEXT`・F 列に `DATE` の書式。タブの行は 5,200)・`BigReq` (2 行)。
時間は、担当者の PC から 3 回ずつ送ったもの (回線で変わる。目安)。大きさは、圧縮していない本文のバイト数):

| REQ-01 | キット | 結果 | 前提との違い |
|---|---|---|---|
| 17・64 | `H64a` (`B17a` と同じ) | `values.get` (5,000 行 × 20 列): 1,690,746 バイト・中央値 0.48 秒 | (比較の基準。コードは使わない) |
| 64 | `H64b` | グリッド (コードの形。`effectiveValue` だけ): 14,260,863 バイト・中央値 0.91 秒。1 回で全部返り、上限には当たらない。`values.get` の約 8 倍の大きさ・約 2 倍の時間 | なし (1 回で読める)。応答が大きい |
| 64 | `H64c` | 行で半分に分けると、7.1 MB ずつ・0.6 秒ずつ (合わせると 1 回で読むより遅い) | なし (コードは分けない) |
| 64 | (キットに無い) | グリッドの応答を小さくする方法: `Accept-Encoding: gzip` を付けると 292,366 バイト (約 1/49)・0.71 秒 (`User-Agent` に `gzip` を入れなくても圧縮された)。`prettyPrint=false` を付けると 4,475,753 バイト (約 1/3)・0.62 秒。`values.get` は gzip で 146,298 バイト | 直す前のコードは、どちらも付けていなかった (応答は整形された JSON のまま・圧縮なし)。**直した**: 既定の送信で、応答を gzip で受け取る (`GoogleClient.CreateDefaultHandler` の `AutomaticDecompression`。.NET が `Accept-Encoding: gzip` を付けて展開する)。`prettyPrint=false` は付けていない |
| 17・64 | (コネクターの要求の形) | `BigLab` (4,999 行 × 6 列): 読み出しのグリッドは 4,604,075 バイト・約 0.5 秒 (gzip なら 86,586 バイト)。型の推定のグリッドは 8,729,997 バイト・約 0.7 秒 (書式だけの空の行も返るので、タブの 5,200 行ぶん。gzip なら 172,720 バイト) | なし |

- コネクターを通した時間 (`BigLab`。一時的なテストで測った。テストはリポジトリに入れていない):
  - 表の定義 (型の推定・2 つの表・トークンの取得を含む): 2.0 秒。型は、`ProjectId`〜`Status` が文字・`Amount` が数値・`DueDate` が日付 (書式どおり)
  - タブを読む (`ReadTableAsync`・4,999 行): 0.7〜0.8 秒
  - 本体の `ModuleDataIO` を通した一覧 (Id の順・4,999 件): 0.7〜1.0 秒。Id の一致で 1 件: 0.8 秒。集計 (件数と金額の合計): 0.8 秒 (どれも、タブを 1 回丸ごと読む時間がほとんど)
  - 追加 (5,000 行目): 1.1 秒。更新: 2.0 秒。削除: 2.1 秒 (書き込みは、タブを読み直す時間 + 目印を付ける・確かめる・書く・外す要求の時間)
- 上限 (`MaxRows`。既定 5,000): 値のある行がちょうど 5,000 行のタブは読める。5,001 行にすると、表の定義の作成も一覧も例外
  (`table 'Projects' has more than 5000 rows (MaxRows of the connection string). The rows are not cut off. Raise MaxRows, or move old rows to another tab.`)。
  接続文字列に `MaxRows=6000` を書くと、5,001 行が読めた。前提どおり
- gzip に直した後 (同じ日): `.Test` 162 件 (既定の送信が gzip を求めて展開することを、ループバックのサーバーで確かめるテストを足した)・`Live/` の Sheets の 4 件 (配列数式の表を含む) が成功。SeleniumTest (12 件。Example のサーバーが、既定の送信でモックにつなぐ) と DesignerTest (5 件) も成功。
  `BigLab` をコネクターで読む時間は 0.7〜0.8 秒で、直す前 (0.7〜0.8 秒) と変わらなかった (この回線では、Google が応答を作る時間と JSON を読む時間がほとんど。回線を通る量は約 1/50 になる)
- 用意したタブ (`Load`・`BigLab`・`BigReq`) は、コピーのブックに残してある (`BigLab` は 4,999 行に戻した。測るために足した行は消した。目印は残っていない)

2026-12-18 (Example を実物につなぐ。相手は Live 用のブック `ClbLive`。アプリは `Source/Example` のビルド出力を、SeleniumTest と同じ作り方 (一時フォルダの DB と App.zip・環境変数) で起動し、Claude Code がブラウザーで操作した):

| 確かめたこと | 結果 |
|---|---|
| メタ情報の更新 (`Tools/UpdateMetadata`。デザインの写しに対して) | 成功。列の名前と型は、リポジトリのファイル (モックから作ったもの) と同じ。違うのはタブの ID と名前だけ |
| 案件の一覧 | 3 行が、先頭ゼロ (`000031`)・0 円・日本語・日付 (`2026/12/20`) のまま出る |
| 検索・並び | 案件名の部分一致 (`倉庫`) で 1 件。見出しの「金額」で昇順・降順に並ぶ |
| 詳細・リンク・集計 | 案件の詳細に、その案件の依頼の一覧が出る。依頼の一覧に、案件名 (リンク先の値) が出る。案件ごとの依頼の金額 (クロス集計) は、合計 8,000 |
| 追加・更新・削除 | 案件 `clb-live-ex01` を画面から足し (金額・日付つき)、状況を書き換え、一覧の削除ボタンで消した。どれも「更新しました」と出て、一覧に反映された。終わった後のブックは元の 3 行で、目印は残っていない |
| リポジトリのメタ情報のまま (タブの ID は 101・102) での起動 | 動く (ファイルのタブの ID・名前は手がかりで、実行には接続文字列を使う) |
| セルのエラー (金額のセルを一時的に `=1/0` にした) | 一覧は 0 件になり、画面に `Google Sheets: the cell of row 3, column 'Amount' of table 'Projects' is an error (#DIV/0!). Fix the cell in the spreadsheet.` と出る (開発時の設定での文言)。セルを戻すと、一覧も戻る |

- 前提と違った所: **依頼のある案件の番号 (`000031`) を新規作成の画面に入れて保存すると、コネクターの「キーが重なっている」の文言でなく、「不正な入力があります」と出て止まる** (スプレッドシートには書かれない。サーバーの出力にエラーは無い)。
  コネクターの問題ではなかった。同じ日に、モックにつないだ画面 (SeleniumTest の仕組みに一時的なテストを足して流し、消した) で切り分けた:

  | 新規作成の画面に入れた番号 | 画面の下の依頼の一覧 | 保存の結果 |
  |---|---|---|
  | 依頼の無い案件 (`000032`) | 空 | コネクターまで届き、「Google スプレッドシートに保存できませんでした。ほかの行とキーが重なっているか…」(`Conflict`) が出る。タブは変わらない |
  | 依頼のある案件 (`000031`) | その案件の依頼が 1 行出る | 「不正な入力があります」。タブは変わらない (実物と同じ) |
  | (比べるため) 既存の `000031` の詳細を開いて金額を変える | 同じ 1 行が出ている | 「更新しました」。タブに書かれる |

  「不正な入力があります」は、Elaphos の保存ボタンが、サーバーへ送る前の入力の検査 (`Module.ValidateInput`。一覧の項目は行ごとに検査する) で出す文言 (本体のソースで確かめた。Id の項目に、重なりの検査は無い)。
  新規作成の画面で番号を入れると、依頼の一覧の条件 (依頼の案件 = この案件の番号) にその番号が入って、既にある案件の依頼が出る。その行の検査で止まっていると見ているが、行のどの項目で止まるかは確かめていない。
  [Example.md](Example.md) の説明を、見たとおりに直した。コードとデザインは直していない (本体の画面の動きなので、ここでは回り込まない)。
  表の 1 行目 (依頼の無い案件の番号 → キーの重なりの文言・タブは変わらない) は、SeleniumTest に 1 件足した (`WriteFailureTest`。13 件になり、全部成功)
- 気づいたこと (コネクターの外): 一覧の削除の直後、件数の表示が「(1-3 /4件)」のまま残り、開き直すと「(1-3 /3件)」になる
- 見ていないこと: 保存の途中で画面から行を動かしたときの動き (API での実測は順 8。画面の操作では、確かめと書き込みの間に割り込めない) (デザイナの手順と `start-example.ps1` は、2026-12-22 に実物で通した。下の「手順書のとおりの通し」。本番の設定 (`Production`) での文言は、同じ日に、発行した出力をモックにつないで見た。[Example.md](Example.md) の 6)
- 起動したサーバーは止め、一時フォルダ (実物のタブの ID が入ったメタ情報の写しを含む) は消した。リポジトリのファイルは変えていない

2026-12-18・21 (片付けのときに見たこと。8 章の片付けに合わせて、消した後・外した後の応答を見た):

| REQ-01 | 操作 | 結果 | 前提との違い |
|---|---|---|---|
| 42 | (`E42b`) 取ったばかりのトークンを `https://oauth2.googleapis.com/revoke` で取り消す | **取り消せない。** 400 `{"error": "invalid_token"}`。そのトークンは、すぐ後も 20 秒後も使える (200) | なし (コードはトークンを取り消さない)。サービス アカウントのトークンは、期限が切れるまで止められない |
| 6 | 担当者が、ブック 2 つ (REQ-01 用・コピー) をゴミ箱に入れた後 (ゴミ箱は空にしていない) | **ゴミ箱の中のブックは、読めるし、書ける。** タブの一覧・グリッド (コードの形) は 200 で中身が返り、`values.update` の書き込みも 200 | 前提は置いていなかった。コードは直していない: ゴミ箱に入れただけでは、コネクターは止まらない (止めるには、サービス アカウントへの共有を外すか、ゴミ箱を空にする) |
| 46 | 担当者が、アプリとの DM からアプリを外した後に `findDirectMessage` | 404 `NOT_FOUND` (`The specified direct message doesn't exist.`)。居ない利用者の ID のときと同じ応答 | なし (コードは `Failed`・`DirectMessageNotFound` にする) |
| 52 | 担当者が、テスト用のスペース 2 つを消した後に、投稿・投稿を読む・スペースを読む | どれも 403 `PERMISSION_DENIED` (`Permission denied to perform the requested action on the specified resource, or the resource doesn't exist.`)。無いスペース (形の合う ID) と同じ応答。`GET v1/spaces` は 200 で `{}` (見えるスペースが無い) | なし (コードは `Failed`・`Forbidden` にする)。アプリを外しただけのスペースとは、文言が違う |
| 41 | (`E41d`。2026-12-21) 担当者が Chat 用のサービス アカウントの鍵を消した後に、その鍵で署名した JWT でトークンを求める | 400 `invalid_grant` (`error_description` は `Invalid JWT Signature.`)。別の鍵で署名した JWT のときと同じ応答。鍵を消していない Sheets 用は 200 のまま | なし (コードは `Authentication` の例外にする)。消した鍵と、誤った鍵は、応答から見分けられない |
| 42 | (`E42a`。2026-12-21) 3 日前 (2026-12-18) に取ったトークンで Sheets API を呼ぶ | **401 `UNAUTHENTICATED`** (`Request had invalid authentication credentials. Expected OAuth 2 access token, login cookie or other valid authentication credential. ...`)。`error.details` に `reason: ACCESS_TOKEN_EXPIRED` (`domain: googleapis.com`)。`WWW-Authenticate` は `Bearer realm="https://accounts.google.com/", error="invalid_token"` | なし (コードは 401 で 1 回だけトークンを取り直す)。壊れたトークンのとき (順 11) と同じ 401 で、`error.details` の `reason` で期限切れと分かる (コードは `reason` を見ていない) |
| 41 | (`E41c`。2026-12-21) 担当者が Sheets 用のサービス アカウントを無効にした後に、その鍵で署名した JWT でトークンを求める (読み取り・読み書きの両方のスコープ) | 400 `invalid_grant` (`error_description` は `Invalid grant: account not found`)。居ないサービス アカウントのとき (順 11) と同じ応答 | なし (コードは `Authentication` の例外にする)。無効にしたことと、居ないことは、応答から見分けられない |
| 42 | (2026-12-21) 無効にする 3 分前に取ったトークン (期限の内) で、無効にした後に Sheets API を呼ぶ | **すぐ 401 `UNAUTHENTICATED`** (文言は期限切れのときと同じ)。`error.details` に `reason: ACCOUNT_STATE_INVALID`。`error.details` の `metadata.email` に、サービス アカウントのメールアドレスが入る | なし (コードは 401 でトークンを取り直し、それも断られるので `Authentication` の例外になる。利用者に見せる文言には `error.message` だけを使い、`error.details` は入れないので、メールアドレスは出ない)。**出したトークンをすぐ止めるには、サービス アカウントを無効にする** (取り消しの要求は効かない。上の `E42b`) |

- ゴミ箱に入れたこと・アプリを外したこと・スペースを消したことは、担当者の操作の知らせによる (API では、ブックがゴミ箱にあるかどうかを見ていない)
- ゴミ箱の中の REQ-01 用のブックに、確かめの書き込みを 1 つ入れた (`Lab` のタブの A1)

2026-12-21 (2 回目の実測。環境を戻して、[Details/Req01Status.md](Details/Req01Status.md) の残りを見た):

準備: Sheets 用のサービス アカウントを有効に戻して鍵を作り直した・Chat 用の鍵を作り直した・REQ-01 用とコピーのブックをゴミ箱から戻した・REQ-01 用のブックを Chat 用のサービス アカウント (同じプロジェクト) に「閲覧者」で共有した。
相手のタブは API で足した (REQ-01 用のブックに `R2`・`Full`・`Marks`・`Protect`・`ProtSheet`・`ProtCol`・`ProtBySa`・`Cells`・`Dt`、コピーのブックに `ArrSrc`・`Arr2`・`Piv`・`Imp`)。保護・入力規則・`Cells` の B2〜B8 の値・`IMPORTRANGE` の許可・共有ドライブのブックは、担当者が画面で用意した。
キットの要求と同じ形を、検証用のスクリプトから直に送った (`Invoke-GoogleKit` は使っていない。リダイレクトに従わない設定)。「コネクター」と書いた行は、実物のブックを相手に、コネクター (`GoogleSheetsConnector` の表の定義・読み出し・`InsertAsync`・`UpdateAsync`・`DeleteAsync`) を通した結果。

| REQ-01 | 操作 | 結果 | 前提との違い |
|---|---|---|---|
| 35 | (`D35a`〜`d`) 読むだけのスコープのトークンで、グリッド・`values:batchGetByDataFilter`・`developerMetadata:search`・`GET developerMetadata/{id}` | グリッドは 200。**ほかの 3 つは 403 `PERMISSION_DENIED`** (`Request had insufficient authentication scopes.`。`error.details` の `reason` は `ACCESS_TOKEN_SCOPE_INSUFFICIENT`、`metadata.method` に呼んだ口の名前)。読み書きのスコープでは、どれも 200 | コードはなし (この 3 つを送るのは `AllowWrite=true` のときだけ)。**モックは `values:batchGetByDataFilter` と目印の GET を読むだけのトークンで通していたので、403 に直した** (`MockShapeTest` に 1 件) |
| 68 | 上の `values:batchGetByDataFilter` の応答の `range` | タブの名前が `R2` のとき `'R2'!A3:F3` (セルの番地に見える名前には引用符が付く) | なし (コードは応答の `range` を使わない) |
| 38 | 「閲覧者」で共有したサービス アカウント (読み書きのスコープ) で、コードが送る書き込みの 5 つの形 (`values:append`・`createDeveloperMetadata`・`values:batchUpdateByDataFilter`・`deleteDeveloperMetadata`・`deleteDimension`) | 読み出しは 200。書き込みはどれも 403 `PERMISSION_DENIED` (`The caller does not have permission`。共有していないブックと同じ文言)。何も書かれない。コネクター: 追加・更新・削除とも `Forbidden` (`Google Sheets: The caller does not have permission (HTTP 403, PERMISSION_DENIED).`) | なし |
| 38 | (`D38a`) 「警告を表示」の保護を付けたセルに書く | 200 で書ける (API からは `warningOnly: true` と見える)。コネクターの更新も通る | なし |
| 38 | (`D38b`) 編集できる人にサービス アカウントを入れた保護のセルに書く | 200 で書ける。コネクターの更新も通る | なし |
| 38 | (`D38c`) 「自分のみ」の保護のセルに書く | **400 `INVALID_ARGUMENT`** (`You are trying to edit a protected cell or object. Please contact the spreadsheet owner to remove protection if you need to edit.`)。403 でない。書かれない。`values:batchUpdateByDataFilter` では文言の前に `Invalid dataFilterValueRange[0]: `、`deleteDimension` では `Invalid requests[0].deleteDimension: ` が付く (`values:append` は前置きなし) | 前提は決めていなかった (Req01Status は「断られたときの例外の種類と文言が決まる」)。コネクターは `InvalidRequest` (HTTP 400) で、Google の文言がそのまま出る。この回は、コードを直していない。**2026-12-22 に、この文言の 400 を `Forbidden` にした** (モックで確かめただけ。実物では流していない) |
| 38 | シートの全体を「自分のみ」で保護したタブ (`ProtSheet`) に、コネクターで追加・更新・削除 | 読み出しは通る。追加・更新・削除は、どれも上と同じ 400 (`InvalidRequest`)。何も書かれない | 同上 |
| 38 | **列を 1 つ (C 列の全体) だけ「自分のみ」で保護したタブ** (`ProtCol`) に、コネクターで追加・更新・削除 | 保護していない列だけの更新は通る。保護した列の更新は 400。**行の追加と削除は、保護した列に値を書かなくても 400** (行を挿し込む・消すこと自体が、保護した列を触る扱い)。直の要求で比べると、`values:append` の `INSERT_ROWS` は C 列が `null` でも 400、`OVERWRITE` は C 列が `null` なら 200 (C 列に値があれば 400) | **想定していなかった制限。** 計算の列を保護しているブックでは、行を足せない・消せない。**コードは直していない** (追記を `OVERWRITE` に切り替える案は未定)。[GoogleSheets.md](GoogleSheets.md) の「制限」に書いた |
| 38 | 見出しの行 (1 行目) だけ「自分のみ」で保護したタブ (`ProtBySa`) に、コネクターで追加・更新・削除 | どれも通る | なし |
| 38 | (`D38e`) 入力規則 (プルダウン・無効なデータは「警告を表示」) のセルに、リストに無い値を書く | 200 で書ける (グリッドの `dataValidation` に `strict` が無い) | なし |
| 38 | サービス アカウントが、自分が入っていない保護を `deleteProtectedRange` で外す・自分で作る保護から自分を外す (`addProtectedRange` の `editors` を空に) | どちらも 400 (前者は上の文言、後者は `You can't remove yourself as an editor.`)。自分が入っていない保護は、API からは範囲と ID だけが見える | なし (コードは保護を触らない)。保護の条件は API では作れないので、画面で用意してもらった |
| 70 | (`H70a`) 同じプロジェクトの別のサービス アカウント (閲覧者・読み書きのスコープ) から、`PROJECT` の目印を検索・GET・`values:batchGetByDataFilter` | どれも 200 で、目印が見える | なし (公開資料の読みどおり) |
| 73 | (`H73a`〜`d`) 同じ行に 2 つ・別の行に 1 つの目印を残して、検索 → 1 つだけ消す → 検索 → キーで全部消す → もう一度キーで消す | 同じ行に目印を 2 つ付けられる。検索は 3 つとも返す。`metadataId` で 1 つ消すと、ほかの 2 つは残る。キーで指すと全部消え、応答に消した目印の一覧が入る。1 つも無いときは 200 で `"deleteDeveloperMetadata": {}`。**目印に、作った日時の項目は無い** (`metadataId`・`metadataKey`・`metadataValue`・`location`・`visibility` だけ) | なし。古い目印を見分ける手がかりは無いので、掃除は「キーで全部消す」しかない (書き込みの途中の目印も消える) |
| 33 | (`D33a`) 1,200 行のタブに、コードと同じキーの目印 (キー 18 文字・値は GUID 36 文字。**コードの値は 32 文字**で、この形より 4 文字短い。コードの形の上限は 2026-12-22 の実測: 600 個) を 100 個ずつ付ける | **1 つのタブに 555 個まで。** 556 個目は 400 `INVALID_ARGUMENT` (`Invalid requests[N].createDeveloperMetadata: Adding the requested developer metadata would exceed the allowed storage limit.`)。54 文字 × 555 = 29,970 文字で、資料の「タブごとに 30,000 文字」と合う。断られた `batchUpdate` は、同じ要求のほかの目印も付かない。**上限はタブごと** (いっぱいのタブがあっても、別のタブには付けられる) | なし (公開資料の読みどおり)。目印を外す要求の失敗が 555 回溜まると、そのタブの更新と削除ができなくなる |
| 33 | 目印が 0 個・100 個・500 個のときの、グリッドの読み出し (1,200 行 × 3 列。3 回ずつ) | 0 個 380〜420 ミリ秒・100 個 360〜385 ミリ秒・500 個 370〜390 ミリ秒 (変わらない)。556 個あるブックで、目印で指す読み出しは約 0.3 秒・書き込みは約 0.6 秒。検索は 556 個を 1 回で返し (212 KB)、キーで消す要求は 556 個を 1 回で消す (約 0.4 秒) | なし |
| 33 | 目印がいっぱい (54 文字 × 555 個。残りは 30 文字で、コネクターの 50 文字の目印は入らない) のタブに、コネクターで更新・削除・追加 | 更新と削除は `InvalidRequest` (HTTP 400。上の `would exceed the allowed storage limit` の文言)。追加は通る (目印を使わない)。キーで全部消した後は、更新も削除も通る | なし。掃除の要求を [GoogleSheets.md](GoogleSheets.md) に書いた |
| 21 | 行数が 3 のタブ (見出し + 2 行) に `values:append` (`INSERT_ROWS`) を 2 回 | 200。タブの行数 (`rowCount`) が 4・5 と伸びて、行が入る。コネクターの追加と削除も通る | なし (公開資料の読みどおり) |
| 31 | (`D31a`〜`c`) 目印の位置を検索で引く → 上に行を挿入 → 引いた行番号で書く / 行を挿入 → 目印で指して書く (行の挿入は API の `insertDimension`) | 行番号で書いた方は、別の行 (1 つ上のキーの行) に書かれた。目印で指した方は、正しい行に書かれた | なし (行を目印で指して書く理由と、削除の制限の根拠) |
| 40 | (`E40b`) JWT のヘッダーに `kid` を付ける (鍵のファイルの `private_key_id`)・合わない `kid` (0 を 40 個) | どちらも 200 (トークンが取れる) | なし (コードは `kid` を付けない) |
| 40 | `iat` を未来・過去へずらす (`exp` = `iat` + 3600)・`exp - iat` を伸ばす。この PC の時計は、Google の応答の `Date` より約 22 秒進んでいた | 未来: +275 秒は 200・+285 秒は 400。過去: -3,900 秒は 200・-3,950 秒は 400。`exp - iat`: 3,840 秒は 200・3,880 秒は 400。400 は `invalid_grant` (`Invalid JWT: Token must be a short-lived token (60 minutes) and in a reasonable timeframe. Check your iat and exp values in the JWT claim.`)。Google の時計で見ると、**`iat` は 5 分先まで・`exp` は 65 分先まで (過ぎた `exp` は 5 分前まで) が通る** | なし。**サーバーの時計が 5 分より進んでいると、トークンを取れない** (遅れは 65 分ほどまで通る)。モックの境目 (`exp - iat` が 3,601 秒で断る) は実物と違うまま (コネクターの動きには効かない) |
| 59 | この回に送った要求の応答の状態 (リダイレクトに従わない設定で数えた。トークンの口を除く 180 件ほど) | 3xx は 1 件も無い | なし |
| 63 | コピーのブックに、`QUERY`・`FILTER`・配列リテラル (見出しのセルに `={"Lit";範囲}`)・`SORT`・`UNIQUE`・`SEQUENCE`・`MAP` (`LAMBDA`) の列を作る (`USER_ENTERED` で数式を置いた) | **どれも `ARRAYFORMULA` と同じ形**: 起点のセルだけに `formulaValue` があり、流し込み先は `effectiveValue` だけで `userEnteredValue` が無い。流し込み先に `RAW` の `""` を書くと、7 つとも起点が `#REF!` になる (`values:clear` で戻る)。`null` で足した行は壊さない | なし。コネクターの型の推定は、7 列とも読み取り専用にする。ほかの列の更新は通り、配列数式は壊れない。`Live/` の配列数式の表のテストを、このタブを相手に流して成功 |
| 63 | ピボット テーブル (API の `updateCells` で作成) | 出力のセルは、見出しも含めて `effectiveValue` だけ (`userEnteredValue` が無い)。出力のセルに値を書くと、左上のセルが `#REF!` (`Array result was not expanded because it would overwrite data in  B2.`) になり、`values:clear` で戻る | なし。コネクター: キーを書かない表としては読める (全部の列が読み取り専用)。キーを書くと `NotSupported` (`the key column 'Name' of table 'T' has formulas. A key column must hold plain values.`) |
| 63・62 | `IMPORTRANGE` (コピーのブックから REQ-01 用のブックを読む) | 許可の前: `#REF!` (`Please use a desktop web browser to connect this sheet.`)。担当者が画面で許可した後: 起点だけに `formulaValue`、流し込み先は `effectiveValue` だけ。範囲を書き換えた直後に続けて読む (3 回 × 2) と、読み出しが 1.7〜2.1 秒かかって結果が返り、**`LOADING` は 1 回も出なかった**。1 回だけ `#REF!` (`Result was not automatically expanded, please insert more rows (789).`) の後、次の読み出しでは展開されていた | なし (`LOADING` は起こせなかった)。見出しのセルがエラーのタブでは、コネクターは `InvalidRequest` (`has no header row (row 1)`) を出す (文言は実態とずれている。実測の時点では直していない。→ 同じ日に、見出しのセルを示す文言に直した。確かめたのはモックだけ) |
| 10 | 画面で、書式が自動のセルに 16 桁・17 桁・18 桁の整数と `0.1234567890123456789` を打つ | 整数は 3 つとも `stringValue` (文字として入る)。小数は `numberValue: 0.123456789012345` (15 桁) | なし。画面で入れた数値が 15 桁を超えることは無い (19 桁が文字になるのは前に見た) |
| 11 | 画面で、半角の空白 3 つだけを打つ | `stringValue: "   "`。コネクターは空白のまま返す (空にしない) | なし |
| 14 | 画面で、表示形式を「指数」にする | `numberFormat.type` は `SCIENTIFIC` (`pattern` は `0.00E+00`)、値は `numberValue` | なし (コードは日付・日時のほかの数値を Number にする) |
| 15 | 画面で `2026/12/14 9:30:15.123` を打つ・日時の書式の列をコネクターで読む | `numberValue: 46370.396008368058` (表示は秒まで)。コネクターは `09:30:15.123` (ミリ秒まで)、`23:59:59.999` も同じ。`Kind` は `Unspecified` | なし |
| 34 | (`D34a` の画面の側) 目印の付いた行を、担当者が画面で見る | 目印を見る・消す手段は、画面に無い | なし (公開資料の読みどおり)。別のプロジェクトのサービス アカウントからは見ていない |
| 44 | (`E44a`) 検証用のプロジェクトで Sheets API を無効にして、読み出し・書き込み・トークンの取得 | **無効にした直後から 403 `PERMISSION_DENIED`** (読みも書きも)。`error.details` の `reason` は **`SERVICE_DISABLED`** (`domain` は `googleapis.com`。`metadata` に `consumer`・`activationUrl`・`serviceTitle`・`service` など)。文言は「Google Sheets API has not been used in project (番号) before or it is disabled. Enable it by visiting (コンソールの URL) then retry. …」で、**プロジェクトの番号と URL が入る**。トークンは取れる。Chat API は 200 のまま。有効に戻すと、すぐ 200 | 実測の前の見込み (403) のとおり。コネクターは `Forbidden` で、Google の文言がそのまま出る (500 字に収まる。プロジェクトの番号を含む)。**コードは直していない** (番号を文言に出してよいかは未定) |
| 45 | 共有ドライブに作ったブックを、ファイルの共有でサービス アカウントに「編集者」で共有する (担当者)。コネクターで表の定義・読み出し・追加・更新・削除 | 共有できた。どれも通り、マイドライブのブックと同じに動く (目印も残らない)。共有していないサービス アカウントは 403。新しく作ったブックの `timeZone` は `Etc/GMT` だった | なし。サービス アカウントを共有ドライブのメンバーにする形は見ていない |
| 6・56 | コネクターを通した例外の文言 (存在しないブック・共有していないブック・無いタブの ID) | `NotFound` (`Google Sheets: Requested entity was not found. (HTTP 404, NOT_FOUND).`)・`Forbidden` (`Google Sheets: The caller does not have permission (HTTP 403, PERMISSION_DENIED).`)・`NotFound` (`the spreadsheet has no tab with the sheet id 999999 (table 'T'). Check Sheets of the connection string (the gid in the URL of the tab).`) | なし (文言にブックの ID・ホスト名は入らない) |
| (Live) | `Live/` の Sheets の 3 件と、配列数式の表の 1 件 (相手は上の `Arr2`)、Chat の 2 件 | 6 件とも成功。応答を gzip で受け取る直し (`5d51cea` の `IsTransport` の直しも) の後では、初めて実物で流した | なし |

2026-12-21 (2 回目の実測の Chat。構成を戻し、利用者 A がアプリを入れ直し、テスト用のスペースを作り直した。利用者 B は検証用の利用者で、担当者が操作した):

| REQ-01 | 操作 | 結果 | 前提との違い |
|---|---|---|---|
| 55 | インタラクティブ機能をオフにしたままで、アプリを外した利用者 A が、「新しいチャット」の宛先の欄でアプリを探す | **見つからない** (担当者)。インタラクティブ機能をオンに戻して (受け口は届かない URL・公開設定に利用者 A)、入れ直せた | 4 章の「まだ見ていないこと」の答え。**通知だけに使うアプリでも、インタラクティブ機能はオンのままにする** (オフにすると、新しい利用者が DM を開けない)。[GoogleChat.md](GoogleChat.md) に書いた |
| 46 | アプリを入れ直した後の `findDirectMessage` と `GET v1/spaces` | 利用者 A との DM は、前と同じスペース (`name` が同じ・`createTime` も 2026-12-18 のまま)。前の投稿も残っている | なし |
| 46 | (`F46b`) アプリを入れていない実在の利用者 B との DM を引く (B がテスト用のスペースのメンバーのとき・外した後) | どちらも 404 `NOT_FOUND` (`The specified direct message doesn't exist.`)。居ない利用者のときと同じ応答 | なし (コードは `Failed`・`DirectMessageNotFound` にして、共有スペースへ回さない) |
| 52 | メンバーである利用者 B へのメンション `<users/数字>` (Chat 構文) | 200。応答の `annotations` に `USER_MENTION` (`userMention.type` は `MENTION`)、`text` は `@表示名 …`、`formattedText` は `<users/数字> …`。B に通知が出た (担当者が B でログインして見た) | なし |
| 52 | (`F52d`) メンバーでない利用者 B へのメンション (B をスペースから外した後。一度もメンバーになっていない利用者ではない) | **200 で投稿される。** 応答の形はメンバーのときと同じ (`annotations` に `USER_MENTION`)。B はメンバーに足されない (メンバーの一覧は 1 人のまま)。スペースの画面でも、メンバーのときと同じ見え方 (`@表示名` に、メンションの背景が付く。担当者が見た) | なし (コードは、メンションの相手がメンバーかを確かめない)。断られないので、**メンバーでない人へのメンションは、応答からは見分けられない** |
| 48 | スペースのメンバーの一覧 (`GET v1/{space}/members`) | いま入っている人だけを返す (外した利用者は出ない)。`showInvited=true` は、アプリの認証では 400 (`Show invited can only be true when authenticating as a user account.`)。利用者 B の `users/数字` は、B をスペースに入れている間に、この一覧から引いた | なし |
| 48 | `users/数字` が、Directory API の `id` と同じ値か | **確かめられなかった。** 管理コンソールの利用者のページの URL にある ID は英数字 14 文字で、`users/` に付けて `findDirectMessage` に渡すと 400 (`Invalid user resource name: users/…. Make sure the user resource name follows this format: users/{user}.`)。Directory API を試す画面 (APIs Explorer) は、会社の組織でブロックされている (「組織の管理者が Google APIs Explorer を確認する必要があります」) | 未確認のまま。**管理コンソールの URL の ID は、Chat の宛先に使えない** |
| 49 | (`F49a`〜`c`) 同じ `requestId`・同じ `messageId` で、すぐ・21 分後・47 分後・53 分後に送り直す (本文は変えた) | 4 回とも 200 で、初めの投稿 (同じ `name`・同じ `createTime`・初めの本文) が返る。投稿は増えない | なし。53 分より長い間隔は見ていない |
| 53 | ミュートしていない DM・ミュートした DM・ミュートしたスペースへの投稿を、PC のブラウザー・スマートフォンの Gmail アプリ・Chat アプリで見る (担当者) | ミュートしていない DM: 3 つとも通知が出た。ミュートした DM・ミュートしたスペース: **3 つとも通知なし**。一覧の名前は斜体で、未読の印も無い。投稿の応答は、どれも同じ 200 | なし (ブラウザーで見た結果と同じ)。「通知を一時的にミュート」(自分の通知を止める) のスマートフォンでの出方は見ていない |
| (準備) | 利用者 B (もとからあるダミーの利用者) でログインする | 「ログイン設定が、お客様の組織の定める 2 段階認証プロセスのポリシーを遵守していません」で止まった。2 段階認証を済ませて入れた (担当者) | 会社の組織の設定によるもの。検証のために設定は変えていない |

- 生の応答 (238 件) は、リポジトリの外に置き、この文書に反映した後、同じ日の片付けで消した
- メンバーでない利用者 B へのメンションの後、B には通知が来ず、スペースも見えなかった (担当者が B で見た)。**送った側からは届いたように見えて、相手には届いていない**

2026-12-21 (2 回目の片付けのときに見たこと):

| REQ-01 | 操作 | 結果 | 前提との違い |
|---|---|---|---|
| 6 | 担当者が、REQ-01 用のブックの共有から、閲覧者のサービス アカウントを外した直後に、そのアカウントで読む | 403 `PERMISSION_DENIED` (`The caller does not have permission`)。外した直後から読めない | なし |
| 6 | 担当者が、共有ドライブのブックをゴミ箱に入れ、ゴミ箱からも完全に削除し、共有ドライブを消した後に読む (編集者だったサービス アカウント) | **404 `NOT_FOUND`** (`Requested entity was not found.`。存在しない ID のときと同じ)。マイドライブのゴミ箱に入れただけのブック 2 つは、今回も 200 で読めた | なし (コードは `NotFound` にする)。共有ドライブは、中のブックをゴミ箱に入れただけでは消せなかった (担当者) |
| 52 | アプリをアンインストールした後の DM へ投稿する・消したスペースへ投稿する | DM は 403 (`This Chat app is not a member of this space.`)。消したスペースは 403 (`Permission denied to perform the requested action on the specified resource, or the resource doesn't exist.`)。`GET v1/spaces` は空、`findDirectMessage` は 404 | なし (1 回目の片付けと同じ) |
| 41 | 消した鍵・無効にしたサービス アカウントでトークンを求める | Chat 用 (鍵を消した) は 400 `invalid_grant` (`Invalid JWT Signature.`)、Sheets 用 (鍵を消して無効にした) は 400 `invalid_grant` (`Invalid grant: account not found`) | なし (1 回目の片付けと同じ) |
- 画面の操作を API で代用したもの: 行の挿入 (31)・配列数式とピボット テーブルの作成 (63)・行数の小さいタブ (21)。保護・入力規則・セルの入力・`IMPORTRANGE` の許可は、画面で行った
- 途中、検証用のスクリプトの誤りで、トークンが空の要求を 6 件送った (書き込みは 401、読み出しは 403 `Permission denied on the service.`。何も書かれていない)

2026-12-22 (保護で断られた後の目印・`OVERWRITE` の追記・桁の多い数値・見出しのエラーの文言・目印の上限の残り。2 回目のレビューで出た残り。REQ-01 用のブックはゴミ箱に入れたままで、Sheets 用のサービス アカウントを有効に戻し、鍵を作り直して送った):

| REQ-01 | 操作 | 結果 | 前提との違い |
|---|---|---|---|
| 38 | シートの全体を保護したタブ (`ProtSheet`) と、列を 1 つ保護したタブ (`ProtCol`) で、コードと同じ順の要求を直に送る: 目印を付ける → 目印の行を読む → 目印の行に書く → 行を消す → 目印を外す → 目印の GET | どちらのタブも同じ。**目印を付ける要求と外す要求は、保護があっても 200。** 目印の行の読み出しも 200。書く要求と行を消す要求は 400 (2 回目の実測と同じ文言)。外した後の GET は 404 で、キーで探しても 0 個 | なし (想定どおり。保護は、目印の付け外しを止めない) |
| 38 | 同じ 2 つのタブに、コネクターで更新・削除・追加 | `ProtSheet`: 3 つとも `InvalidRequest`。`ProtCol`: 保護した列の更新・削除・追加は `InvalidRequest`、保護していない列の更新は通る。**終わった後、キー `codeer.lowcode.row` の目印は 0 個。** タブの中身も変わっていない | なし。断られた更新・削除で、目印は残らない (1 つのタブの目印の上限には近づかない) |
| 21 | 表 (見出し + 2 行)・空の行 1 つ・同じ列に別の内容 2 行、のタブに `values:append` (`RAW`) を 1 行ずつ 2 回。`OVERWRITE` と `INSERT_ROWS` で比べる | `OVERWRITE`: 1 回目は空の行 (4 行目) に書く (行は挿し込まれず、下の内容は動かない。`rowCount` も変わらない)。空の行が埋まって下の内容が表とつながるので、2 回目の `tableRange` は下の内容まで (`A1:C6`) になり、その下 (7 行目) に書く。`INSERT_ROWS`: 2 回とも表のすぐ下に行が挿し込まれ、空の行と下の内容は 1 行ずつ下がる (`rowCount` が 2 増える) | なし (`INSERT_ROWS` は 1 回目の実測と同じ) |
| 21 | 表・空の行 1 つ・別の内容、のタブに、`OVERWRITE` で 2 行まとめて追記 | **2 行目が、下の内容の 1 行目を上書きする** (空の行と、その下の行に書かれる)。応答は 200 で、上書きしたことは応答から分からない | なし (コードは `INSERT_ROWS` で 1 行ずつ)。`OVERWRITE` にする案を採るときの注意 |
| 21 | 表のすぐ下の行の、右の列 (E・F) にだけ別の内容があるタブに、`OVERWRITE` で 1 行ずつ 2 回 | 表のすぐ下の行の A〜C に書かれる。右の列の内容は残る | なし |
| 10 | 数式で作った数値 (`=2^53`・`=2^53+1`・`=123456789012345678`・`=1E+20`・`=1E+300`・`=1/3`・`=1.5E-10`・`=0.1+0.2` など) を、グリッドと `values.get` (`UNFORMATTED_VALUE`) で読む | どちらも同じ字面。**大きい値・小さい値は指数表記** (`1.23456789012345e+17`・`1e+20`・`1e+300`・`1.5e-10`)。数式に書いた 15 桁を超える数は 15 桁に切られる (`123456789012345678` → `1.23456789012345e+17`)。**計算の結果は 17 桁まで返る** (`=1/3` → `0.33333333333333331`、`=0.1+0.2` → `0.30000000000000004`。画面は `0.3`)。`=2^53+1` は `9007199254740992` (倍精度の丸め) | 前提は決めていなかった。指数表記は読める。計算の結果の端数は、そのまま読まれる (下の行) |
| 10 | 同じタブを、コネクターで読む | 指数表記の値は decimal に読める (`1e+20` → `100000000000000000000`)。`=0.1+0.2` は `0.30000000000000004`、`=1/3` は `0.33333333333333331` のまま。**decimal に入らない大きさ (`1e+300`) は `InvalidRequest`** (`the cell of row 7, column 'Value' … is not a number ('1e+300')`)。`7e+28` は読める。`1e-30` は `0` になる | 計算の結果の端数 (画面の `0.3` と一致しない) は、**同じ日にコードを直した** (下の行)。大きすぎる値の文言 (数値なのに「数値でない」と言う) と、小さすぎる値が 0 になることは、決めていない (Req01Status の「決めていないこと」) |
| 10 | 読み出しで 15 桁に丸めるように直した後、同じ形のタブをコネクターで読む | `=0.1+0.2` → `0.3`、`=1/3` → `0.333333333333333`、`=2^53`・`=2^53+1` → `9007199254740990`、`=1E+20` → `100000000000000000000`、`=1.5E-10` → `0.00000000015`、`=1234567890.12345` と入力した `15000` はそのまま。文字の列に入った `=0.1+0.2` は `0.3` の文字。`=1E+300` は、直す前と同じ `InvalidRequest` | なし (モックのテストと同じ) |
| (文言) | 見出しのセルがエラーのタブを API で作って (`=1/0`・`=NA()`)、コネクターで型の推定と読み出し | 型の推定: 途中の見出し・最後の見出し・見出しがエラーのセルだけ、のどれも `the header cell of column B (row 1) … is an error (#DIV/0!)` の形 (示す列は、それぞれ B・C・A)。読み出し: メタ情報にある列の見出しがエラー → 列 B、メタ情報の列のすぐ右がエラー → 列 D を示す。空のセルを挟んだ右のエラーは、推定でも読み出しでも見ない (読める) | なし (2026-12-21 の 2 つの直しが、実物でも同じに動く) |
| 33 | 1 つのタブに、**コードの形の目印** (キー 18 文字・値はハイフンなしの GUID 32 文字 = 50 文字。`Guid.NewGuid().ToString("N")`) を 600 個、1 回の `batchUpdate` で付ける。続けて 1 個。比べるために、別のタブに 2 回目の実測の形 (値 36 文字 = 54 文字) を 555 個と 1 個 | コードの形は **600 個まで** (601 個目は 400 `INVALID_ARGUMENT`。文言は 2 回目の実測と同じ `would exceed the allowed storage limit`)。値 36 文字の形は 555 個まで (2 回目の実測と同じ)。どちらも 30,000 文字が境目 (50 × 600 = 30,000。54 × 555 = 29,970)。600 個を付ける要求は 155 KB・約 0.8 秒 (応答 314 KB) | **2 回目の実測の「コードと同じ形」は、値が 4 文字長かった。** コネクターの目印での上限は、555 個でなく 600 個 (文書を直した。コードは数を持っていないので、直す所は無い) |
| 33 | 1 つのタブの同じ行に、コードの形の目印を 600 個。続けて、同じ行に 1 個・同じタブの別の行に 1 個 | 同じ行に 600 個が付く。その後は、同じ行も別の行も 400 (同じ文言) | なし。行ごとに、タブごとより小さい上限は無い (行の目印は、タブの 30,000 文字に数えられる) |
| 33 | タブを 10 個足し、500 個ずつ = 5,000 個の目印を、1 回の `batchUpdate` で付ける | 200。要求 1.29 MB・応答 2.62 MB・約 2.4 秒 | なし。依頼書の「5,000 行に 1 つずつ」は、1 つのタブでは作れない (600 個まで)。タブを分ければ、1 回の要求で付けられる |
| 33 | タブを 1 つ足して 600 個付ける要求を、100 回続ける (ここまでの分と合わせて、ブックに 113 タブ・66,755 個・約 334 万文字) | 100 回とも 200 (1 回 0.8〜1.3 秒。後の方が少し長い)。**ブックごとの上限には当たらなかった** | 前提は決めていなかった。ブックの全部の目印に上限があるとしても、66,755 個より上 (資料の「ブック本体に 30,000 文字」は、ブックそのものに付ける目印の話で、タブ・行の目印の合計ではない) |
| 33 | 目印が 0 個のときと 66,755 個のときに、コネクターの形の要求を 3 回ずつ (相手は目印の無いタブ) | タブの一覧 275〜382 → 301〜333 ミリ秒・グリッド 312〜409 → 305〜324 ミリ秒・目印を 1 つ付ける 337〜494 → 378〜391 ミリ秒・目印の行を読む 289〜362 → 321〜375 ミリ秒・目印を外す 360〜819 → 407〜465 ミリ秒 (変わらない)。キーで検索すると、6,755 個のときの応答は 4.06 MB (約 0.8 秒) | なし。ほかのタブに目印が溜まっていても、読み書きの時間は変わらない |

- 直に送った要求の応答は、200・400・404 だけ。生の応答は残していない (結果は上の表のとおり)
- コネクターの操作は、`.Test` に一時のテストを置いて流し、終わった後に消した (リポジトリには入れていない)
- ブックはゴミ箱の中のままで、読めて書けた (片付けのときに見たことと同じ)
- 33 の実測のために、タブを 113 個 API で足し、終わった後に消した (タブを消すと目印も消える。キーで検索して 0 個)。応答は 200 と 400 だけで、429 は出なかった (書き込みは 1 秒あまりの間を空けて送った)
- 21・10・見出しの実測のために、タブを 9 つ (直した後の確かめに、もう 1 つ) API で足し、終わった後に消した (ブックのタブと保護は、2 回目の実測の後と同じ。目印も残っていない)

2026-12-22 (メンションの通知の通し。本体 1.4.1・Extras.Server 0.42.0。同じ日に作った届け方 `GoogleChatMentionNotifier` と Example の結線を、実物の Google Chat とスプレッドシートで通した):

準備: 担当者が、Chat 用のサービス アカウントの鍵を作り直し、Chat アプリの構成のインタラクティブ機能をオンに戻して公開設定に自分を入れ、アプリを入れ直した (この時点でアプリが入っているのは、担当者との DM の 1 つだけ。テスト用のスペースは、通しの後に作った。下の表の最後の行)。Sheets 用のサービス アカウントを有効に戻して、鍵を作り直した。
Live 用のブックに、連絡のタブ `Notes` を API で足した (1 行目に見出し `NoteId`・`ProjectId`・`Title`・`Body` だけ。書式は付けていない)。
Example は、ビルド出力を、一時フォルダの DB と App.zip で `https://localhost:7137` に起動した (2026-12-18 の実物接続と同じやり方。`start-example.ps1` とデザイナのデプロイは使っていない)。メタ情報はリポジトリのファイルのまま (連絡のタブの ID は 103 と書いてあり、実物のタブの ID と違う)。
受け取る人のユーザー 2 人は、一時の DB に直に足した (「Chat の利用者」は、担当者本人の `users/数字` と、作り物の `users/数字`)。Example の画面の操作は、Claude Code がアプリの中のブラウザーで行い、Chat の画面は担当者が見た。

| 見たこと | 結果 |
|---|---|
| 鍵を作り直した後の API | Chat 用の鍵で、担当者の `findDirectMessage` が 200 (`spaceType: DIRECT_MESSAGE`・`singleUserBotDm: true`)。`GET v1/spaces` は、その DM の 1 つだけ。Sheets 用の鍵で、Live 用のブックのタブの一覧が 200 |
| `Live/` のテスト (本体 1.4.1) | Sheets の 3 件と、配列数式の表の 1 件 (ゴミ箱の中のコピーのブック) が成功。Chat の 2 件は、この時点ではテスト用のスペースが無いので流していない (Ignore。下の行で流した) |
| Example の案件の一覧 (本体 1.4.1) | 実物のブックの 3 行が出た (先頭ゼロ・0 円・日本語・日付) |
| 連絡の新規作成の画面で、本文に `@` と名前の初めを打つ | 候補に、その文字で始まる人が表示名で出る。選ぶと、本文にメンションが入る |
| 案件を選び、2 人 (DM のある人・無い人) をメンションして保存 | 保存できた。連絡のタブの 2 行目に 1 行入った (見出しだけのタブへの追加)。`ProjectId` は `000031` の文字のまま (書式を付けていない列)、`Body` は本文の HTML の文字 (`…<span class="mention" data-mention-id="2">@…</span>&nbsp; …`) |
| その保存の後の Chat (DM のある人 = 担当者) | Chat アプリとの DM に、投稿が 1 つ。1 行目が「管理者 さんが、連絡であなたをメンションしました」、2 行目が `https://localhost:7137/Main/Note/<NoteId>` で、URL の全体が 1 つのリンク |
| 同じ保存の、DM の無い人 (作り物の `users/数字`) | サーバーのログに `Mention notification by 'GoogleChat' to user '3' failed: Failed: Google Chat: DirectMessageNotFound (the recipient has no direct message with the Chat app. …)`。保存は成功し、DM のある人への投稿は出た (DM のある人の行は、ログに出ない) |
| 投稿のリンクを押す | 担当者のブラウザーで、その連絡の画面が開いた |
| 送った人の表示名を `*星* _線_ <users/1>` に変えて、もう 1 件保存 | 投稿の題は「**星** *線* ＜users/1＞ さんが、連絡であなたをメンションしました」: `*星*` は太字、`_線_` は斜体になり (記号は消える)、`<` `>` は全角の文字で出て、メンションにもリンクにもならない |
| 終わった後 | 足した連絡の 2 行は API で消した (タブは見出しだけ)。キー `codeer.lowcode.row` の目印は 0 個 |
| テスト用のスペース (メンバーは担当者だけ) を作り、入力欄で `@` とアプリ名を打つ | **候補にアプリが出ない。** Chat アプリの構成の「スペースとグループの会話に参加する」がオフだった (インタラクティブ機能をオフにしてオンに戻すと、この項目はオフに戻っている。担当者が画面で見た)。オンにして保存すると候補に出て、アプリを足せた。オフのままでも、DM は開けて投稿もできる (上の行) |
| スペースにアプリを足した後、`Live/` の Chat の 2 件 (本体 1.4.1) | 2 件とも成功 (`GET v1/spaces` は DM とスペースの 2 つ・スペースのメンバーは担当者 1 人)。これで、`Live/` の 6 件が全部 1.4.1 で通った。スペースに、テストの投稿が 1 つ残る |

- ログインしていないブラウザーで画面の URL を開くと、ログインの画面に `returnUrl` が付く (アプリの中のブラウザーで、案件の一覧の URL で見た)
- 見ていないこと: 担当者のほかの実在の利用者への通知・スマートフォンの Chat アプリでの見え方・429
- 連絡のタブは、Live 用のブックに残した (見出しだけ。タブの ID は、リポジトリの外の `$HOME\.clb-google-test\notes-sheet-id.txt`)
- 起動したサーバーは止め、一時フォルダ (DB と App.zip) は消した。リポジトリのファイルは変えていない
- `start-example.ps1 -Https` での起動と、デザイナの設定・デプロイを通した手順は、同じ日に通した (下の「手順書のとおりの通し」)

2026-12-22 (手順書のとおりの通し。[Example.md](Example.md) の 2〜6 と「実物の Google Chat で試す」を、書いてあるとおりに流した。相手は Live 用のブックと実物の Chat。コードは直していない):

デザイナの画面の操作 (プロジェクトを開く・メニューのメタ情報の更新・デプロイ) は担当者がした (「できた」との報告。画面の文言とデザインチェックの案内は、Claude Code は見ていない。結果は、できたファイルで確かめた)。

| 手順 | したこと | 結果 |
|---|---|---|
| 2 デザイナの設定 | `Design/designer.settings.Development.json` を、手順書の形で作った (接続文字列は、Live 用のブックと 3 つのタブ・`AllowWrite=true`) | git からは見えない (`.gitignore`) |
| 4 ログインの DB | `LowCodeApp.Designer.exe sql … --datasource Main --file …/main.sql --out …` | 終了コード 0。結果のファイルは `recordsAffected: 1`。DB のファイルができた |
| 3 メタ情報の更新 | デザイナで `app.clprj` を開き、Tools > Google スプレッドシートのメタ情報を更新 | メタ情報のファイルが書き換わった。表は 3 つ (`Notes`・`Projects`・`Requests`)。キーと列 (名前・型・ReadOnly・KeepType) はリポジトリのファイルと同じで、変わったのはタブの ID だけ (実物の ID が入る)。連絡の表の 4 列は、どれも String |
| 5 デプロイ | デザイナでデプロイ | `C:\Codeer.LowCode.Blazor.Local\Designs\GoogleWorkspace\App.zip` ができた (13,185 バイト) |
| 6 起動 | Chat の鍵を環境変数 `GoogleChat__ServiceAccountKeyFile` に入れて、`start-example.ps1 -Https` | 「アプリ: https://localhost:7137/」「メンションの通知 (Google Chat): 送る (環境変数 GoogleChat__* の設定を使う)」と出て、ビルドし直し (最初の起動。29 秒)、`https://localhost:7137` で待ち受けた |
| 画面 | admin でログイン | 案件の一覧に実物の 3 行 (先頭ゼロ・0 円・日付)・依頼の一覧に 2 行 (案件の名前が出る)・クロス集計の合計は 8,000 |
| メンション | ユーザーの表に、宛先 (`chat_user`) に担当者の `users/数字` を入れた人を足し、連絡の新規作成で、案件を選び、本文で `@受け` → 候補から選んで保存 | 「更新しました」。実物の連絡のタブの 2 行目に、`NoteId` (GUID)・`000033` (文字のまま)・件名・本文の HTML が入った。連絡の一覧に 1 件。サーバーのログに、通知の失敗の行は無い。担当者の画面で、Chat アプリとの DM に投稿が出て、リンクで連絡の画面が開いた (「出た・開けた」との報告) |

- デザイナで開いてデプロイした後、デザインのファイルが書き直されていた (`Modules/` の 6 つの JSON と `app.clprj`): 改行が CRLF にそろう・末尾の改行が無くなる・項目の順が変わる・クロス集計のモジュールに空の検索条件が足される・`app.clprj` の `Versions` が今のアセンブリの版 (本体 1.4.1.0・Extras 0.40.0.0) になる。どの操作 (開く・保存・デプロイ) で書き直されたかは見ていない。書き直された形のままで、`.Test` 218 件・SeleniumTest 17 件・DesignerTest 5 件が通ったので、その形をリポジトリに入れる (戻しても、次にデザイナで開いたときに同じ差分が出るため)
- メタ情報のファイルは、実物のタブの ID が入ったので、確かめた後にリポジトリの内容へ戻した (デプロイした App.zip には、取り直したものが入っている)
- 手順書と違う所は出なかった (書いてあるとおりに流して、止まる所が無かった)
- アプリの口 (Chat アプリのサービス アカウント) では、DM の投稿の一覧は読めない (`GET v1/{space}/messages` は 403 `ACCESS_TOKEN_SCOPE_INSUFFICIENT`)。投稿が出たことは、担当者の画面で見る
- 終わった後: 起動したアプリを止め、足した連絡の行を API で消した (タブは見出しだけ・目印は 0 個)
- 残したもの: デザイナの設定・DB (足した利用者の行も)・App.zip (どれもリポジトリの外か、git から見えない所。検証の環境と同じく、リリースまで残す)

2026-12-22 (保護と目印の上限の直しを実物で。同じ日に直した 2 つ (保護の 400 を `Forbidden` にする・目印がいっぱいのときに掃除を案内する) を、コネクターを通して流した。直したときは検証の環境を片付けた後で、相手はモックだけだった。
相手は、REQ-01 用のブック (ゴミ箱の中) に残っていた `ProtCol` (C 列を「自分のみ」で保護)・`ProtSheet` (シートの全体を保護) と、API で足したタブ。コードは直していない):

| REQ-01 | したこと (コネクターの操作) | 結果 |
|---|---|---|
| 38 | `ProtCol`: 保護していない列の更新 | 成功 |
| 38 | `ProtCol`: 保護した列の更新 | `Forbidden` (HTTP 400・`INVALID_ARGUMENT`)。文言は、Google の文言 (前置きは `Invalid dataFilterValueRange[0]:`) の後に、案内 (`Nothing was written. Add the service account to the editors of the protected range, or remove the protection.`) |
| 38 | `ProtCol`: 行の追加 (保護した列には値を書かない) | `Forbidden` (同じ文言。前置きは無い) |
| 38 | `ProtCol`: 行の削除 | `Forbidden` (同じ文言。前置きは `Invalid requests[0].deleteDimension:`) |
| 38 | `ProtSheet`: 更新・行の追加・行の削除 | 3 つとも `Forbidden` (`ProtCol` の同じ操作と同じ文言) |
| 38 | 終わった後の 2 つのタブ | 行は前と同じ。キー `codeer.lowcode.row` の目印は 0 個 |
| 33 | API で足したタブ (見出しと 2 行) に、コードの形の目印 (値 32 文字) を 600 個付け (2 つの行に 300 個ずつ)、更新・削除 | どちらも `InvalidRequest` (HTTP 400・`INVALID_ARGUMENT`)。文言は、案内 (`the tab is full of row markers …`・`Nothing was written to the rows.`・アプリを止めて、キーで指す `deleteDeveloperMetadata` を送る) の後に、Google の文言 (`Invalid requests[0].createDeveloperMetadata: Adding the requested developer metadata would exceed the allowed storage limit.`)。行は変わらず、目印は 600 個のまま |
| 33 | 同じタブに、行の追加 | 成功 (表のすぐ下に入る。追加は目印を使わない) |
| 33 | [GoogleSheets.md](GoogleSheets.md) の「制限」に書いてある掃除の要求を、そのまま送る | 200。600 個が消える (キーで検索して 0 個) |
| 33 | 掃除の後に、更新・削除 | どちらも成功。目印は残らない |

- 保護の文言は、要求の形 (更新・追加・削除) によって前置きが違うが、3 つとも見分けられた
- コネクターの操作は、`.Test` に一時のテストを置いて流し、終わった後に消した (リポジトリには入れていない)。足したタブは消した (ブックのタブと保護は前と同じ。目印は 0 個)

2026-12-22 (利用者の ID を一覧にする道具。`.Server` の `GoogleChatMembers` と Example の `Tools/ListChatUsers` を作る前に、使う 2 つの要求の応答の形を見て、作った後に道具を流した。
相手は、Chat アプリの入っている DM 1 つ (担当者) と、テスト用のスペース 1 つ (メンバーは担当者 1 人)。読むだけで、投稿はしていない。コードは、作ったばかりのもので、実測の後に直した所は無い):

| REQ-01 | したこと | 結果 |
|---|---|---|
| 48 | `GET v1/spaces` | 200。`spaces[]` に 2 つ。DM: `name`・`type: DM`・`singleUserBotDm: true`・`spaceThreadingState: THREADED_MESSAGES`・`spaceType: DIRECT_MESSAGE`・`spaceHistoryState: HISTORY_ON`・`lastActiveTime`・`membershipCount.joinedDirectHumanUserCount: 1`・`spaceUri`。スペース: `type: ROOM`・`spaceType: SPACE`・`displayName`・`createTime`・`customer` が入り、`singleUserBotDm` は無い |
| 48 | `GET v1/{space}/members` (DM とスペース) | 200。`memberships[]` に人が 1 人: `name` (`spaces/…/members/数字`)・`state: JOINED`・`member` (`name: users/数字` (21 桁)・`displayName`・`type: HUMAN`・`domainId`)・`createTime`・`role` (DM は `ROLE_MEMBER`、スペースは作った人なので `ROLE_MANAGER`)・`affiliation: INTERNAL`。Chat アプリ自身は出ない。メールアドレスの項目は無い |
| 48 | `GET v1/spaces?pageSize=1` を、`nextPageToken` でたどる | 4 ページ: スペース 1 つ + `nextPageToken` → **`spaces` が無く `nextPageToken` だけ** → スペース 1 つ + `nextPageToken` → スペースもトークンも無い。`pageSize=2` では、1 つ + `nextPageToken` → 1 つ (トークンなし)。頼んだ件数より少ないページ・空のページにも続きがある (件数で終わりを決められない。何が枠を使っているのかは分からない) |
| 48 | `GET v1/{space}/members?pageSize=1` (スペース) | 2 ページ: 1 人 + `nextPageToken` → 人もトークンも無い |
| 48 | 道具 (`Tools/ListChatUsers`) を、Chat 用の鍵で流す (引数で渡す形と、環境変数 `GoogleChat__ServiceAccountKeyFile` で渡す形) | 終了コード 0 (約 1.8 秒)。見出しと 1 行: `users/数字` は 5 章のファイルの `ChatUser` と同じ値・表示名あり・DM「あり」・スペースの欄にテスト用のスペースの表示名。2 つの形で同じ出力 |
| - | 道具を、同じプロジェクトの Sheets 用のサービス アカウントの鍵で流す | 同じ出力 (断られない)。**Chat アプリのプロジェクトのサービス アカウントなら、Chat アプリ用に作ったものでなくても、`chat.bot` のトークンで Chat アプリとして読める** |
| - | Sheets 用の鍵で、`findDirectMessage` (担当者) | 200。Chat 用の鍵のときと同じ DM |
| - | Sheets 用の鍵で、テスト用のスペースに投稿 (じかに 1 つ。`markupSyntax: MARKUP_SYNTAX_CHAT`・`requestId`・`messageId` つき) | **200 で投稿される**。`sender.type: BOT`・`sender.name` は `users/数字` |
| - | 同じ `requestId`・`messageId` を、Chat 用の鍵で送る | 200 で、初めの投稿がそのまま返る (`name`・`sender.name`・`createTime` が同じ。投稿は増えない)。**2 つの鍵は、同じ Chat アプリとして扱われる** |
| - | Sheets 用の鍵の投稿を、Chat 用の鍵で `client-...` の ID で読む | 200。同じ投稿 |
| - | `Live/` の Chat の 2 件を、鍵のファイルを Sheets 用の鍵に替えて流す (コネクターを通す) | 2 件とも成功 (スペースへの投稿と送り直し・無いスペース) |

- 前提と違った所: モックに、この 2 つの要求の口が無かった。足して、上の形 (時刻・`spaceUri`・`customer`・`domainId`・`affiliation` を除く) を `MockShapeTest` に入れた
- 続きのページは、`nextPageToken` が無くなるまでたどる作りにした (空のページで止めると、後ろのスペースを落とす)
- Chat アプリの身元は、サービス アカウントでなくプロジェクト: Chat アプリを構成したプロジェクトにあるサービス アカウントの鍵は、どれも Chat アプリとして読めて、投稿もできる。
  Sheets と Chat を同じプロジェクトに置くと、Sheets 用の鍵でも Chat に投稿できる (別のプロジェクトのサービス アカウントが Chat アプリになれないことは、見ていない)。この投稿で、テスト用のスペースに投稿が 2 つ増えた (消す口は無い)
- 見ていないこと: 2 人以上の一覧・アプリをインストールしていないスペースのメンバーが出るか (この回の相手は、DM も開いている 1 人だけ)・組織の外の利用者 (`affiliation`)・件数を書かないときに 1 ページに入る数
- 出力の実物の値 (スペースの ID・`users/数字`・表示名) は、会話にも記録にも出していない (形と件数だけを見た)

2026-12-22 (保存の途中で行を動かす。本物のコネクターの更新と削除の途中に、行を動かす要求を割り込ませた。
相手は、REQ-01 用のブック (ゴミ箱の中) に API で足したタブ (見出しと 8 行。キーは 1〜8)。更新・削除の目当ては 5 の行 (6 行目)。
割り込みは、コネクターの送信に挟んだ処理が、決めた要求の直前に、同じトークンで `batchUpdate` を 1 つ送る形 (画面の手の操作ではない。画面の操作で目印が行と一緒に動くことは、順 5 で見ている)。コードは直していない):

| 操作 | 割り込む所 | 割り込ませたこと | 結果 | 後のタブ |
|---|---|---|---|---|
| 更新 | (割り込みなし) | - | 成功 | 5 の行だけが変わる |
| 更新 | タブを読んだ後・目印を付ける前 | 上に行を挿入 | `Conflict` (`The rows of table 'Projects' were moved while writing (the key of the row changed). Nothing was written. Try again.`) | 何も書かれない |
| 更新 | 目印を付けた後・確かめる前 | 上に行を挿入 | 成功 | 1 行下がった 5 の行に書かれる |
| 更新 | 確かめた後・書く前 | 上に行を挿入 | 成功 | 同じ |
| 更新 | 確かめた後・書く前 | その行を一番下へ移動 (`moveDimension`) | 成功 | 動いた先の 5 の行に書かれる |
| 更新 | 確かめた後・書く前 | キーの降順に並べ替え (`sortRange`) | 成功 | 並べ替えた先の 5 の行に書かれる |
| 更新 | 確かめた後・書く前 | その行を削除 | 更新できなかった (`IsUpdated=false`) | ほかの行は変わらない |
| 更新 | 目印を付けた後・確かめる前 | その行を削除 | 更新できなかった (書く要求を送らない) | ほかの行は変わらない |
| 更新 | 確かめた後・書く前 | その行のキーを書き換え | 成功 | キーの変わった同じ行に書かれる (確かめた後のキーの変更には気づかない) |
| 削除 | (割り込みなし) | - | 成功 | 5 の行が消える (消した後の目印の GET は 404) |
| 削除 | タブを読んだ後・目印を付ける前 | 上に行を挿入 | `Conflict` (更新のときと同じ文言) | 何も消えない |
| 削除 | 目印を付けた後・確かめる前 | 上に行を挿入 | 成功 | 5 の行が消える |
| 削除 | 位置を読んだ後・消す前 | 上に行を挿入 | `WriteResultUnknown` (`… the rows were moved while deleting, so another row (row 6 at that moment) was deleted and the row asked for remains. Check the tab (File > Version history of the spreadsheet) and restore the row.`) | 4 の行が消え、5 の行は残る |
| 削除 | 位置を読んだ後・消す前 | その行を一番下へ移動 | `WriteResultUnknown` (同じ文言) | 6 の行が消え、5 の行は残る |
| 削除 | 位置を読んだ後・消す前 | キーの降順に並べ替え | `WriteResultUnknown` (同じ文言) | 4 の行 (並べ替えた後の 6 行目) が消え、5 の行は残る |
| 削除 | 位置を読んだ後・消す前 | **ほかの人が、その行を削除** | **例外なし (成功として返る)** | 5 の行 (ほかの人が消した) のほかに、**6 の行も消える** (コネクターが、詰まって 6 行目に来た行を消した) |
| 削除 | 目印を付けた後・確かめる前 | その行を削除 | 成功 (消す要求を送らない) | 5 の行だけが消えている |

- **前提と違った所**: 最後から 2 つ目。位置を読んでから消すまでの間に、ほかの人が同じ行を消すと、コネクターはすぐ下の行を消して、成功として返る。
  目印は、頼んだ行と一緒に消えているので、消した後の確かめ (目印の GET が 404) では「正しく消せた」と見分けが付かない。モックのテストにも無かった形。**同じ日に直した** (下の「削除の直しを実物で」。この表は、直す前の動き)
- ほかは、設計のとおり: 目印を付ける前のずれは `Conflict` で何も書かない・目印を付けた後は、行が動いても目印の行に書く・削除の窓で行が動くと別の行を消して、`WriteResultUnknown` で伝える (これも、下の直しで「何も消さずに `Conflict`」に変わった)
- どの形でも、終わった後に目印は残らない (別の行を消したときも、コネクターが外す)
- 続けて送る 2 つの要求の間は 0.2〜0.4 秒、更新・削除の全体は 2.5 秒ほど (担当者の PC から)
- コネクターの操作は、`.Test` に一時のテストを置いて流し、終わった後に消した (リポジトリには入れていない)。足したタブは消した (ブックのタブは前と同じ。目印は 0 個)

2026-12-22 (429。上の実測を、間を空けずに流したら、書き込みの割り当てに当たった。実物で 429 が出たのは初めて。そのまま、応答の形とコネクターの動きを控えた。相手は同じタブ):

| REQ-01 | したこと | 結果 |
|---|---|---|
| 56 | 書き込み (同じセルへの `values.update`) を続けて送る | その 1 分の 60 回ほどで 429 (直前の実測の書き込みと合わせて。続けて送った分では 55 回目) |
| 56 | 429 の応答 | `error.code: 429`・`error.status: RESOURCE_EXHAUSTED`・`error.message` は `Quota exceeded for quota metric 'Write requests' and limit 'Write requests per minute per user' of service 'sheets.googleapis.com' for consumer 'project_number:数字'.`。`error.details` に、`ErrorInfo` (`reason: RATE_LIMIT_EXCEEDED`。`metadata` に `quota_limit_value: 60`・`quota_unit: 1/min/{project}/{user}`・`quota_limit: WriteRequestsPerMinutePerUser` など) と `Help` (割り当ての引き上げの申請の案内の URL)。**`Retry-After` のヘッダーは無い** |
| 56 | 読み出し (`values.get`) を続けて送る | 66 回目で 429。文言は `'Read requests'`・`'Read requests per minute per user'` (`quota_limit_value: 60`)。ほかは書き込みのときと同じ (`Retry-After` は無い) |
| 56 | 読み出しが 429 の間に、コネクターで表を読む | 同じ要求を 4 回送り (間は 1.4 秒・2.3 秒・4.3 秒)、8.5 秒後に `ServiceUnavailable` (HTTP 429・`RESOURCE_EXHAUSTED`)。例外の文言は Google の文言のまま (プロジェクトの番号が入る) |
| 56 | 書き込みが 429 の間に、コネクターで削除 (1 回目に流したときに出た) | 目印を付ける要求を 4 回送って `ServiceUnavailable`。行は変わらず、目印も残らない |

- **割り当ては、サービス アカウント 1 つにつき、読み出しが 1 分に 60 回・書き込みが 1 分に 60 回** (会社の組織のプロジェクトの既定)。コネクターの読み出し 1 回は、タブ 1 つにつき要求 2 つ・更新 1 回は、読み出し 3 つと書き込み 3 つ
- コネクターのやり直し (4 回・合わせて 7〜8 秒) は、1 分の窓が明けるのを待てない。`Retry-After` が無いので、待つ時間は自前の間隔 (1・2・4 秒) になる
- 前提と違った所: 無い (やり直して、だめなら `ServiceUnavailable`。書き込みは何も書かない)。モックは、`Retry-After` を仕込んだときだけ付ける (実物は付けない)。`error.details` は返さない
- 見ていないこと: 5xx・Chat の 429・プロジェクトごとの割り当て (1 分に 300 回、と公開資料にある) に当たったときの文言
- 1 回目に流したときの出力に、プロジェクトの番号がそのまま出た (会話の中だけ。リポジトリと記録には書いていない)。その後は、伏せて表示した

2026-12-22 (削除の直しを実物で。上の「前提と違った所」を直した。先に、直し方の前提を API で確かめ、直した後のコネクターを、同じやり方 (途中に行を動かす要求を割り込ませる) で流した。
相手は、REQ-01 用のブック (ゴミ箱の中) に API で足したタブ (どちらも、終わった後に消した) と、前の実測で残っていた保護したタブ):

直し方の前提 (目印を 3 行目に付けたタブに、じかに要求を送った):

| したこと | 結果 |
|---|---|
| `developerMetadata:search` を、`developerMetadataLookup` の `metadataId` + `metadataLocation` (行の `dimensionRange`) + `locationMatchingStrategy: EXACT_LOCATION` で | 目印のある行を指すと 1 個、別の行を指すと 0 個。**目印を、ID と位置の両方で指せる** |
| `updateDeveloperMetadata` を、合う目印が無いフィルターで | 200 (`replies[0]` は `{"updateDeveloperMetadata": {}}`)。エラーにならないので、「合わなければ要求の全体を止める」歯止めには使えない |
| 1 つの `batchUpdate` に 3 つ (その行にある目印を外す (ID と位置で指す)・同じ `metadataId` の目印をその行に付け直す・その行を消す)。目印が別の行にあるとき | **400 `INVALID_ARGUMENT`** (`Invalid requests[1].createDeveloperMetadata: Cannot add developer metadata with ID [N] because developer metadata with that ID already exists.`)。何も消えず、目印は元の行のまま |
| 同じ 3 つ。目印がその行にあるとき | 200。`replies[0].deleteDeveloperMetadata.deletedDeveloperMetadata` に外した目印、`replies[1].createDeveloperMetadata.developerMetadata` に付け直した目印 (同じ ID)、`replies[2]` は `{}`。行が消え、目印の GET は 404 |
| 同じ 3 つ。目印がもう無いとき (行ごと消えた後) | 200。`replies[0]` は `{"deleteDeveloperMetadata": {}}`。付け直しが通り、その番号の行が消える (止まらない。応答で見分けられるだけ) |
| 1 つの `batchUpdate` に、行の削除と、断られる要求 (2 行を指す目印) を、この順で | 400。行は消えていない (どれかが断られると、前の要求も行われない) |

直した後のコネクター (見出しと 8 行。キーは 1〜8。目当ては 5 の行 (6 行目)):

| 割り込む所 | 割り込ませたこと | 結果 | 後のタブ |
|---|---|---|---|
| (割り込みなし) | - | 成功 | 5 の行が消える (消す要求は 1 つ。消した後の目印の GET は送らない) |
| タブを読んだ後・目印を付ける前 | 上に行を挿入 | `Conflict` (`… were moved while writing (the key of the row changed). Nothing was written. Try again.`。前と同じ) | 何も消えない |
| 目印を付けた後・確かめる前 | 上に行を挿入 | 成功 | 5 の行が消える |
| 位置を読んだ後・消す前 | 上に行を挿入 | **`Conflict`** (`The rows of table 'Projects' were moved while deleting. Nothing was deleted. Try again.`。HTTP 400) | **何も消えない** |
| 位置を読んだ後・消す前 | その行を一番下へ移動 | `Conflict` (同じ文言) | 何も消えない |
| 位置を読んだ後・消す前 | キーの降順に並べ替え | `Conflict` (同じ文言) | 何も消えない |
| 位置を読んだ後・消す前 | **ほかの人が、その行を削除** | **`WriteResultUnknown`** (`… the row asked for was deleted by someone else at the same moment, so another row (the row that moved up to row 6) was deleted. Check the tab (File > Version history of the spreadsheet) and restore the row.`) | 5 の行 (ほかの人が消した) と、6 の行 (コネクターが消した) が消える。**消すことは防げないが、伝わる** |
| 目印を付けた後・確かめる前 | その行を削除 | 成功 (消す要求を送らない) | 5 の行だけが消えている |
| 位置を読んだ後・消す前 | 上に行を挿入し、`Conflict` の後にもう一度消す | 1 回目は `Conflict`、2 回目は成功 | 5 の行が消える |
| (保護したタブ) | 列を保護したタブ・シートの全体を保護したタブの行の削除 | `Forbidden` (前と同じ文言。前置きは `Invalid requests[2].deleteDimension:` に変わった) | 何も消えない |

- 断られたとき (400) に、行が動いたのか、ほかの理由 (保護など) なのかは、Google の文言でなく、目印の今の位置を読み直して見分ける (読んだ位置と違えば、行が動いた)
- どの形でも、終わった後に目印は残らない。要求の数は、成功のときに 1 つ減った (消した後の GET が無い)。断られたときは、目印の位置の読み直しが 1 つ増える
- 残る隙間は、ほかの人が同じ行を消した形だけ (気づけるが、防げない)。行番号を使わずに行を消す要求は、Sheets API に無い
- コネクターの操作は、`.Test` に一時のテストを置いて流し、終わった後に消した。足したタブは消した (ブックのタブは前と同じ 12 個。目印は 0 個)

2026-12-22 (パッケージを参照するホストを実物に。削除の直しの後のソースで、3 つのパッケージ (0.1.0) を作り直し、`Docs/TODO.md` の 2 の 3 の手順で、Example の写しをパッケージ参照に替えたホストを作った (リポジトリの外。利用者の NuGet のキャッシュには入れていない)。
相手は、Live 用のブックと、実物の Chat (担当者 1 人)。Web アプリは、写しのビルド出力を、一時フォルダの DB と App.zip で `https://localhost:7137` に起動した。コードは直していない):

| したこと | 結果 |
|---|---|
| パッケージの中身と依存 | `lib/` の DLL・README・LICENSE。Server → 本体 1.4.1、Designer → Server 0.1.0・本体 1.4.1・本体の Designer 1.4.1、Extras → Server 0.1.0・Extras.Server 0.42.0 (前と同じ) |
| 写しのホスト (`LowCodeApp.Server`) と道具 2 つのビルド | 成功 (警告なし)。ビルド出力のコネクターの DLL は、パッケージの DLL と同じ (バイト単位) |
| `Tools/UpdateMetadata` (パッケージ参照) で、実物のブックからメタ情報を取り直す | 成功。タブの ID のほかは、リポジトリのファイルと同じ |
| `Tools/ListChatUsers` (パッケージ参照) | 成功。検証用の利用者の `users/数字` の行が出る |
| Web アプリ: 案件の一覧・クロス集計 | 実物のブックの 3 件と、依頼の金額の合計 (8,000) が出る |
| Web アプリ: 案件の追加 → 更新 → 削除 | どれも成功。追加した行が表のすぐ下に入り (値は文字と数値のまま)、状況の更新が反映され、削除で消える |
| Web アプリ: 連絡の追加 (案件をリンクの検索の一覧から選び、本文で `@` を打って候補から選ぶ) → 削除 | 保存に成功。連絡のタブに、キー (GUID)・案件の番号 (`000031` の文字)・件名・本文の HTML が入る。担当者の DM に投稿が出た。サーバーのログに、届け方の失敗の行は無い。削除で消える |

- 終わった後のブックは、前と同じ (案件 3 行・連絡は見出しだけ・目印 0 個)。サーバーのログに、失敗・警告の行は無い
- メンションの通知は、担当者の DM に投稿が出た (担当者が画面で見た。Chat アプリの権限では DM の投稿を読めないので、Claude Code は見ていない。投稿のリンクを開くことは、この回は見ていない)
- つないだのは、`.Server` と `.Extras` のパッケージ (Web アプリと道具)。`.Designer` のパッケージ (デザイナ) は、実物にはつないでいない
- 起動したアプリは止め、写し・パッケージ・一時フォルダは消した

2026-12-22 (割り当ての戻り方と、やり直しの直しを実物で。割り当てに当たったときのやり直しを決めるために、戻り方を測った。その後、直したコネクターを、割り当てに当てた直後に流した。相手は、REQ-01 用のブックと、API で足したタブ (終わった後に消した)):

| REQ-01 | したこと | 結果 |
|---|---|---|
| 56 | 小さい読み出し (`values.get` で 1 セル) を、0.55 秒おきに 130 秒送る | 237 回のうち、200 が 174 回・429 が 63 回。初めの 429 は 58 秒後の 107 回目 (初めの 1 分に 106 回通った)。その後の 30 秒ほどは、ほとんど 429 (ところどころ 2〜4 回ずつ通る)。90〜120 秒は全部通り、120 秒からまた 429 |
| 56 | 429 の応答の `error.details` の中身 | `ErrorInfo` の `metadata` は、`quota_metric` (`sheets.googleapis.com/read_requests`)・`quota_unit` (`1/min/{project}/{user}`)・`quota_location` (`global`)・`consumer` (`projects/数字`)・`quota_limit`・`window_start_time` (秒の Unix 時刻の文字)・`quota_limit_value` (`60`)・`service`。`Help` は、割り当ての引き上げの案内の URL |
| 56 | 429 になった後、2 秒おきに 1 回ずつ送る | `window_start_time` の 68〜75 秒後は 429 (どの応答の `window_start_time` も同じ)、78 秒後から通る (その後の 90 秒は全部通った)。窓の始まりの 60 秒後を過ぎても、すぐには戻らない |
| 56 | 読み出しの割り当てに当てた直後 (じかに送って 63 回目で 429) に、直したコネクターで表を読む | タブの情報の要求は通り、グリッドの要求が 429・429 (間は 5.1 秒・9.2 秒) の後、3 回目で 200。14.7 秒で読めた |
| 56 | 書き込みの割り当てに当てた直後 (じかに送って 62 回目で 429) に、直したコネクターで更新 | 目印を付ける要求が 429 を 3 回 (間は 4.3 秒・8.5 秒・17.1 秒)、4 回目 (30.6 秒後) で 200。続きの要求も通り、31.5 秒で更新が成功。頼んだ行だけが書き換わり、目印は残らない |

- **「1 分に 60 回」は、きっちりした数ではない**: 60 回より多く通る回がある。断られている間も、ところどころ通る。断られた要求を送り続けていても、戻る
- 断られ始めてから通るようになるまでは、見た範囲で 15〜30 秒ほど。明ける時刻は、応答からは決められない (`Retry-After` は無く、`window_start_time` の 60 秒後でもない)
- **コードを直した**: 1 分ごとの割り当ての 429 (`reason` が `RATE_LIMIT_EXCEEDED` で、`quota_unit` が `1/min` で始まる) は、やり直しの間を 1・2・4 秒でなく 4・8・16 秒 (+ 1 秒までのゆらぎ) にする。4 回とも断られたら、Google の文言の後に案内を付けた `ServiceUnavailable`。
  実物の応答がこの形として見分けられたことは、やり直しの間 (4〜5 秒・8〜9 秒・16〜17 秒) で確かめた。モックの 429 を実物の形にして、`MockShapeTest` に足した
- 見ていないこと: 4 回とも断られたときの例外の文言 (実物では、待っている間に通った。偽物の HTTP とモックで確かめただけ)・`values:batchGetByDataFilter` (`POST` の読み出し) が、読み出しと書き込みのどちらの割り当てに数えられるか・プロジェクトごとの割り当てと、1 分ごとでない割り当てに当たったときの形・Chat の 429
- 流した後のブックは、前と同じ (タブ 12 個・目印 0 個)。応答のプロジェクトの番号は、伏せて表示した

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
- 前提と違った所は、担当者に伝えてから VerifiedBehavior.md と TODO.md に反映し、コード・モック・文書を直す作業に移ります

## 7. つまずく所

初めに書いたのは、公開資料とリポジトリの文書の読みです。実物で出会ったものは、日付を付けて書き足してあります (日付の無い行は、読みのままです)。実物で出会ったものは、ここに足してください。
組織の設定でつまずく所 (鍵のポリシー・組織の外への共有・Chat アプリの公開) は、このコネクターの利用者も同じ所でぶつかります。変えた設定と手順を記録して、利用者向けの文書の材料にします。

### 会社の組織で進めるとき

- 管理者の権限が要る所は、3.2 の表です。通らない操作があったら、回避の方法を探す前に、表の行に当てはまるかを見て管理者に頼みます。**組織の設定を、検証のために広げてもらいません** (例外は検証用のプロジェクトに限る)
- 管理コンソールの設定を変えてもらったときは、反映に時間がかかることがあります (最長 24 時間ほど、という記述が管理者向けヘルプにある)
- 個人の Google アカウントでログインしたブラウザーで操作すると、会社の組織の外に作ってしまいます。作ったものが見当たらないときは、まずログインしているアカウントを確かめます
- 会社の組織の設定での結果 (2026-12-17 に担当者が画面で見た。何も変えていない):
  - ドライブの組織の外との共有: オン (3.5 の共有は通る見込み)
  - 利用者による Chat アプリの追加: オン (4 章の追加は通る見込み)
  - 鍵の作成を止める組織のポリシー (`iam.disableServiceAccountKeyCreation` と `iam.managed.disableServiceAccountKeyCreation`): 検証用のプロジェクトを選んで「組織のポリシー」を開き、一覧を `disableServiceAccountKeyCreation` で絞り込むと、どちらも「適用状態」の列が「非アクティブ」 (止められていない見込み。3.4 で実際に鍵を作って確かめる)。
    リソースを選ばずに開くと「このページを表示するには、プロジェクトを選択してください。」と表示され、見られない
- 設定を変えたときの履歴が残る所 (公開資料の読み。この組織では確かめていない): 管理コンソールは レポート > 監査と調査 > 管理ログイベント、Google Cloud は Cloud Audit Logs の管理アクティビティのログ (ログ エクスプローラ)。
  変えた設定は、履歴とは別に、この章にも内容と日付を書く

### プロジェクトと鍵

- プロジェクトを作れないときは、組織で利用者の作成の権限を外しています (組織ができたときはドメインの全員に付くが、通常の運用では外すもの、と Google Cloud の資料にある)。管理者に頼みます
- サービス アカウントの鍵の作成が、組織のポリシー (`iam.disableServiceAccountKeyCreation`) で止められていることがあります。2024-05-03 以降にできた組織には、既定で安全側のポリシーが付く、と Google Cloud の資料にあります。それより古い組織でも、会社が自分で付けていることがあります。
  コネクターは鍵での認証しか持っていないので、止められていたら、管理者に検証用のプロジェクトだけを例外にしてもらいます。認められなければ、会社の組織では進められません (回避せずに、担当者と相談する)。
  例外にしてもらった手順は、利用者向けの文書 ([GoogleSheets.md](GoogleSheets.md) の「準備」) の材料になるので記録します
- API を有効にしていないプロジェクトの鍵で呼ぶと、403 `PERMISSION_DENIED` になります (REQ-01 の 44。2026-12-21 に実測。`error.details` の `reason` は `SERVICE_DISABLED` で、文言に有効にする画面の URL が入る。6 章の「2 回目の実測」)
- PC の時計がずれていると、JWT が断られることがあります (REQ-01 の 40)

### ブックとタブ

- ブックの共有は、サービス アカウントのメールアドレスに対して行います。サービス アカウントのメールアドレスは組織のドメインの外なので、組織の外への共有を禁じている設定では共有できないことがあります (REQ-01 の 45)。
  共有できなければ、管理者に共有の設定を確かめてもらいます。許可したドメインに限る設定は Workspace のドメインが対象なので、サービス アカウントを通せない可能性があります (管理者向けヘルプの読み。確かめていません)。
  通せなければ、会社の組織では Sheets を確かめられません。組織の設定を広げてもらわずに、担当者と相談します
- 会社の組織の設定 (組織の外との共有がオン) では、サービス アカウントを足すときに次の警告が出て、そのまま共有できました (2026-12-17。設定は変えていない)。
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
- スペースの入力欄の `@` の候補にアプリが出ないときは、Chat アプリの構成の「スペースとグループの会話に参加する」を見ます。インタラクティブ機能をオフにしてオンに戻すと、オフに戻っています (2026-12-22)
- 投稿は消せません。テスト用のスペースにだけ送ります

## 8. 検証を終えたら

会社の組織に作ったものを片付けます。残すものがあるときは、何を・なぜ残すかを担当者が決めます。

- **鍵を消す**: Google Cloud コンソールのサービス アカウントの鍵の一覧から消し、`$HOME\.clb-google-test\keys\` のファイルも消す。鍵は平文のファイルなので、使わない間は残さない
- **Chat を片付ける**: 利用者 A がアプリを外す。テスト用のスペースを消す。Chat アプリの構成を、誰にも公開しない状態に戻す (投稿そのものは消せない)
- **ブックを片付ける**: サービス アカウントへの共有を外す。ブックを残すか消すかを決める
- **プロジェクトを片付ける**: 続けて使わないなら、プロジェクトを消す (サービス アカウントも一緒に消える)。残すなら、鍵だけは消しておく
- **組織の設定を戻す**: 例外にしたポリシー・変えた設定を元に戻す (管理者に頼んだものは、戻してもらう)。検証のためにもらった管理者の権限 (特権管理者・Google Cloud の組織の役割) を返す
- 実測の生の記録 (`$HOME\.clb-google-test\REQ-01\`) には、会社の実物の値が入っています。リポジトリの文書に伏せ字で反映し終えたかを確かめてから、消します
- この文書の「進み具合」に、片付けた日を書く

### 片付けた結果 (2026-12-18・21・22)

残すものは、担当者が決めました: Google Cloud のプロジェクトは残して鍵だけ消す・ブックは Live 用だけ残す・手元のファイルは鍵と生の記録を消す (後で Live テストを流し直せるようにするため)。

| もの | したこと | 日 | 確かめ |
|---|---|---|---|
| Chat: 利用者 A との DM のアプリ | 担当者がアプリを外した | 2026-12-18 | `findDirectMessage` が 404 になった |
| Chat: テスト用のスペース 2 つ | 担当者が消した | 2026-12-18 | 投稿・読み出しが 403 になり、`GET v1/spaces` が空になった |
| Chat アプリの構成 | インタラクティブ機能をオフにしたまま (公開設定は、オフにしたときに消えている) | 2026-12-18 | 画面は担当者が見た |
| ブック: REQ-01 用・コピー | 担当者がゴミ箱に入れた (ゴミ箱は空にしていない。サービス アカウントへの共有は外していない) | 2026-12-18 | API では見分けられない (ゴミ箱の中でも読めて書ける。6 章の「片付けのときに見たこと」) |
| Chat 用のサービス アカウントの鍵 | 担当者がコンソールの鍵の一覧から消した | 2026-12-21 | その鍵でのトークンの要求が 400 `invalid_grant` になった |
| Sheets 用のサービス アカウント | 担当者が無効にした | 2026-12-21 | その鍵でのトークンの要求が 400 `invalid_grant` になり、無効にする前のトークンも 401 になった |
| Sheets 用のサービス アカウントの鍵 | 担当者がコンソールの鍵の一覧から消した (無効にした後) | 2026-12-21 | 担当者の知らせによる (手元の鍵のファイルを先に消したので、API では確かめていない) |
| 手元の鍵のファイル 2 つ (`$HOME\.clb-google-test\keys\`) | 消した | 2026-12-21 | フォルダが無いこと |
| 実測の生の記録 134 件 (`$HOME\.clb-google-test\REQ-01\`) | 記録の番号 59 種類が、どれもこの文書の 6 章に書かれていること (番号そのものか、`C20a`〜`C20e` のような範囲) を確かめてから、消した | 2026-12-21 | フォルダが無いこと |

2 回目の実測 (2026-12-21) の後の片付け: 環境を戻して実測した後、同じ日に、同じ形へ片付け直しました。

| もの | したこと | 確かめ |
|---|---|---|
| REQ-01 用のブックの、Chat 用のサービス アカウントへの共有 (閲覧者。2 回目の実測のために足した) | 担当者が外した | そのアカウントでの読み出しが 403 になった |
| Chat: アプリ・テスト用のスペース (作り直したもの) | 担当者がアプリをアンインストールし、スペースを消した | `GET v1/spaces` が空・`findDirectMessage` が 404・投稿が 403 になった |
| Chat アプリの構成 | インタラクティブ機能をオフに戻した | 画面は担当者が見た |
| ブック: REQ-01 用・コピー | 担当者がゴミ箱に入れた (ゴミ箱は空にしていない。Sheets 用のサービス アカウントへの共有は外していない。2 回目の実測で足したタブと保護が入っている) | API では見分けられない (ゴミ箱の中でも読める) |
| 共有ドライブと、そこに作ったブック (2 回目の実測のために作った) | 担当者が、ブックをゴミ箱からも完全に削除して、共有ドライブを消した | ブックの読み出しが 404 になった |
| 鍵 2 つ (作り直したもの) | 担当者がコンソールの鍵の一覧から消した。手元のファイルも消した | 2 つとも、トークンの要求が 400 `invalid_grant` になった (今回は、手元のファイルを消す前に API で確かめた) |
| Sheets 用のサービス アカウント | 担当者が無効にした | 上のトークンの要求の文言が `account not found` |
| 実測の生の記録 238 件・利用者の ID を置いたファイル | この文書の 6 章に反映してから消した | フォルダが無いこと |

2026-12-22 の実測 (6 章の「2026-12-22」) の後の片付け: 戻したのは、Sheets 用のサービス アカウントとその鍵だけです (Chat の側・ブックの共有・組織の設定には触っていません。REQ-01 用のブックは、ゴミ箱に入れたままで使いました)。同じ日に、同じ形へ片付け直しました。

| もの | したこと | 確かめ |
|---|---|---|
| Sheets 用のサービス アカウントの鍵 (この日に作り直したもの) | 担当者がコンソールの鍵の一覧から消した | 担当者の知らせによる (下のとおり、サービス アカウントが無効なので、鍵が消えたことは API では見分けられない) |
| Sheets 用のサービス アカウント | 担当者が無効にした | その鍵でのトークンの要求が 400 `invalid_grant` (`Invalid grant: account not found`) になった (手元のファイルを消す前に確かめた) |
| 手元の鍵のファイル (`$HOME\.clb-google-test\keys\`) | 消した | フォルダが無いこと |
| REQ-01 用のブックに足したタブ (実測のたびに API で足した。合わせて 123 個) | 実測のたびに消した | タブの一覧が 2 回目の実測の後と同じ・キー `codeer.lowcode.row` の目印が 0 個 |
| 実測の生の記録 | 残していない (結果は、応答を見ながら 6 章に書いた) | — |

#### 2026-12-22 に戻したもの (リリースまで片付けない)

上の片付けの後、同じ日に、メンションの通知の通しと Chat の `Live/` のテスト (6 章の「メンションの通知の通し」) のために戻しました。
**担当者の判断で、リリースまで片付けません** (リリースの前に前任者のレビューがあり、1 回で通らない見込みが高いので、直すたびに実物で確かめ直せるようにしておく)。片付けるときは、下の表のものを、上の「片付けた結果」と同じ形に戻します。

| もの | いまの状態 |
|---|---|
| Chat 用のサービス アカウントの鍵 | 作り直した。コンソールの鍵の一覧と、手元 (`$HOME\.clb-google-test\keys\chat.json`) にある |
| Sheets 用のサービス アカウントと鍵 | 有効に戻して、鍵を作り直した。コンソールの鍵の一覧と、手元 (`keys\sheets.json`) にある |
| Chat アプリの構成 | インタラクティブ機能はオン・「スペースとグループの会話に参加する」はオン・公開設定は担当者 (担当者の操作による。Claude Code は画面を見ていない) |
| Chat アプリ | 担当者がインストールしてある (DM が 1 つ。メンションの通知の投稿が 2 つ入っている) |
| テスト用のスペース | 1 つ (メンバーは担当者だけ。アプリを足してある。`Live/` のテストの投稿が 1 つ入っている)。ID は、検証用のスクリプトの `ChatSpace` に書いた |
| Live 用のブック | 連絡のタブ `Notes` を足した (見出しだけ)。タブの ID は `$HOME\.clb-google-test\notes-sheet-id.txt` |
| REQ-01 用・コピーのブック | ゴミ箱の中のまま (サービス アカウントが有効なので、API から読めて書ける) |

- 鍵は、平文のファイルとして PC に残っています (5 章)。Claude Code は開きません。使わない期間が長くなるなら、鍵だけ先に消すことを考えます
- `Live/` のテストは、`Set-GoogleTestEnvironment` で環境変数を入れれば、そのまま流せます (配列数式の表のテストは、接続文字列を手で入れる。5 章)
- 下の「残っているもの」の表のうち、サービス アカウント・Chat アプリの構成・Live 用のブック・REQ-01 用とコピーのブックの行は、上の表が今の状態です

#### 残っているもの (2026-12-21 と、2026-12-22 の 1 回目の片付けの後の状態。検証の前の状態から変わっていたもの)

Google の側:

| もの | いまの状態 | 扱い |
|---|---|---|
| 検証用の Google Cloud のプロジェクト | 残っている | Live テストを流し直せるように残す |
| 有効にした API (Google Sheets API・Google Chat API) | 有効のまま | プロジェクトと一緒に残る |
| Sheets 用のサービス アカウント | 無効・鍵なし | 有効に戻して鍵を作り直せば使える |
| Chat 用のサービス アカウント | 有効・鍵なし | 鍵が無いので、トークンは取れない |
| Chat アプリの構成 (名前・説明・どこにもつながらない受け口の URL) | 残っている。インタラクティブ機能はオフ | 誰にも公開されておらず、利用者は見つけられない |
| Live 用のブック | マイドライブに残っている。Sheets 用のサービス アカウントへの共有 (編集者) も付いたまま | Live テストと Example の期待値が、このブックの行に合わせてある。サービス アカウントが無効なので、いまは API から読めない |
| REQ-01 用のブック・コピーのブック | ゴミ箱の中 (空にしていない。共有も付いたまま。2 回目の実測で足したタブと保護が入っている) | ゴミ箱を空にするまで残る。実測をやり直すなら、戻せる |
| Chat の投稿 | API からは消せない | アプリのアンインストールとスペースの削除で、利用者の画面からは見えない |
| 利用者 B (もとからあるダミーの利用者。検証のために作ったものではない。2 回目の実測で、担当者が操作した) | 元に戻っている (検証の後、担当者がパスワードをリセットした) | することは無い (消さない) |
| 担当者のアカウントの特権管理者の権限 | 付いたまま | リリースの後に返す (下の「管理者の権限」) |

担当者の PC:

| もの | いまの状態 |
|---|---|
| 検証用のスクリプト (`$HOME\.clb-google-test\GoogleTest.ps1`) | 残っている。Live 用のブックの ID などの設定が入っている (鍵は入っていない) |
| 鍵のファイル・実測の生の記録・利用者の ID を置いたファイル | 消した |

消して、元に戻っているもの: 鍵 4 つ (1 回目と 2 回目に 2 つずつ作った)・テスト用のスペース 3 つ・アプリとの DM・共有ドライブとそこに作ったブック・REQ-01 用のブックに足した閲覧者の共有。
組織の設定 (管理コンソール・Google Cloud の組織のポリシー) は、検証のために変えていない (担当者の覚えでは、検証の前にも何も変えていない。7 章の記録も「見ただけ」)。戻す設定は無い。

#### 管理者の権限 (使った場面のまとめ。2026-12-21)

担当者は、検証のために特権管理者の権限をもらった (2026-12-17。聞いているのは「特権管理者を付けた」ことだけで、ほかの役割が付いたかは分かっていない)。
**記録の上では、特権管理者でなければできなかった操作は 1 つも無い。** 権限を使ったのは、設定を見る操作と、利用者 B の用意。

| 場面 | したこと | 足りる見込みの役割 (公開資料の読み。確かめていない) |
|---|---|---|
| 管理コンソールで、ドライブの組織の外との共有の設定を見た | 見ただけ (オンだった) | サービスの設定を見られる役割 (サービスの管理者か、閲覧だけのカスタムの役割) |
| 管理コンソールで、利用者による Chat アプリの追加の設定を見た | 見ただけ (オンだった) | 同上 |
| 管理コンソールの利用者のページで、利用者の ID を見た | 英数字の ID で、Chat の `users/` には使えなかった (要らなかった操作) | 利用者の情報を見られる役割 |
| 利用者 B (もとからあるダミーの利用者) の用意・パスワードのリセット | 担当者が行った | ユーザー管理の管理者 |

- **権限があってもできなかったこと**: 利用者の ID の照合 (REQ-01 の 48)。Directory API を試す画面 (APIs Explorer) が組織でブロックされていた
- **権限に頼っていたかが分からないこと** (通ったが、ふつうの利用者の状態では試していない。プロジェクトを作ることは、2026-12-22 にロールを見て、頼っていない見込みになった。下の「特権管理者の権限を返した後」): 鍵の作成を止める組織のポリシーを見る・サービス アカウントの鍵を作る・共有ドライブを作る / 消す・Chat アプリを構成する / 入れる。
  一般には、組織が止めていなければ、ふつうの利用者とプロジェクトのオーナーの操作でできる。権限を返した後に同じ操作が通るかを見れば、確かめられる
- 管理者の役割の種類 (公開資料の読み): Google Workspace の管理者は 1 種類でなく、役割ごとにできることが分かれている (特権管理者・ユーザー管理の管理者・ヘルプデスクの管理者・サービスの管理者・グループの管理者など。権限を選んだカスタムの役割も作れる)。
  付いている役割は、管理コンソールの「アカウント > 管理者ロール」で見られる。
  Google Cloud の側 (プロジェクト・サービス アカウント・組織のポリシー) の権限は、これとは別の仕組み (IAM)。プロジェクトを作った担当者はそのプロジェクトのオーナーで、鍵の作成や Chat アプリの構成は、こちらの権限で通る
- **次に同じ検証をする人へ**: 特権管理者は要らない見込み。設定を見るための役割と、テスト用の利用者を用意してもらうことで足りる (上の「分からないこと」が残るので、見込み)

#### 特権管理者の権限を返した後 (2026-12-22)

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
- 案 (決めていない): 担当者の異動に備えて、プロジェクトのオーナーと Live 用のブックの編集者を、もう 1 人足しておく (オーナーの人数は見ていない。ブックは担当者のマイドライブにある)

#### 全部を元に戻すとき (プロジェクトも残さない場合)

いまは行いません (プロジェクトは残すつもり)。**プロジェクトとブックを消すだけでは、全部は元に戻りません。** 次の順に片付けます。

1. **Chat**: 担当者がアプリをアンインストールし、テスト用のスペースを消す。プロジェクトを消した後にアプリと DM がどう見えるかは確かめていないので、プロジェクトより先に行う
2. **ブック 3 つ** (Live 用・REQ-01 用・コピー): ゴミ箱からも完全に削除する (ゴミ箱の中のブックは、API から読めて書ける)。サービス アカウントへの共有も、ブックと一緒に無くなる
3. **プロジェクト**: 消す (シャットダウンする)。サービス アカウント 2 つと鍵・API の有効化・Chat アプリの構成も一緒に無くなる。すぐに使えなくなり、30 日の間は元に戻せて、その後に完全に消える。同じプロジェクトの ID は、もう使えない (公開資料の読み)
4. **担当者の PC**: `$HOME\.clb-google-test\` をフォルダごと消す (鍵のファイル 2 つ・検証用のスクリプト・タブの ID のメモ)
5. **特権管理者の権限**: 最後に返す

- することが無いもの: 利用者 B (もとからあるダミーの利用者。パスワードはリセット済み)・組織の設定 (変えていない)・共有ドライブ (消してある)
- プロジェクトを残す場合は、Live 用のブックも残します (`Live/` のテストと Example の期待値が、このブックの行に合わせてあるため)。リリースの後に片付けるのは、上の「2026-12-22 に戻したもの」の表のものと、特権管理者の権限です

まだのこと:

- ゴミ箱に入れたブック 2 つは、ゴミ箱を空にするまで残る (2 回目の片付けで入れ直したのは 2026-12-21)
- **検証のためにもらった特権管理者の権限を返す** (3.2 の表: 2026-12-17 に、担当者のアカウントに付けてもらった。担当者が聞いているのは「特権管理者を付けた」ことだけで、ほかの役割が付いたかは分かっていない)。
  会社の管理者に、外してもらうよう頼む (特権管理者と、検証のために付けたほかの役割があればそれも)。**返すのは、リリースの後** (担当者の判断。2026-12-21。リリースの前に前任者のレビューがあるため、それまで持っておく)。2 回目の実測でも、この権限が要る操作は無かった (ID の照合は、権限があってもできなかった)。返すときに、特権管理者のほかに付いた役割が無いかも確かめる (管理コンソールの「アカウント > 管理者ロール」)。返した後のことは、上の「特権管理者の権限を返した後」

Live テストを流し直すには: Sheets 用のサービス アカウントを有効に戻して鍵を作り直し (3.4)、鍵のファイルを 5 章の場所に置く。Chat は、鍵を作り直したうえで、構成のインタラクティブ機能をオンに戻し (公開設定に利用者 A を入れ直す。スペースを使うなら「スペースとグループの会話に参加する」もオンにし直す)、利用者 A がアプリを入れ直し、テスト用のスペースを作り直して、スクリプトのスペースの ID を書き換える (4 章)。REQ-01 用とコピーのブックはゴミ箱に入れたので、実測をやり直すには、ゴミ箱から戻す (空にしていなければ戻せる。サービス アカウントへの共有は外していない) か、3.5・3.6 から作り直す。
残りの項目ごとに要る準備 (スプレッドシートの側だけなら、スペースと DM は要らない) と、管理者の権限が要るかは [Details/Req01Status.md](Details/Req01Status.md) の「実測をやり直すときに要るもの」。

## 9. 守ること

- **公開リポジトリです。** 会社のドメイン名・ブックの ID・タブの ID・プロジェクトの ID・サービス アカウントのメールアドレス・鍵・トークン・接続文字列・利用者の名前と ID・スペースの ID の実物を、コード・テスト・文書・コミット・ログに入れません (例は作り物)
- 実物の値を置くのは、リポジトリの外 (`$HOME\.clb-google-test\`) だけです
- 業務のデータのあるブック・プロジェクト・スペースを使いません。書き込みは検証用のブックとテスト用のスペースにだけ送ります
- 実物で確かめていないことを「確認済み」と書きません
