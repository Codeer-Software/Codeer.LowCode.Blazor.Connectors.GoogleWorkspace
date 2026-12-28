# Google Workspace のモック (`Source/GoogleWorkspace.Mock`)

Google のトークンの口・Sheets API v4・Chat API v1 の、テストと手元の確かめ用の偽物です。パッケージにはしません。
テスト (`.Test` の `Harness/MockHarness`) は同じものをプロセスの中 (TestServer) で立てます。

> モックの応答の形・エラーは、Google の公開資料を読んで作りました。そのうち Sheets API の下の「実物に合わせた所」は、実物で見た形 (`Docs/Details/TestResults.md`) に合わせてあります。
> Chat API は、下の「実物に合わせた所」の Chat の所だけを実物に合わせてあります。エラーの応答 (400 / 401 / 403 / 404) とトークンの口は、実物の応答を見ましたが (`Docs/Details/TestResults.md` の順 11)、モックは、保護の 400 と割り当ての 429 のほかは、それに合わせて直していません。実物と同じ所 (トークンの応答・別の鍵の署名・存在しないブック・範囲の誤りと無いタブ・壊れたトークン・読むだけのトークンでの書き込みと目印の読み出し) は `MockShapeTest` が見張り、分かっている違いは、下の「実物との違い」に書いてあります。実物で違いが見つかったら、コード・モック・文書を揃えて直し、実測した形を `.Test` の `MockShapeTest` に足してください。

## 動かす

```bash
dotnet run --project Source/GoogleWorkspace.Mock
# 別のポート・別のデータ
dotnet run --project Source/GoogleWorkspace.Mock -- --urls http://localhost:5092 --data C:\work\my-data.json
```

接続文字列には次を足します (`AllowWrite=true` にすれば書き込みも試せます)。

```
Provider=GoogleSheets;SpreadsheetId=mock-spreadsheet-0001;Sheets=Projects:101:ProjectId,Requests:102:OperationId;ServiceAccountEmail=dev@mock-project.iam.gserviceaccount.com;PrivateKey=<形の正しい RSA の PEM>;ApiUrl=http://localhost:5091/;TokenUrl=http://localhost:5091/token
```

- 単独で動かしたときは、鍵の署名を確かめません (形の正しい RSA の鍵なら何でも通ります)。テストは鍵を登録して署名まで確かめます (`MockGoogleWorkspace.ServiceAccountKeys`)
- データはプロセスの中だけにあり、止めると初期データに戻ります

## 初期データ (`mock-data.json`)

すべて架空のサンプル台帳です (`Docs/03-GoogleWorkspace-Test.md` の 3 章)。

| タブ | ID | 見出し | 行 |
|---|---|---|---|
| Projects | 101 | ProjectId・Name・Owner・Status・Amount・DueDate | 000031 (15000) / 000032 (0) / 000033 (8000) |
| Requests | 102 | OperationId・ProjectId・Title・Status・Amount・RequestDate | demo-op-0001 / demo-op-0002 |
| Notes | 103 | NoteId・ProjectId・Title・Body | demo-note-0001 (Example の連絡。Body は本文の HTML の文字。2026-12-22 に足した) |

Chat: `users/100000000000000000001` → DM `spaces/mock-dm-0001`、`...0002` → `spaces/mock-dm-0002`、スペース `spaces/mock-team-0001`・`spaces/mock-team-0002`。
表示名は、利用者が「利用者 A」「利用者 B」「利用者 C」(`...0003`。DM は無い)、スペースが「案件の連絡」(メンバーは A と C)・「総務」(人のメンバーなし)
(`chat.users` と `chat.spaceDetails`。2026-12-22 に足した。書いていなければ、表示名もメンバーも無い)。

