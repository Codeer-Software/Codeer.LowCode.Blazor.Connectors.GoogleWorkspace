# 追加調査の依頼 (REQ-01): Google Sheets API v4 と Google Chat API v1 の実際の挙動

依頼日　2026-12-14　／　依頼元　Codeer.LowCode.Blazor.Connectors.GoogleWorkspace の実装担当

## 背景

Elaphos (ローコード開発フレームワーク。以下 CLB) のモジュールを Google スプレッドシートのタブに結び付けるコネクターと、
Google Chat へ通知を送る部品を実装した。どちらも REST API を HttpClient で直接呼び、Google のクライアント SDK は使っていない。
認証はサービスアカウント (自前で署名した JWT をトークンのエンドポイントに送る) だけ。

実物の Google にはまだ一度もつないでおらず、下の項目は `01-GoogleWorkspace-API.md` と公開資料の読みから置いた前提のまま実装してある
(自動テストの相手は、資料の読みで作った偽物のサーバー)。前提が違えばコードを直すので、**実際の要求と応答で**確かめたい。

いまの作りの要点:

- タブ 1 つ = 表 1 つ。タブは `sheetId` (整数) で選び、今のタイトルを引いて A1 記法にする。見出し行のセルが列名
- 読み出しはタブの値を全部読み、絞り込み・並び・ページ・集計はメモリで行う (Sheets に絞り込みは任せない)
- 書き込みは、追加 = `values:append`、更新 = 行を特定して書く列だけ `values:batchUpdate`、削除 = `spreadsheets:batchUpdate` の `deleteDimension`。
  行の特定を行番号に頼らない形 (行に Developer Metadata を付ける) に変えているところ
- Chat は、アプリとしての本人宛ての DM (`spaces:findDirectMessage` → `spaces.messages.create`) と、許可したスペースへの投稿

A〜D は Sheets、E は認証、F は Chat、G は上限とエラー、H は実装の後で変わった前提 (Sheets)。

## 回答の形

- 項目ごとに「前提どおり / 違う (実際はこう) / 条件による / 確認できず」のどれかを先頭に書く。番号はこの依頼書と同じにする
- 根拠は、公式資料なら URL と該当箇所の引用、実測なら要求 (メソッド・URL・ヘッダー・本文) と応答 (ステータス・ヘッダー・本文) をそのまま
- **実測と資料の読み取りを区別する** (項目ごとに「実測」「資料」と書く)。公式資料と実測が食い違うときは両方を書く
- 推測は推測と書く。Apps Script・Google のクライアント SDK・Excel の挙動からの類推は根拠にしない (REST API v4 / v1 でどうなるかを知りたい)
- スプレッドシートの ID・プロジェクト ID・サービスアカウントのメールアドレス・利用者の名前と ID・スペースの ID・トークン・鍵は伏せる
  (`<spreadsheet-id>`・`users/000000000000000000001`・`example.com` などに置き換える)
- 実測は検証用の Google Cloud プロジェクトと、業務のデータの無いスプレッドシート・Workspace の組織で行う
- 実測できる環境が無い項目は、公式資料・Issue Tracker・Stack Overflow で分かった範囲と、実測に必要な条件 (契約・権限・設定) を書く。
  Sheets は個人の Google アカウントでも実測できるはずなので、Sheets だけでも実測してほしい
- 最後に、ここに無いが実装に効きそうな挙動 (黙って値が変わる・黙って無視される指定など) があれば足す

## 実測用のスプレッドシート

タイムゾーンは (GMT+09:00) 東京、言語と地域は日本にする。タブを 2 つ作る。

**タブ `Projects`** (1 行目は見出し。データは 6 行以上)

| 列 | 見出し | 入れる値 |
|---|---|---|
| A | ProjectId | 文字として入れた `000031`・`000032`・… (書式を「書式なしテキスト」にしてから入れる)。1 行だけ、数値の 34 に表示形式 `000000` を付けたもの |
| B | Title | 日本語・記号 (`'` `"` `=` `+` `&` `#` `%`)・セルの中の改行・前後に空白のある文字 |
| C | Status | 文字。1 行は空のまま、1 行は数式 `=""` |
| D | Amount | 数値 (0・小数・負・15 桁を超える整数)。1 行は通貨の書式、1 行は空 |
| E | DueDate | 日付の書式の日付。1 行は文字として入れた `2026-12-14`。1 行は空 |
| F | ContactAt | 日時の書式の日時 |
| G | WorkTime | 時刻の書式 (`9:30`) と経過時間の書式 (`25:00:00`) |
| H | Active | チェックボックス (オン・オフ) と、文字で入れた `TRUE` |
| I | Calc | 数式 `=D2*2`。1 行はエラーになる数式 (`=1/0`・`=NA()`・`=VLOOKUP("x",A:A,2,FALSE)`)、1 行は文字として入れた `#N/A` (先頭に `'` を付けて入力) |
| J | (見出しなしの列) | 値を 1 つだけ入れる |

