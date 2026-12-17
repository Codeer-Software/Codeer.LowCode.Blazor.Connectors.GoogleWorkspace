# 調査の指示書: Google Workspace コネクター REQ-01 への回答と検証キットの作成

作成日　2026-12-16

## 1. 頼むこと

添付の依頼書 `04-GoogleWorkspace-ResearchRequest.md` (Google Sheets API v4 と Google Chat API v1 の挙動についての 73 項目) に、**公開資料だけで**回答してください。
あわせて、こちらが後で実物の Google に送って確かめるための要求の一覧 (検証キット) を作ってください。

あなたは実物の Google に接続しません。**実測は 0 件**で構いません。そのかわり、項目ごとに「資料で決着する」か「実測が要る」かをはっきり分けてください。
実測はこちら (担当者) が、あなたの作った検証キットを使って行います。

成果物は次の 2 つのファイルです (ダウンロードできる形で返してください)。

| ファイル | 内容 |
|---|---|
| `05-GoogleWorkspace-REQ-01.md` | 回答の文書 (3 章の構成) |
| `GoogleWorkspace-REQ-01.http` | 検証キット (5 章の仕様。VS Code の REST Client 用) |

## 2. 渡す資料

| 資料 | 使い方 |
|---|---|
| `04-GoogleWorkspace-ResearchRequest.md` (添付・必須) | 質問の正本。番号 (1〜73)・章 (A〜H)・「回答の形」・「実測用のスプレッドシート」はこれに従う |
| `M365-REQ-01.md` と `M365-REQ-01.http` (添付・あれば) | 別のコネクター (Microsoft 365) で同じ作業をしたときの成果物。**文書の構成と細かさの見本**として使う。中身 (Microsoft Graph の話) は使わない |
| 実装のソース (公開リポジトリ) | `https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace` の main (コミット `b4cc1ea`)。読めたら、コードの前提との食い違いを挙げるのに使う。読めなければこの指示書の 4 章を使う。**読めたか・読めなかったかを回答の冒頭に書く** |

背景 (依頼書の冒頭にもあります): Elaphos (ローコード開発フレームワーク。文中の CLB) のモジュールを Google スプレッドシートのタブに結び付けるコネクターと、Google Chat へ通知を送る部品です。
REST API を HttpClient で直接呼び、Google のクライアント SDK は使いません。認証はサービスアカウントだけです。
実物の Google には一度もつないでおらず、自動テストの相手は公開資料の読みで作った偽物のサーバーです。

## 3. 回答の文書 (`05-GoogleWorkspace-REQ-01.md`) の構成

上から順に、次の章を置いてください。

### 3.1 冒頭

1. 題・日付・対象 (Sheets API v4・Chat API v1・サービスアカウント)
2. **実装への反映順** (表)。列は「優先」「いま決められること」「確かめてから有効にすること」。行は、想定と違うと作りが変わるものから順に 4〜6 行。各行に該当する項目の番号を書く
3. **証拠の範囲**: 実測が 0 件であること、応答の全文は公式資料に載っている例だけで自作していないこと、本文で使う言葉の意味 (「公式」= Google の公式資料、「公式例」= 公式資料に載っている要求・応答の例、「報告」= 第三者の観察、「推測」= あなたの推論)
4. **ソースの範囲**: 実装のソースを読めたか。読めたならコミット、読めなかったなら「コードの前提は依頼書と指示書の 4 章による」

### 3.2 項目ごとの回答 (A〜H・1〜73 の全部)

- 見出しは `### 判定｜番号　短い題`。判定は依頼書の 4 つ (**前提どおり / 違う (実際はこう) / 条件による / 確認できず**) のどれか
- 見出しのすぐ下に 1 行: `決着: 資料で決着` か `決着: 実測が要る (キットの要求 D28a〜D28j)` (検証キットの要求の番号を書く)
- 本文: 分かったこと → 根拠 (末尾の参照の番号) → 実装への意味 (コードのどこが変わり得るか)。短く
- 1 つの項目に質問が複数あるとき (例: 28 は操作が 10 種類) は、表にして操作ごとに判定を書く
- 資料に書いていないことは「資料に記載なし」と書く。書いていないことを、ありそうな挙動で埋めない
- 飛ばす項目を作らない。分からなければ「確認できず」と、実測に要る条件 (契約・権限・設定) を書く

### 3.3 コードの前提と食い違う所の一覧 (表)