セルの書き方: 文字・数値・真偽はそのまま。`{"value": 46376, "format": "DATE"}` (書式つきの数値。`DATE`・`DATE_TIME`・`TIME` など)、`{"formula": "=A1*2", "value": 10}` (数式)、`{"error": "#DIV/0!"}` (エラー値。`formula` と一緒に書けば数式のエラー、`error` だけなら、打ったエラーの文字 = 数式の無いエラーの値)、`{"format": "DATE"}` (値が無く書式だけのセル)、`{"spill": 30000}` (配列数式が流し込んだ値。入力の無いセル。起点は、同じ列の上にある、数式に `ARRAYFORMULA` を含むセル)。

## 保護と目印の上限

実測 (REQ-01 の 38・33) に合わせた動きです。応答の形は `MockShapeTest` で確かめています。

- **保護した列**: タブに `"protectedColumns": [4]` (0 が A 列) を書くか、テストで `EditSheet(..., s => s.ProtectedColumns.Add(4))` とすると、その列の全体が「サービス アカウントが編集できるユーザーに入っていない保護」になります。
  その列のセルに書く要求 (`values:batchUpdateByDataFilter`・`values:batchUpdate`) と、そのタブへの行の追加 (`values:append`。保護した列が `null` でも)・行の削除 (`deleteDimension`) を、400 `INVALID_ARGUMENT` で断ります。
  文言は実物と同じ `You are trying to edit a protected cell or object. Please contact the spreadsheet owner to remove protection if you need to edit.` で、要求の形によって前置き (`Invalid dataFilterValueRange[0]: `・`Invalid requests[0].deleteDimension: `) が付きます。
  保護していない列だけの更新・読み出し・目印の付け外しは通ります
- **固定した行**: タブに `"frozenRowCount": 1` を書くか、テストで `EditSheet(..., s => s.FrozenRowCount = 1)` とすると、タブの情報の `gridProperties` に入ります (0 なら項目ごと無い)。
  固定していない行が 1 つも残らない `deleteDimension` を、400 `INVALID_ARGUMENT` (`Invalid requests[2].deleteDimension: Sorry, it is not possible to delete all non-frozen rows.`) で断ります (2026-12-23 の実測)
- **目印の上限**: 1 つのタブの目印の、キーと値の文字数の合計が 30,000 文字を超える `createDeveloperMetadata` を、400 `INVALID_ARGUMENT` (`Invalid requests[0].createDeveloperMetadata: Adding the requested developer metadata would exceed the allowed storage limit.`) で断ります
  (コネクターの形の目印は 50 文字なので、600 個まで)。溜まった形を作るには、`AddDeveloperMetadata` (上限を見ずに直接付ける) を使います

## 受け付ける要求