さらに、データの途中に全部の列が空の行を 1 行、データの末尾から 3 行空けた下に注記の文字を 1 セル、どこか 1 か所に結合したセルを置く。

**タブ `Requests`** (追記の確かめ用。1 行目は見出し 6 列、データ 2 行)

## A. ブックとタブ (`GET v4/spreadsheets/{id}`)

コードの前提: `fields=spreadsheetId,properties(timeZone),sheets(properties(sheetId,title,gridProperties(rowCount,columnCount)))` で読み、`sheetId` でタブを選ぶ。

1. 上の `fields` の要求は通るか。応答の全文の例
2. 最初のタブの `sheetId` は 0 だが、**応答の JSON から `sheetId` が省かれる**という理解で合っているか (値が 0 の項目は出ないのか)。同じことが `rowCount`・`startRowIndex` などほかの数値の項目でも起きるか
3. タブの名前を変える・タブを消して同じ名前で作り直す・タブを複製する・ブックをコピーする (ファイル > コピーを作成) とき、`sheetId` はそれぞれどうなるか
4. `sheetId` から A1 記法を作るには今のタイトルを引くしか無いか。タイトルを使わずに `sheetId` だけで範囲を指す方法が `values.get` / `values.batchGet` にあるか (`batchGetByDataFilter` の `gridRange` は使えるか・そのときの必要なスコープ)
5. タイトルに `'`・空白・`!`・日本語・絵文字があるときの A1 記法と URL エンコードの実例 (コードは `'` を重ねて全体を `'` で囲み、パスの要素としてエンコードしている)
6. サービスアカウントに共有していないブック・存在しない ID・ゴミ箱に入れたブックへの応答 (ステータスと `error.status`・`error.message`)。403 と 404 のどちらになるか

## B. 値の読み出し (`values.get`・`values.batchGet`・`spreadsheets.get` のグリッド)

コードの前提: `valueRenderOption=UNFORMATTED_VALUE`・`dateTimeRenderOption=SERIAL_NUMBER`・`majorDimension=ROWS` で `'タイトル'` (タブ全体) を読む。
行の末尾の空セルと、末尾の空行は応答から省かれる。空セルは項目が無いか `""`。日付・日時・時刻はシリアル値の数値で返る。

7. タブ全体を範囲にした `values.get` の応答の全文 (上の `Projects`)。行の末尾・途中の空セル、途中の空行、末尾の空行、離れた下の注記のセルがそれぞれどう返るか
8. `UNFORMATTED_VALUE` での型: 数値・文字・チェックボックス・日付・日時・時刻・経過時間・通貨・パーセントの JSON の型と値。チェックボックスは JSON の真偽値か。文字で入れた `TRUE` は
9. 文字として入れた `000031` と、数値 34 に表示形式 `000000` を付けたセルは、`UNFORMATTED_VALUE` と `FORMATTED_VALUE` でそれぞれどう返るか
10. 15 桁を超える整数・小数の桁の多い数値は JSON でどう返るか (指数表記・丸め)
11. 数式 `=""` のセル・空白だけの文字のセル・何も入れていないセルは見分けられるか (どの読み方なら見分けられるか)
12. **エラーのセル**: `UNFORMATTED_VALUE` では `#DIV/0!`・`#N/A`・`#REF!` などの文字で返るという理解で合っているか。文字として入れた `#N/A` と見分ける確実な方法は何か。
    `spreadsheets.get` に `ranges` と `fields=sheets(data(rowData(values(effectiveValue,userEnteredValue,effectiveFormat(numberFormat)))))` を付けた応答の全文 (`effectiveValue.errorValue` の形)
13. 数式かどうかを知る方法: `valueRenderOption=FORMULA` の応答と、グリッドの `userEnteredValue.formulaValue` の応答の実例。配列数式 (`ARRAYFORMULA`) が流し込んだ先のセルはどう見えるか
14. 列の型を推定するために使っている `effectiveFormat.numberFormat.type` の値の一覧 (`NUMBER`・`CURRENCY`・`PERCENT`・`DATE`・`TIME`・`DATE_TIME`・`TEXT`・`SCIENTIFIC`)。
    書式を何も設定していないセルに日付を入力したとき (自動の書式) は `DATE` と返るか。`numberFormat` が無いセルはどんなときか