列は「項目の番号」「コードの前提」「資料で分かったこと」「該当するファイルと箇所 (メソッド名)」「確からしさ (資料に明記 / 資料からの推測)」。
4 章の表と、読めたならソースを使う。**コード・偽物のサーバー・文書の修正案は書かない** (食い違いを挙げるだけ。直すのは実測の後にこちらで行う)。

### 3.4 実測の準備と記録方法

- 環境に要るもの: Google Cloud のプロジェクト・有効にする API・サービスアカウントと鍵・実測用のスプレッドシート (依頼書の `Projects`・`Requests`。サービスアカウントへの共有のしかた)・Chat アプリの設定 (アプリ認証で DM に投稿するだけの最小の構成)。画面の手順は公式資料の今の記載に沿って書き、URL を付ける
- **個人の Google アカウント (無料) で実測できる項目**と、**Google Workspace の組織が要る項目**を、項目の番号で分けた表。Chat API はどちらか・管理者の操作が要るのはどれか
- 実測の順 (読むだけ → 使い捨ての行への書き込み → 目印 (Developer Metadata) と画面の操作 → Chat)。前の結果で次の要求の変数が決まる所を明記する
- 証跡 1 件の書式: 項目の番号・日時・要求 (メソッド・URL・ヘッダー・本文)・応答 (ステータス・ヘッダー・本文)・画面で行った操作・判定。伏せ字の当て方 (スプレッドシートの ID → `<spreadsheet-id>`・利用者 → `users/000000000000000000001`・メール → `example.com`・トークンと鍵は全部伏せる)
- アクセストークンの取り方 (サービスアカウントの鍵から、`gcloud` か OAuth 2.0 Playground などで取って環境変数に入れる手順。鍵をファイルやキットに書かない)

### 3.5 参照資料と原文

番号つきの一覧。1 件ごとに、資料の名前・URL・**該当箇所の原文の短い引用** (英語のままでよい)・閲覧した日。本文からはこの番号で指す。

### 3.6 集計

- 資料で決着した項目の数と番号
- 実測が要る項目の一覧 (番号・何を見れば決着するか・キットの要求の番号)
- 依頼書に無いが実装に効きそうな挙動 (黙って値が変わる・黙って無視される指定など) があれば、ここに足す

## 4. いまのコードが実際に送っている要求 (依頼書を書いた後の姿)

依頼書の A〜D の「コードの前提」は書いた時点のもので、いまのコードは H 章の方向に変わっています。食い違いを挙げるときは、下の表を正とします。
ファイルは `Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/` の下です。