| 要求 | 内容 |
|---|---|
| `POST /token` | jwt-bearer。JWT の `aud`・有効期間 (1 時間まで)・登録した鍵なら署名を確かめ、`mock-access-token-N` を返す |
| `GET /v4/spreadsheets/{id}` | タブの情報 (`sheetId`・`title`・`index`・`sheetType`・`gridProperties`)。`fields` に `data` があればセルの実効値・書式・数式・エラー (`effectiveValue.errorValue`) (`ranges` の範囲)。全部空の行は `{}`、行の末尾の空のセルとタブの末尾の空の行は省く |
| `GET /v4/spreadsheets/{id}/values/{range}` | 値。`UNFORMATTED_VALUE` + `SERIAL_NUMBER` と `FORMULA` だけ。末尾の空のセル・行は省く |
| `POST .../values/{range}:append` | `RAW`・`INSERT_ROWS` だけ。範囲の始まりの行から続く行のかたまり (表) のすぐ下に行を挿し込む。応答は `tableRange` と `updates`。範囲のセルに値が無ければ、範囲の始まりの行に挿し込み、`tableRange` は無い |
| `POST .../values:batchUpdate` | セルの書き込み (`RAW`) |
| `POST .../values:batchGetByDataFilter` | 目印 (Developer Metadata の ID か key / value) の付いた行を読む。応答は `valueRanges[].valueRange` (`range` は `タイトル!A{行}:Z{行}`。引用符は要る名前のときだけ)。合う目印が無ければ `spreadsheetId` だけ。範囲のフィルター (`gridRange`。1 行を丸ごと指す形だけ) も一緒に送れて、要素ごとに、合ったフィルターが `dataFilters` に写る (範囲の要素を先に返す。実物の順は決まっていない) |
| `POST .../values:batchUpdateByDataFilter` | 目印の付いた行に書く (`RAW`・`null` のセルは書かない)。応答は `totalUpdatedRows`・`totalUpdatedColumns`・`totalUpdatedCells`・`totalUpdatedSheets`・`responses[]`。合う目印が無ければ `spreadsheetId` だけ (エラーにしない)。`includeValuesInResponse` を付けると、`responses[].updatedData` に、目印の行の全体の、書いた後の値が入る (`responseValueRenderOption` は `UNFORMATTED_VALUE` と `FORMULA` だけ)。書き込みのスコープが要る |
| `GET /v4/spreadsheets/{id}/developerMetadata/{metadataId}` | 目印を読む。無ければ 404 `NOT_FOUND` |
| `POST /v4/spreadsheets/{id}:batchUpdate` | `deleteDimension` (行)・`appendDimension` (行。行数を増やす)・`updateSheetProperties` (タブの名前)・`createDeveloperMetadata` (1 行に付ける。2 行以上は 400。`metadataId` を書けて、同じ ID の目印が残っていれば 400)・`deleteDeveloperMetadata` (ID か key / value で指す。`metadataLocation` (行) と `EXACT_LOCATION` を足すと、その行にあるものだけ。合う目印が無ければ中身の無い応答) |
| `GET /v1/spaces:findDirectMessage?name=users/...` | DM を返す。無ければ 404 `NOT_FOUND` |
| `GET /v1/spaces?pageSize=&pageToken=` | Chat アプリの入っている DM とスペースの一覧 (DM が先)。続きがあれば `nextPageToken` |
| `GET /v1/{space}/members?pageSize=&pageToken=` | スペースの人のメンバー (`member.name: users/数字`・`displayName`・`type: HUMAN`)。Chat アプリ自身は返さない |
| `POST /v1/{space}/messages?requestId=&messageId=` | 投稿。同じ `requestId` は前の投稿をそのまま返す。別の `requestId` で同じ `messageId` は 400 `INVALID_ARGUMENT`。本文の `markupSyntax` (`MARKUP_SYNTAX_CHAT` / `MARKUP_SYNTAX_MARKDOWN`) が無ければ Markdown として読む (1 つだけの改行が空白になる) |
| `GET /v1/{space}/messages/{client-... か名前}` | 投稿を読む。無ければ 403 `PERMISSION_DENIED` |

読み取りのスコープ (`spreadsheets.readonly`) のトークンで書くと 403、Chat は `chat.bot` のスコープが要ります。

目印 (Developer Metadata) は行そのものに結び付けてあり、行の挿入・並べ替えで一緒に動き、行を消すと一緒に消えます (実物でも同じでした。2026-12-17)。テストからは `MockGoogleWorkspace.DeveloperMetadataCount` で残った目印の数を見ます。`ClearDeveloperMetadata` は、目印を全部消します (ほかの人が、キーで指す掃除をした形。行は変えません)。

## 実物に合わせた所

会社の Google Workspace の組織の検証用のブックで見た形です。`.Test` の `MockShapeTest` が、モックがこの形を返すことを確かめます。