15. シリアル値: 1899-12-30 を 0 とする数え方で合っているか。日時の小数部の精度 (秒・ミリ秒)。ブックのタイムゾーンを変えるとシリアル値は変わるか (変わらない = 壁時計の時刻、という理解で合っているか)
16. 結合したセルは左上にだけ値があり、ほかは空で返るか。非表示の行・列、フィルターで隠れた行は `values.get` に含まれるか
17. 1 回の応答の大きさ・行数・セル数に上限はあるか。5,000 行 × 20 列を 1 回で読んだときの応答時間と大きさの実測。大きいタブを分けて読むときの推奨の方法
18. 読んでいる途中にほかの人が編集したとき、1 回の `values.get` の応答は一貫した時点の値か (資料に記載があるか)

## C. 追加 (`values:append`)

コードの前提: 範囲は `'タイトル'!A:<最後の列>`、`valueInputOption=RAW`・`insertDataOption=INSERT_ROWS`・`includeValuesInResponse=false` で 1 行を送る。
応答の `updates.updatedRows` が 1 でなければ結果不明として扱う。キーの重複は API が見ないので、送る前にタブを読んで自分で確かめる。

19. 上の要求の応答の全文。`updates.updatedRange`・`updatedRows`・`updatedColumns`・`updatedCells` の値 (値が null の列・空文字の列があるとき `updatedCells` はどう数えるか)
20. **追記される位置**: 「範囲の中の表を探して、その次の行」とされているが、実測用のタブ (途中に空行・下に離れた注記・結合セル・見出しなしの J 列に値) ではどこに入るか。
    途中の空行より上に入ることはあるか。列 A が空で B 以降に値のある行が末尾にあるときは。**表の途中に入る・既存の値を上書きする場合が一切無いと言えるか**
21. `INSERT_ROWS` と `OVERWRITE` の違いを、表の下に別の内容がある場合の実測で。タブの行数 (`rowCount`) を使い切っているとき、行は自動で増えるか
22. `RAW` で送った値の保存のされ方: `"000034"` (文字)・`"=1+1"`・`"2026-12-14"`・`"TRUE"`・JSON の数値・JSON の真偽値・`null`・`""`。
    文字が数値や日付に変わること、先頭の `'` が付くことはあるか。`null` と `""` の違い (既存の値のあるセルに対して・新しい行に対して)
23. 日付の列に日付として保存するには何を送るか: `RAW` でシリアル値の数値を送れば、列の書式 (前の行の書式) を引き継いで日付として見えるか。`USER_ENTERED` で `"2026-12-14"` を送る場合との違いと、`USER_ENTERED` の危険 (`=` で始まる文字が数式になる等)
24. 追加した行は、上の行の書式・データの入力規則・チェックボックスを引き継ぐか
25. 同じ `append` を同時に 2 つ送ったとき、2 行とも別の行に入るか (片方が上書きされないか)。資料の記載と、できれば並列で 20 回ずつ送った実測
26. 応答を受け取れなかったとき (タイムアウト)、書けたかどうかを後から確かめる方法は「読み直して探す」以外にあるか。`append` に重複排除の仕組み (要求の ID など) はあるか

## D. 更新・削除と行の特定 (Developer Metadata)

コードの前提: 行番号は並べ替え・挿入・削除で変わるので、行に Developer Metadata (`location.dimensionRange` = その行) を付け、
`metadataId` か `metadataKey` + `metadataValue` で行を指して書く。Metadata は行と一緒に動く。

27. 行に Developer Metadata を付ける要求 (`spreadsheets:batchUpdate` の `createDeveloperMetadata`) と応答の全文。`metadataId` は自分で決められるか (範囲・一意性)。`visibility` の `DOCUMENT` と `PROJECT` の違い (別の Cloud プロジェクトの認証から見えるか)
28. **Metadata が行に付いて動くか**を実測で: 上に行を挿入・上の行を削除・範囲の並べ替え (データ > 範囲を並べ替え)・フィルターの並べ替え・行の切り取りと貼り付け・行のドラッグでの移動・行のコピーと貼り付け (複製されるか)・
    その行の削除 (Metadata は消えるか)・タブの複製・ブックのコピー。それぞれの後に `developerMetadata:search` した結果