| 用途 | 送る要求 | 応答に置いている前提 | ファイル・メソッド |
|---|---|---|---|
| タブの一覧 | `GET v4/spreadsheets/{id}?fields=sheets.properties(sheetId,title,sheetType,gridProperties(rowCount))` | `sheetId` が応答に無ければ 0 として扱う | `GoogleSheetsConnection.cs`・`GetSheetsAsync` |
| 行の読み出し | `GET v4/spreadsheets/{id}?ranges='タイトル'!{見出しの行}:{rowCount}&fields=sheets(properties(sheetId,title),data(startRow,startColumn,rowData(values(effectiveValue))))` | `startRow`・`startColumn` は無ければ 0。`startRow` が見出しの行 - 1 でなければ例外。行の末尾の空のセルは省かれる (補う)。全部が空の行は飛ばす。`stringValue` が `""` のセルは空と同じ | 同・`ReadGridAsync`・`ReadTableAsync` |
| 型の推定 | 同じ要求で `rowData(values(effectiveValue,effectiveFormat/numberFormat/type,userEnteredValue/formulaValue))` | `numberFormat.type` が `DATE` → 日付、`DATE_TIME` → 日時、ほかの数値 → 数値。`formulaValue` があれば数式の列 (読み取り専用) | 同・`InferColumnsAsync` |
| セルのエラー | (読み出しの応答) | `effectiveValue.errorValue.type` は `NULL_VALUE`・`DIVIDE_BY_ZERO`・`VALUE`・`REF`・`NAME`・`NUM`・`N_A`・`LOADING` (ほかは `#ERROR!` として扱う)。文字として入れた `#N/A` は `stringValue` で返る | `SheetsValues.cs`・`ErrorText`・`FromCell` |
| 日付・日時 | (読み出しの応答) | `numberValue` のシリアル値。1899-12-30 が 0。壁時計の時刻 (ブックのタイムゾーンで換算しない) | `SheetsValues.cs`・`SerialEpoch` |
| 追加 | `POST v4/spreadsheets/{id}/values/{範囲}:append?valueInputOption=RAW&insertDataOption=INSERT_ROWS`。**範囲は見出しの行のセル** (`'タイトル'!A1:F1` の形。依頼書の `A:<最後の列>` ではない)。本文は `{range, majorDimension: "ROWS", values: [[…]]}`。日付はシリアル値の数値、数式の列は空 | 表の最後の行の下に 1 行入る。`updates.updatedRows` が 1 (違えば結果不明)。途中に入らない・既存の値を上書きしない | `GoogleSheetsConnection.cs`・`AppendAsync` |
| 目印を付ける | `POST v4/spreadsheets/{id}:batchUpdate` に `createDeveloperMetadata` (`metadataKey: "codeer.lowcode.row"`・`metadataValue`: GUID・`location.dimensionRange: {sheetId, dimension: "ROWS", startIndex, endIndex}`・`visibility: "PROJECT"`)。`metadataId` は指定しない | `replies[0].createDeveloperMetadata.developerMetadata.metadataId` が数値で返る。以後は**この `metadataId` で指す** (依頼書 H の「key + value で指す」ではない) | 同・`CreateRowAnchorAsync` |
| 目印の行を読む | `POST …/values:batchGetByDataFilter` に `{dataFilters: [{developerMetadataLookup: {metadataId}}], majorDimension: "ROWS", valueRenderOption: "FORMULA"}` | `valueRanges[].valueRange.range` が A1 記法 (`'タイトル'!A5:Z5` か `'タイトル'!5:5`) で、**そこから行番号を取る**。合う行が無ければ `valueRanges` が無いか空。数式のセルは `=` で始まる文字で返る | 同・`ReadAnchoredRowAsync`・`FirstRowOf` |
| 目印の行に書く | `POST …/values:batchUpdateByDataFilter` に `{valueInputOption: "RAW", data: [{dataFilter: {developerMetadataLookup: {metadataId}}, majorDimension: "ROWS", values: [[A 列からの 1 行。書かない列は null]]}]}` | **`null` のセルは書かれない** (既存の値・数式が残る)。目印の行が無くなっていたらエラーにならず `totalUpdatedCells` が 0 か無い | 同・`UpdateAnchoredRowAsync` |
| 目印を外す | `batchUpdate` に `deleteDeveloperMetadata: {dataFilter: {developerMetadataLookup: {metadataId}}}` | 合う目印が無くても失敗の扱いは同じ (失敗は無視している) | 同・`DeleteRowAnchorAsync` |
| 行を消す | `batchUpdate` に `deleteDimension: {range: {sheetId, dimension: "ROWS", startIndex, endIndex}}` → `GET v4/spreadsheets/{id}/developerMetadata/{metadataId}` | **行を消すと、その行の目印も消える** (後の GET が 404)。GET が成功したら「別の行を消した」と判断する | `GoogleSheetsConnector.cs`・`DeleteAsync`、`GoogleSheetsConnection.cs`・`DeleteRowAsync`・`RowAnchorExistsAsync` |
| 目印の動き | (前提) | **目印は行と一緒に動く** (上への行の挿入・並べ替え・上の行の削除の後も同じ行を指す) | `GoogleSheetsConnector.cs`・`UpdateAsync`・`DeleteAsync` |
| トークン | `POST https://oauth2.googleapis.com/token` (フォーム: `grant_type=urn:ietf:params:oauth:grant-type:jwt-bearer`・`assertion`)。JWT は RS256、`iss`・`scope`・`aud` (トークンの URL)・`iat`・`exp` (1 時間後)。ヘッダーに `kid` は付けない | `access_token`・`expires_in`。スコープは `spreadsheets.readonly` (読むだけの設定)・`spreadsheets`・`chat.bot` | `GoogleServiceAccount.cs`・`CreateAssertion`、`GoogleClient.cs`・`RequestTokenAsync` |
| 読むだけの設定で使う要求 | グリッドの `spreadsheets.get`・`values:batchGetByDataFilter`・`GET developerMetadata/{id}` | どれも `spreadsheets.readonly` で通る (このうち後の 2 つは書き込みの途中でしか送らないが、スコープの要件は知りたい) | `GoogleClient.cs` |
| エラーとやり直し | (全部の要求) | 本文は `{error: {code, message, status}}`。401 は 1 回だけトークンを取り直す。読み出しは 429・500・502・503・504 をやり直す (`Retry-After` があれば従う)。書き込みは 429 だけやり直し、5xx・3xx は結果不明。リダイレクトには従わない | `GoogleClient.cs`・`SendAsync` |
| Chat の DM を引く | `GET v1/spaces:findDirectMessage?name=users/{数字}` | DM が無ければ 404。応答の `name` が `spaces/…` | `GoogleChatNotifier.cs`・`FindDirectMessageAsync` |
| Chat の投稿 | `POST v1/spaces/{id}/messages?requestId={UUID}&messageId=client-…` に `{"text": "題\n<https://…|リンク>"}`。`messageId` は `client-` で始まる英小文字・数字・ハイフンの 63 文字まで | 同じ `requestId` の 2 回目は前の投稿が返る。同じ `messageId` の 2 回目は 409。本文は 32,000 バイトまで | 同・`SendAsync`、`GoogleChatNotification.cs` |
| Chat の確かめ | 応答なし・5xx・409 のとき `GET v1/spaces/{id}/messages/client-…` | アプリ認証で、自分の投稿を `client-…` の ID で読める。あれば送信済み | `GoogleChatNotifier.cs`・`ConfirmAsync` |