| 所 | 形 |
|---|---|
| タブの一覧・グリッドの `properties.sheetId` | タブの ID が 0 でも入る。一覧の `index` も 0 で入る |
| グリッドの `data[].startRow`・`startColumn` | 0 のとき無い。1 以上のとき入る |
| グリッドの `properties.gridProperties` (`fields` に書いたとき) | `rowCount` は、範囲でなく、タブの全体の行数。`frozenRowCount` は、固定した行が無ければ項目ごと無い。タブより大きい範囲は、タブの大きさに切り詰めて返る |
| グリッドのセル | `numberValue: 0`・`boolValue: false` は入る。計算の結果が空の数式 (`=""`) は `effectiveValue` が無い。エラーの `N_A` は `message` が無い。打ったエラーの文字 (書式が自動のセルに画面で打った・`USER_ENTERED` で書いた `#N/A` など) は、`userEnteredValue` も `effectiveValue` も `errorValue` で、どの種類も `type` だけ (`message` が無い) |
| グリッドの `fields` | セルの項目は `fields` で求めたものだけ返す。書式 (`effectiveFormat`) を求めると、値が無く書式だけのセル (とその行) も返る。`userEnteredValue/formulaValue` を求めると、数式でないセルは `userEnteredValue: {}` |
| 配列数式 (2026-12-18) | 起点のセルだけに `userEnteredValue.formulaValue` があり、流し込んだセルは `effectiveValue` だけ (`userEnteredValue` が無い。`fields` が `userEnteredValue` でも `userEnteredValue/formulaValue` でも)。流し込み先のセルに値か `""` が書かれると (`values:append`・`values:batchUpdate`・`values:batchUpdateByDataFilter`)、起点が `errorValue` の `REF` になり、流し込んだ値が消える。`null` (書かない) なら壊れない。`""` を書いたセルは、読んでも見えない |
| `createDeveloperMetadata` の応答 | `replies[].createDeveloperMetadata.developerMetadata` (`metadataId`・`metadataKey`・`metadataValue`・`location`・`visibility`)。位置 `dimensionRange` の `sheetId` は、タブの ID が 0 のとき無い (`startIndex: 0` は入る)。応答の最上位に `commentUpdateState` |
| 2 行以上を指す `createDeveloperMetadata` | 400 `INVALID_ARGUMENT` (`Invalid requests[0].createDeveloperMetadata: DimensionRange must represent a single row or column.`) |
| `deleteDeveloperMetadata` の応答 | 外した目印が `deletedDeveloperMetadata` に入る。合う目印が無ければ `{"deleteDeveloperMetadata": {}}` |
| 目印を ID と位置で指す (2026-12-22) | `developerMetadataLookup` に `metadataId` と `metadataLocation` (行の `dimensionRange`)・`locationMatchingStrategy: EXACT_LOCATION` を書くと、ID が合っても、その行に無い目印は合わない |
| いまある目印と同じ `metadataId` の `createDeveloperMetadata` (2026-12-22) | 400 `INVALID_ARGUMENT` (`Invalid requests[1].createDeveloperMetadata: Cannot add developer metadata with ID [N] because developer metadata with that ID already exists.`)。行と一緒に消えた目印の ID は、また使える |
| 行の削除の形 (2026-12-22。1 つの `batchUpdate` に、その行にある目印を外す・同じ ID で付け直す・その行を消す) | 目印がその行にあれば 200 (`replies` は、外した目印・付け直した目印・`{}`)。別の行にあれば、付け直しが上の 400 で、何も消えない。目印がもう無ければ 200 で、`replies[0]` は `{"deleteDeveloperMetadata": {}}` (その番号の行が消える) |
| `GET developerMetadata/{id}` (無いとき) | 404 `NOT_FOUND` (`No developer metadata with ID N.`) |
| `values:batchGetByDataFilter` | `range` は A 列からタブの幅の最後の列まで (26 列のタブなら `Lab!A5:Z5`)。`values` は行の末尾の空の列を省く。数式は `=` で始まる文字 (`FORMULA`)。文字として入っている `=1+1` も、同じ文字で返る (数式と見分けられない)。合う目印が無ければ `valueRanges` が無い |
| 読むだけのスコープ (`spreadsheets.readonly`) | グリッドの読み出しは通る。`values:batchGetByDataFilter` と `GET developerMetadata/{id}` は 403 `PERMISSION_DENIED` (`Request had insufficient authentication scopes.`)。書き込みも 403 (2026-12-21 の実測) |
| `values:batchUpdateByDataFilter` | `null` のセルは書かず、数えない。`""` は値と数式を消し、数える。セルの書式は残る。`updatedRange` は A 列から最後の `null` でない列まで。合う目印が無ければ数の項目も `responses` も無い。`includeValuesInResponse` の `updatedData` は、目印の行の全体 (範囲は A 列からタブの幅の最後の列まで。`null` を送って書かなかったセルも入り、末尾の空の列は省く。2026-12-28)。全部の列が `null` の行は、数の無い応答 (`totalUpdatedSheets` と、`updatedRange` が A 列のセル 1 つの要素だけ) |
| `values:append` | 表 (`tableRange`) は、範囲の始まりの行から続く、値のある行のかたまり (全部が空の行の手前まで。先頭の列が空でもほかの列に値があれば表に入る。`FALSE`・数式の結果・配列数式が流し込んだ値だけの行も入る)。そのすぐ下に行を挿し込み、下にある行は下へずれる (上書きしない)。`null` のセルは数えず、`""` は数える。`updatedRange` は最後の `null` でない列まで。**範囲のセル (範囲の行と列の中) に値が 1 つも無ければ、表は無い** (2026-12-28): すぐ下の行や、同じ行の範囲の外の列に値があっても、範囲の始まりの行に行を挿し込み (そこにあった行から下はずれる)、`tableRange` を返さない。セル 1 つだけの表の `tableRange` は `Tab!A1` の形 |