29. `values:batchUpdateByDataFilter` で `dataFilters: [{developerMetadataLookup: {metadataId: …}}]` を指定して 1 行を書く要求と応答の全文。**行の一部の列だけ**を書けるか (行全体が対象になるなら、書かない列は `null` で飛ばせるか・数式のセルは保たれるか)
30. `developerMetadataLookup` に合う行が 0 のとき・2 つ以上のときの `batchUpdateByDataFilter` の応答 (エラーか・黙って 0 件か・全部に書くか)
31. 行の位置を Metadata で引いてから (`developerMetadata:search` / `batchGetByDataFilter`) 行番号で書く 2 段と、`batchUpdateByDataFilter` の 1 段とで、ほかの人の並べ替えが間に挟まる隙間に違いがあるか。
    1 つの `batchUpdateByDataFilter` の中での「行を引く → 書く」は原子的か (資料の記載)
32. **Metadata での行の削除**: `deleteDimension` は `range` (行番号) しか取れないという理解で合っているか。`DataFilter` で行を指して削除する方法 (`deleteRange`・`deleteDimension` + 別の指定など) があるか。
    無ければ「行番号を引いてから削除するまでの間に行が動く」隙間を塞ぐ手はあるか (1 つの `batchUpdate` の中で条件を確かめる要求など)
33. Metadata の数の上限 (ブックごと・タブごと・行ごと) と、5,000 行に 1 つずつ付けたときの `spreadsheets.get`・`values.get` の応答時間への影響。5,000 行に一括で付ける要求の大きさと時間
34. 利用者が画面から Metadata を見る・消す手段はあるか。Apps Script からは。行の Metadata が画面の操作で知らないうちに失われる場合
35. `batchGetByDataFilter`・`batchUpdateByDataFilter`・`developerMetadata:search` に必要なスコープ (`spreadsheets.readonly` で読めるか)
36. Metadata を使わない場合の代わり: キーの列の値で行を指して書く API はあるか (無い、という理解で合っているか)。
    `spreadsheets:batchUpdate` の `findReplace`・`updateCells` などで「キーが一致する行だけ」を 1 つの要求で書ける方法があるか
37. `values:batchUpdate` (A1 の範囲で複数の範囲を書く) は全体が原子的か (途中で失敗したとき一部だけ書かれることがあるか)。`spreadsheets:batchUpdate` は
38. 保護された範囲・保護されたタブへの書き込みの応答 (サービスアカウントが編集者のとき・保護の編集を許されていないとき)。データの入力規則に合わない値 (`RAW`) は断られるか
39. 楽観ロックに使える版はあるか: ブックや行の版・更新日時を API で読めるか (Drive API の `version`・`modifiedTime`・`headRevisionId` はスプレッドシートで使えるか・書き込みの条件 (`If-Match` など) に使えるか)

## E. 認証 (サービスアカウント)

コードの前提: `iss` = サービスアカウントのメールアドレス、`scope` = スコープ (空白区切り)、`aud` = `https://oauth2.googleapis.com/token`、`iat`・`exp` (1 時間後) を持つ JWT を RS256 で署名し、
`POST https://oauth2.googleapis.com/token` に `grant_type=urn:ietf:params:oauth:grant-type:jwt-bearer`・`assertion=<JWT>` をフォームで送る。応答の `access_token`・`expires_in` を使い、期限の少し前まで持ち回る。

40. 上の要求と応答の全文 (トークンと署名は伏せる)。JWT のヘッダーに `kid` (鍵の ID) は要るか。`exp` の上限。時計のずれの許容
41. 失敗の応答の形: 鍵が違う・メールアドレスが違う・無効にしたサービスアカウント・消した鍵・スコープの綴りが違う・`exp` が長すぎる。それぞれのステータスと `error`・`error_description`
42. 期限の切れたトークン・取り消されたトークンで API を呼んだときの応答 (401 と `error.status`)。`WWW-Authenticate` ヘッダーの中身
43. トークンのエンドポイントを使わず、自前の JWT をそのまま `Authorization: Bearer` に使う方法 (self-signed JWT) は Sheets API・Chat API で使えるか。使うときの `aud`
44. Sheets API が無効なプロジェクト・課金やクォータの問題・組織のポリシーでの拒否は、それぞれどんな応答か (403 の `error.status` と `error.details[].reason`)。コードはこれらを区別して利用者に伝えたい
45. サービスアカウントへのブックの共有: 組織の外への共有を禁じている組織で、別のプロジェクトのサービスアカウントに共有できるか。共有ドライブに置いたブックの場合