## 5. 検証キット (`GoogleWorkspace-REQ-01.http`) の仕様

- VS Code の REST Client の書式。要求 1 つごとに `### 番号 題` で区切り、**1 つずつ手で送る**前提にする (連続実行を想定しない)
- 要求の番号は「章の文字 + 依頼書の番号 + 枝番」(`A02a`・`D28c`・`H71b`)。回答の文書の「決着」の行から同じ番号で指す
- 先頭に変数を置く: スプレッドシートの ID・`Projects` と `Requests` の `sheetId`・タブのタイトル・使い捨ての行のキー・目印の `metadataId`・Chat のスペース・利用者の ID・`requestId`・`messageId`。値は `REPLACE-…` の形の置き場にする
- トークンは環境変数から読む (`{{$processEnv CLB_GOOGLE_SHEETS_TOKEN}}`・`CLB_GOOGLE_SHEETS_READONLY_TOKEN`・`CLB_GOOGLE_CHAT_TOKEN`)。**ファイルにトークン・鍵・実物の ID を書かない**
- 4 章の表の要求は、コードが送るのと同じ形 (同じ `fields`・同じ本文) で必ず入れる。そのうえで、比べる相手の要求 (例: `values.get` とグリッド・`RAW` と `USER_ENTERED`・`null` と `""`) を枝番で足す
- **行を変える要求は使い捨ての行だけを相手にする。** 使い捨ての行はキー (A 列) が `clb-live-` で始まる行で、キットの中で足し、最後に消す。依頼書の `Projects` の元の行を書き換える・消す要求は入れない (元の行は読むだけ)
- **目印 (Developer Metadata) の実測 (28・34・69 など)** は、「送る要求 → 画面で行う操作 → 送る要求」の順が分かるように、コメントで手順を書く。例: `D28a 使い捨ての行を 3 行足す` → `D28b 2 行目に目印を付ける` → `# 画面で: 目印の行の上に 1 行挿入する` → `D28c developerMetadata:search で位置を読む (期待: 行番号が 1 増える)`。操作 1 種類ごとに、目印を付け直す所から始める
- 各要求の上に、コメントで「何を見るか」(応答のどの項目・どの値なら前提どおりか) を 1〜2 行で書く
- 失敗を見る要求 (存在しない ID・共有していないブック・読むだけのトークンでの書き込み・同じ `messageId` の 2 回目) も入れる
- Chat の投稿は検証用のスペースと検証用の利用者だけに送る (本文は `REQ-01 検証` で始める)
- 上限・負荷の実測 (17・25・33・54・64) は、手で送れる範囲の要求と、繰り返すときの手順のコメントだけにする (大量に送るスクリプトは作らない)
- 文字コードは UTF-8、改行は CRLF

## 6. 特に深く調べる項目

想定と違うと実装の作りが変わります。ここは資料の該当箇所を必ず原文で引用し、資料に書いていなければ「記載なし」と書いたうえで、実測の手順を細かく書いてください。