### Chat (Chat アプリの構成の「マークアップ構文」は既定の Markdown)

| 要求 | 実物の形 |
|---|---|
| `findDirectMessage` | DM があれば `name`・`type: DM`・`singleUserBotDm: true`・`spaceType: DIRECT_MESSAGE` など。無ければ 404 `NOT_FOUND` (`The specified direct message doesn't exist.`) |
| スペースの一覧 (`GET v1/spaces`。2026-12-22) | `spaces[]`。DM は `name`・`type: DM`・`singleUserBotDm: true`・`spaceThreadingState`・`spaceType: DIRECT_MESSAGE`・`spaceHistoryState`・`membershipCount.joinedDirectHumanUserCount`。スペースは `type: ROOM`・`displayName`・`spaceType: SPACE` (`singleUserBotDm` は無い) |
| メンバーの一覧 (`GET v1/{space}/members`。2026-12-22) | `memberships[]`。`name` (`spaces/…/members/数字`)・`state: JOINED`・`member` (`name: users/数字`・`displayName`・`type: HUMAN`)・`role`。Chat アプリ自身は出ない。メールアドレスの項目は無い |
| 一覧のページ (2026-12-22) | 頼んだ件数より少ないページ・中身が空のページにも `nextPageToken` が付く (空のときは `spaces`・`memberships` の項目ごと無い)。`pageSize=1` のメンバーの一覧は、1 人 + `nextPageToken` → `{}` |
| 投稿 | 応答に `name` (サーバーの ID)・`sender.type: BOT`・`text`・`space`・`clientAssignedMessageId`・`markupSyntax` など。同じ `requestId` は、本文を変えても初めの投稿がそのまま返る |
| 別の `requestId` で同じ `messageId` | 400 `INVALID_ARGUMENT` (`Failed to create a message with the specified request id ... and thread key ...`)。409 ではない |
| `messageId` の形の誤り (64 文字・大文字・下線) | 400 `INVALID_ARGUMENT` (`Client assigned message IDs must be less than 64 characters ...`) |
| 無い投稿を読む | 403 `PERMISSION_DENIED` (`... or the resource doesn't exist.`)。404 ではない |
| 無いスペースへの投稿・無いスペースの投稿を読む | 404 ではない。形の合う ID は 403 `PERMISSION_DENIED` (無い投稿と同じ文言)、形の合わない ID は 400 `INVALID_ARGUMENT` (`Missing or malformed space resource name in the request. ...`)。モックは、登録していないスペースのうち、11 文字の英数字・`_`・`-` の ID を「形が合う」として分ける (実物の決まりは分からない。見た ID が 11 文字だった) |
| 大きすぎる本文 | UTF-8 で 32,000 バイトまで通り、32,001 バイトで 400 `INVALID_ARGUMENT` (`After markup processing, the total message size (text and cards) is too large.`) |
| 本文の書式 | `markupSyntax` を付けなければ `MARKUP_SYNTAX_MARKDOWN` (1 つだけの改行は空白。続けた 2 つの改行と、行末の空白 2 つ + 改行は残る)。`MARKUP_SYNTAX_CHAT` を付けると `text` は送ったまま |