## F. Google Chat (`chat.bot`)

コードの前提: サービスアカウント (Chat アプリと同じ Cloud プロジェクト) + スコープ `https://www.googleapis.com/auth/chat.bot`。
宛先は `users/{数字}` だけを受け付け、`GET v1/spaces:findDirectMessage?name=users/{数字}` で DM の `spaces/{id}` を引いてから `POST v1/spaces/{id}/messages?requestId=<UUID>&messageId=client-<…>` に `{"text": "..."}` を送る。

46. `findDirectMessage` の要求と応答の全文 (アプリ認証)。**利用者がアプリとの DM を開いていないとき**の応答 (404 か・`error.status`)。利用者が存在しない・別の組織の利用者・アプリを削除 (ブロック) した利用者のとき
47. アプリ認証で、アプリの側から DM を新しく作れるか (`spaces.setup`・`spaces.create` はアプリ認証で使えるか・管理者の承認が要るか)。作れないなら、利用者に DM を開いてもらう以外の方法はあるか
48. `users/{数字}` の数字は何の ID か (Directory API の `users.id`・People API の ID・OIDC の `sub` と同じ値か)。`users/{メールアドレス}` はアプリ認証で使えるか (`findDirectMessage`・本文のメンション `<users/…>`)。資料の該当箇所と実測
49. メッセージの作成の要求と応答の全文。`requestId` を同じにして 2 回送ったとき (同じ本文・違う本文)、2 回目の応答はどうなるか (同じメッセージが返るか・エラーか)。`requestId` が効く期間
50. `messageId` (`client-…`) を同じにして 2 回送ったとき (`requestId` は別)、2 回目の応答 (409 か・`error.status`)。`messageId` に使える文字・長さの上限の実測。その ID で `GET v1/spaces/{space}/messages/client-…` できるか (アプリ認証で・自分の投稿を)
51. 本文の書式: リンク `<https://example.com/x|記録を開く>` は表示どおりになるか。URL に `|`・`>`・空白・日本語・クエリがあるとき。`text` の上限 (32,000 バイトは本文だけか・要求の全体か) と、超えたときの応答
52. スペースへの投稿: アプリが参加していないスペース・存在しないスペース・アプリが外されたスペースへの応答。本文の `<users/{数字}>` のメンションは、その利用者がスペースのメンバーでないときどうなるか。`<users/all>` はアプリ認証で通るか
53. 通知の届き方: アプリの DM の投稿は、利用者の端末に通知として出るか (利用者が通知を切っている・スペースをミュートしているときは)。投稿が成功したことと通知が出たことを API で見分けられるか
54. 上限: アプリごと・スペースごとの書き込みの上限の今の値と、超えたときの応答 (429 の本文・`Retry-After` ヘッダーの有無)
55. Chat アプリの設定で要るもの: アプリ認証で DM に投稿するだけのアプリでも、対話の受け口 (HTTP のエンドポイント / Apps Script) の設定は必須か。受け口なしで公開・追加できるか。組織の管理者の許可が要る操作

## G. 上限とエラーの形 (共通)

56. Sheets API のエラーの本文の形の実例: 400 (範囲の誤り・存在しないタブ)・403・404・429・500・503。`error.code`・`error.status`・`error.message`・`error.details` のどれが安定して使えるか。メッセージにスプレッドシートの ID や範囲が含まれるか (コードは利用者に見せる文言から ID を外したい)
57. 429 の応答に `Retry-After` は付くか。クォータ超過の `error.status` と `error.details[].reason` (`RATE_LIMIT_EXCEEDED` など)。「1 分あたりの読み出し」と「利用者あたり」の区別は応答から分かるか。サービスアカウントでの「利用者あたり」は誰の枠か
58. 書き込みの要求が 500・503・タイムアウト (180 秒) で終わったとき、実際には書けていることがあるか (資料の記載・既知の報告)
59. リダイレクト (3xx) を返すことがあるか。`sheets.googleapis.com`・`chat.googleapis.com`・`oauth2.googleapis.com` 以外のホストへ要求が向くことがあるか (次ページの URL など)
60. 読み出しのページ: `values.get` にページは無いという理解で合っているか。Chat の一覧 (`pageToken`) で、空のページに `nextPageToken` が付くことがあるか

## H. 実装の後で変わった前提 (追加の質問)

この依頼書を書いた後に、実装の作りが 2 点変わった。B と D の質問はそのまま答えてほしいが、次の質問を足す。