| 項目 | 知りたいこと | コードが置いている前提 |
|---|---|---|
| H 61〜65 | グリッド (`spreadsheets.get` + `ranges` + `fields`) の応答の形。0 の値の省略 (`startRow`・`startColumn`・`sheetId`)、空の行・空のセルの表し方、`errorValue.type` の一覧、読むだけのスコープで通るか、大きさの上限 | 4 章の「行の読み出し」「セルのエラー」 |
| H 66〜73 | 書くときだけ付ける目印。`createDeveloperMetadata` の応答、行 1 つの `dimensionRange`、`batchGetByDataFilter` の `range` の形、行を消すと目印が消えるか、`PROJECT` の見え方、まとめて 1 つの `batchUpdate` にできるか (72)、残った目印の掃除 (73) | 4 章の「目印…」の 5 行 |
| D 28 | 目印が行と一緒に動くか (操作の種類ごと)。`DeveloperMetadataLocation` と `DeveloperMetadataLocationType` の資料の記載 (行・列に付けた目印が挿入・削除・移動でどうなるか) | 一緒に動く・行を消すと消える |
| D 29・H 71 | `batchUpdateByDataFilter` の `values` の `null` は「飛ばす」か。`ValueRange.values` の資料の記載 (null と空文字の違い) を原文で | `null` は書かれない |
| D 30 | 目印に合う行が 0 のとき・2 つ以上のときの `batchUpdateByDataFilter` | 0 のときはエラーにならず更新 0 |
| D 32・H 72 | 行番号を使わずに行を消す方法があるか。`deleteDimension`・`deleteRange` が受け取る範囲の型、`DataFilter` を受け取る要求の一覧 | 無い (行番号でしか消せない) |
| C 20 | `append` が入る位置 (「表」の見つけ方)。範囲に見出しの行のセルを渡したとき。途中の空行・離れた下の注記・見出しのない列に値があるとき | 表の最後の行の下・上書きなし |
| F 49・50 | `requestId` を同じにした 2 回目の応答、`messageId` を同じにした 2 回目の応答 (ステータスと `error.status`)、`messageId` の文字と長さの規則、`client-…` の ID での GET | 4 章の「Chat の投稿」「Chat の確かめ」 |
| F 46・47・55 | アプリ認証で DM が無いときの応答、アプリの側から DM を作れるか、対話の受け口なしの Chat アプリを設定できるか | DM が無ければ 404・作れない |

## 7. 守ること

- **資料の読みと実測を混ぜない。** 今回は全部が資料の読みなので、「確認済み」「実測」と書かない。応答の全文を自作しない (公式資料に載っている例は「公式例」として引用してよい)
- 根拠は Google の公式資料を優先する: `developers.google.com/workspace/sheets`・`developers.google.com/workspace/chat`・`developers.google.com/identity`・`cloud.google.com` の資料・REST リファレンス・Discovery ドキュメント・Google Issue Tracker・Workspace 管理者ヘルプ。Stack Overflow などは「報告」と明記し、それだけで「前提どおり」「違う」と判定しない
- **Apps Script・Google のクライアント SDK・Excel の挙動からの類推を根拠にしない。** REST API (Sheets v4・Chat v1) でどうなるかだけを書く
- 資料の版が新旧で違うときは、新しい方を採り、違いを書く。URL は今開けるものを書く
- 実物の ID・鍵・メールアドレス・利用者名・ホスト名を書かない (例は作り物: `<spreadsheet-id>`・`users/000000000000000000001`・`example.com`)
- 文書は日本語 (引用する原文は英語のまま)。UTF-8・CRLF
- コード・偽物のサーバー・既存の文書の修正案、テスト環境の手順書は作らない (頼んでいません)

## 8. 進め方 (1 回で最後まで)

- **途中でこちらに質問を返さないでください。** 分からない所・読みが割れる所は、採った仮定を書いたうえで最後まで作ってください
- こちらへの確認・質問は、報告の末尾の 1 か所にまとめてください (次の依頼でまとめて答えます)
- 2 つのファイルは 1 回の返答で、省略なしの全文で返してください (「以下同様」「続きは次で」にしない)

## 9. 最後に返す報告

2 つのファイルとあわせて、次を本文で返してください。

1. 資料で決着した項目の数
2. 実測が要る項目の一覧 (番号)
3. コードの前提と食い違いそうな所の一覧 (番号・一言)
4. 実装のソースを読めたか
5. 調べきれなかった所と、その理由
6. 採った仮定と、こちらへの質問 (あれば。ここにまとめる)