## 実物との違い (モックが再現していない所)

実物で見たが、モックでは作っていない所と、実物で見ていない所です。

- `batchUpdate` の途中の要求が断られたとき、実物は前の要求も行いません (行の削除の後ろに、断られる要求を置いて確かめました。2026-12-22)。モックは順に行い、断られた所で止まります (前の要求は戻しません)。コネクターの送る組み合わせでは、結果は同じです。違うのは 1 つ: 外しそこねた目印を外す要求を、目印を付ける要求の前に並べた形で、付ける要求が断られたとき (モックは、先に外してしまいます。実物なら、目印は残ります)
- トークンは、期限で切れません (`expires_in` を返すだけ。使えなくするのは `RevokeTokens`)。トークンの口は、JWT のスコープを見ません (どのスコープでも出します。`aud` は、末尾が `/token` であることだけ)。スコープの合わない要求は、API の口が、トークンのスコープを見て 403 にします
- `POST .../developerMetadata:search` は受け付けません (コネクターは使いません。実物は、合う目印が無ければ `{}` を返します)
- グリッドの `fields` は、セルの 3 つの項目 (`effectiveValue`・`effectiveFormat`・`userEnteredValue`) を求めたかどうかしか見ません。ほかの項目 (`formattedValue`・`numberFormat.pattern` など) は返しません。タブの一覧は `fields` に関わらず同じ項目を返します
- エラーの `message` の文言は実物と違います (実物は `Function DIVIDE parameter 2 cannot be zero.` のような文)。実物で見たエラーの種類は `DIVIDE_BY_ZERO`・`N_A`・`REF`・`VALUE`・`NAME`・`NUM`・`ERROR`・`NULL_VALUE` です (`LOADING` は見ていません)
- タブの幅は 26 列 (それより右に値があればその列まで) として扱います。結合したセル・フィルター・列全体の書式 (行を足したときの書式の引き継ぎ) はありません。追加した行のセルには書式が付きません
- 配列数式は計算しません。流し込んだ値はデータに書いたものだけで、足した行には流し込まれません。壊れた配列数式 (`#REF!`) は、邪魔をしている値を消しても戻りません (実物は戻ります)。
  モックは、起点より下の同じ列の全部を流し込み先として扱います (実物は、数式の範囲と結果の大きさで決まります)。横に流し込む配列数式は、`spill` のセルを置けば読み出しの形だけ再現できます (書いたときに壊れる動きは無い)
- 数値を指数表記で返しません (実物は、大きい値・小さい値を `1e+20`・`1.5e-10` の形で返します。2026-12-22 の実測)。数式は計算しないので、計算の結果の端数 (`0.30000000000000004`) は、データに書いたときだけ返ります
- 打ったエラーの文字のセルを、`fields` が `userEnteredValue/formulaValue` で読んだときの形 (モックは、ほかの手で入れたセルと同じ `userEnteredValue: {}`) は、実物で見ていません (実物で見たのは、`userEnteredValue` の全体を求めたときの形)
- 応答を gzip で返しません (実物は、`Accept-Encoding: gzip` を付けると gzip で返します。コネクターの既定の送信は付けます)
- 引用符の要るタブの名前は「英数字と `_` 以外を含む名前」としています。実物は、空白を含む名前のほかに、セルの番地に見える名前 (`R2` など) にも引用符を付けます (2026-12-21 の実測。`'R2'!A3:F3`)。
  モックは付けません (`R2!A3:F3`)。コネクターは応答の `range` の `!` より後ろしか使わないので、動きには効きません