**読み出しはグリッドで読むことにした。** `values.get` ではなく、`spreadsheets.get` に `ranges` と
`fields=sheets(data(startRow,startColumn,rowData(values(effectiveValue,userEnteredValue,effectiveFormat(numberFormat)))))` を付けて読み、
`effectiveValue` (`numberValue`・`stringValue`・`boolValue`・`errorValue`) から値を取る。エラーのセルと、文字として入れた `#N/A` を見分けるため。

61. 上の要求の応答の全文 (実測用の `Projects`)。`startRow`・`startColumn` は 0 のとき省かれるか。全部が空の行は `{}` で返るか (`values` が無いか)。行の末尾の空のセル・タブの末尾の空の行は省かれるか。途中の空のセルは `{}` か
62. `effectiveValue.errorValue.type` が取りうる値の一覧と、画面に出るエラーの文字 (`#DIV/0!`・`#N/A`・`#REF!`・`#VALUE!`・`#NAME?`・`#NUM!`・`#ERROR!`・読み込み中) との対応。`errorValue.message` の中身
63. 日付・日時・時刻・チェックボックス・通貨のセルの `effectiveValue` はそれぞれどの項目に入るか (日付は `numberValue` のシリアル値か)。数式 `=""` のセルは `stringValue: ""` で返るか
64. 5,000 行 × 20 列のタブをグリッドで読むときの応答の大きさと時間を、同じ範囲の `values.get` と比べた実測。グリッドの読み出しに行数・セル数・応答の大きさの上限はあるか。大きいときに分けて読む方法 (`ranges` を行で分ける)
65. グリッドの読み出しは `spreadsheets.readonly` で通るか

**行の目印は、書くときだけ付けて外すことにした。** D の前提 (行ごとに目印を付けたままにして `metadataId` で指す) ではなく、
更新のたびに ①キーで行を見つける ②その行に `metadataKey` + `metadataValue` (その場で作った GUID) の Developer Metadata を付ける (`createDeveloperMetadata`・`location.dimensionRange`)
③`values:batchUpdateByDataFilter` で目印の行に書く ④目印を外す (`deleteDeveloperMetadata`)、の順に送る。削除は ②の後に目印の行の位置を読み、`deleteDimension` で消してから、目印が残っていないかを見る。
このため 33 (5,000 行に付けたときの影響) は優先度を下げてよい。

66. `createDeveloperMetadata` の応答の全文 (`replies[].createDeveloperMetadata.developerMetadata` に `metadataId` と `location` が入るか)。行 1 つを指す `dimensionRange` の書き方 (`dimension: ROWS`・`startIndex`・`endIndex`) と、2 行以上を指したときの応答
67. `deleteDeveloperMetadata` に `dataFilter` (`developerMetadataLookup` の `metadataKey` + `metadataValue`) を指定したとき、合う目印が無ければどう応答するか (エラーか・空の `replies` か)。合った目印の数は応答から分かるか
68. `values:batchGetByDataFilter` で目印の行を読んだとき、`valueRanges[].valueRange.range` はどんな形で返るか (`'タイトル'!A5:Z5` のように行番号が分かる形か・列の範囲は行全体か値のある所までか)。行番号を確実に知る方法は `developerMetadata:search` の `location.dimensionRange` の方がよいか
69. 目印の付いた行を消すと目印も消えるか。消えた目印を `GET v4/spreadsheets/{id}/developerMetadata/{metadataId}` で読むと 404 か。目印の付いた行を別の行に上書きの貼り付けをしたときは
70. `visibility: PROJECT` の目印は、付けたのと同じサービスアカウントから検索・削除できるか。同じ Cloud プロジェクトの別のサービスアカウントからは。`DOCUMENT` との使い分けの推奨
71. `values:batchUpdateByDataFilter` で行の**一部の列だけ**を書くとき、書かない列を `null` にすれば飛ばせるか (29 と同じ点。実装はこれを前提にしている)。飛ばした列の数式・書式は保たれるか。行の途中の列から書き始める指定はできるか
72. 目印を付ける・書く・外すを 1 つの `spreadsheets:batchUpdate` にまとめられるか (値を書く要求 `updateCells` を `DataFilter` で指せるか)。まとめられれば隙間が無くなるので、できるなら要求の実例
73. 処理が途中で止まって目印が残ったとき (④を送れなかった)、残った目印を後から探して消す方法 (`developerMetadata:search` を `metadataKey` だけで)。残った目印が利用者の操作やブックの動作に与える影響