- 書くセルが 1 つも無い `values:batchUpdateByDataFilter` は、`includeValuesInResponse` を付けた形だけを実物で見ました (付けない形は、`updatedData` を外しただけにしてあります)。コネクターは送りません
- `OmitUpdatedData` (テストの切り替え) を立てると、`includeValuesInResponse` を付けた要求にも `updatedData` を返しません。実物では見ていない形です (応答から書いた行が分からないときの、コネクターの動きを確かめるため)
- `values:append` の範囲が 2 行以上のとき・範囲より上に表が続いているときの表の探し方は、実物で見ていません (モックは、範囲のどこかのセルに値があれば、範囲の始まりの行から下で最初の、値のある行のかたまりを表にします)。コネクターの範囲は、いつも見出しの 1 行です
- `values:append` の表は、行の**全部の列**に値が無い行の手前までです (範囲の外の、右の列だけに値のある行も、表の続きに数えます)。実物が、範囲の外の列だけに値のある行を、表の続きに数えるかは、見ていません
  (範囲の始まりの行では、数えないことを見ました)。表の右に、表より下まで続くメモや別の表を置いたデータでは、足した行の位置が、実物と違うかもしれません
- 足した行は、上の行の書式・入力規則・チェックボックスを引き継ぎません (実物は引き継ぎ、値を書かなかったチェックボックスの列のセルは `FALSE` になります。見出しだけのタブへの 1 件目は、見出しの行の書式を引き継ぎます。2026-12-28 の実測)。
  書式の無いセルに書いた日付の数に書式が付かないことは、実物と同じです
- 数式を計算しないので、行を消した後の `#REF!`・値を消したセルを使う数式の結果は、再現しません。テーブル・リンクつきの文字もありません。
  結合したセルが無いので、結合の隠れた側への書き込み (実物は、書いたセルの数を 1 と返して、値を入れません) も再現しません
- セルを消して上に詰める・セルを挿し込んで下にずらす要求 (`deleteRange`・`insertRange`) は、作っていません (実物では、目印が動かないことを見ました。テストでは、モックのデータを直に書き換えて、同じ形を作ります)
- Markdown として読む本文は、実測した改行の扱いだけを再現します (記号の書式・`[文字](URL)` のリンク・一覧は再現しません)。メンションの解釈 (`annotations`)・`formattedText`・`thread` も返しません
- スペースとメンバーの一覧: 時刻 (`createTime`・`lastActiveTime`)・`spaceUri`・`customer`・`domainId`・`affiliation` は返しません。`role` はどの人も `ROLE_MEMBER` です (実物は、スペースを作った人が `ROLE_MANAGER`)。
  続きのトークンは作り物の形 (`mock-page-数字`) です。件数を書かないときの 100 件と上限の 1,000 件は、公開資料の読みです
- 一覧の空のページ: 実物は、`GET v1/spaces?pageSize=1` で、スペース 1 つのページと空のページを交互に返しました (何が枠を使っているのかは分かりません)。
  モックは、ふだんはスペースの一覧に空の枠を入れません。`ChatHiddenSlotsAfterEachSpace` に 1 を入れると、実物で見た並びになります (`ChatMaxPageSize` は、1 ページの上限を小さくするテスト用)。
  メンバーの一覧の最後の空の枠 (Chat アプリ自身の分、と見ています) は、いつも入ります
- `values:batchUpdate`・`values.get` の応答の形、Chat API の上に書いていない所、5xx の本文は、公開資料の読みのままです (実物で見ていません)
- 429 は、Sheets API で実物の応答を見ました (2026-12-22)。モックは、Sheets API への要求に仕込んだ 429 (`MockFault` の `Status = 429`。`Message` も `RetryAfterSeconds` も書かないもの) を、実物の形で返します:
  `error.code: 429`・`error.status: RESOURCE_EXHAUSTED`・`error.message` (割り当ての名前とプロジェクトの番号)・`error.details` (`ErrorInfo` の `reason: RATE_LIMIT_EXCEEDED` と、`metadata` の `quota_unit: 1/min/{project}/{user}` など・`Help`)。`Retry-After` は付けません。
  プロジェクトの番号と `window_start_time` は作り物です。`POST` の読み出し (`values:batchGetByDataFilter`) は、読み出しの割り当ての文言にしています (実物でどちらに数えられるかは、見ていません)。
  `Message` か `RetryAfterSeconds` を書いた 429 と、Chat API への 429 は、前のまま `error.code`・`error.message`・`error.status` だけの形です (Chat の 429 は、実物で見ていません)。モックに、割り当て (1 分に 60 回) そのものはありません
- エラーの応答 (400 / 401 / 403 / 404) とトークンの口は、実物の応答を見ました (`Docs/Details/TestResults.md` の順 11) が、モックは、保護の 400 と割り当ての 429 のほかは公開資料の読みのまま作ってあり、次の所が実物と違います (コネクターの動きには効きません)
  - トークンの口: モックは `exp - iat` が 3,600 秒を超える JWT を断ります。モックは `iat` を今の時刻と比べません。実物は、`iat` が 5 分先まで・`exp` が 65 分先まで (過ぎた `exp` は 5 分前まで) の JWT を通します (2026-12-21 の実測)。
    居ないサービス アカウントの文言は、実物は `Invalid grant: account not found`、モックは鍵を登録してあるときだけ `Invalid JWT Signature.` です (登録が無ければ通します)
  - `findDirectMessage`: 実物は、作り物の ID の値によっては 400 `INVALID_ARGUMENT` (`Invalid user resource name`)、`users/メールアドレス` は 403 を返します。モックは、登録していない宛先をどれも 404 にします
  - Chat アプリのいないスペース: 実物の文言は `This Chat app is not a member of this space.` (無いスペースのときと違う)。モックは、無いスペースと同じ文言を返します
  - `error.details` (`reason` など) は返しません
- 保護は、列の全体の保護だけです (タブの `protectedColumns`。上の「保護と目印の上限」)。範囲の保護・見出しの行だけの保護・「警告を表示」の保護・編集できる人の区別はありません。
  閲覧者で共有したブック (読めるが、書き込みは 403)・Sheets API を無効にしたプロジェクト (403・`SERVICE_DISABLED`) もありません
- Markdown の「行末の空白 2 つ + 改行」で、モックは空白 2 つを消します。実測の記録は「改行が残る」ことだけで、空白が消えるかは見ていません
- 行を別の行の上書きで貼り付ける操作 (実物では、目印は動かず行の値だけが変わる) は、テストでセルを直接書き換えて作ります。ブックのコピー (実物では、残っていた目印が同じ ID で付いてくる) はありません

## 状態を見る・変える (`/mock/...`)

| 要求 | 内容 |
|---|---|
| `GET /mock/requests` | 受けた要求 (メソッド・パス・クエリ・本文) |
| `GET /mock/messages` | Chat の投稿 |
| `POST /mock/reset` | 初期データに戻す |
| `POST /mock/revoke-tokens` | 出したトークンを全部無効にする (401 の確かめ) |
| `POST /mock/faults` | 失敗を仕込む: `{"Method":"POST","PathContains":":append","Status":503,"Count":1}`。`Mode` は `Status` (状態を返す)・`DropBefore` (処理せずに接続を切る)・`DropAfter` (処理してから接続を切る)。`Skip`・`RetryAfterSeconds`・`Message` も書ける |
| `DELETE /mock/faults` | 仕込んだ失敗を消す |

テストからは `MockGoogleWorkspace` のメソッド (`EditSheet`・`AddFault`・`BeforeHandle` など) で直接変えます。
