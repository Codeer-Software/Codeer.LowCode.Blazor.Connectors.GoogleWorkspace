# Google Workspace のモック (`Source/GoogleWorkspace.Mock`)

Google のトークンの口・Sheets API v4・Chat API v1 の、テストと手元の確かめ用の偽物です。パッケージにはしません。
テスト (`.Test` の `Harness/MockHarness`) は同じものをプロセスの中 (TestServer) で立てます。

> モックの応答の形・エラーは、Google の公開資料を読んで作りました。実物と同じだと確かめたものではありません。実物で違いが見つかったら、モックとコネクターの両方を直してください。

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

Chat: `users/100000000000000000001` → DM `spaces/mock-dm-0001`、`...0002` → `spaces/mock-dm-0002`、スペース `spaces/mock-team-0001`・`spaces/mock-team-0002`。

セルの書き方: 文字・数値・真偽はそのまま。`{"value": 46376, "format": "DATE"}` (書式つきの数値。`DATE`・`DATE_TIME`・`TIME` など)、`{"formula": "=A1*2", "value": 10}` (数式)、`{"error": "#DIV/0!"}` (エラー値)。

## 受け付ける要求

| 要求 | 内容 |
|---|---|
| `POST /token` | jwt-bearer。JWT の `aud`・有効期間 (1 時間まで)・登録した鍵なら署名を確かめ、`mock-access-token-N` を返す |
| `GET /v4/spreadsheets/{id}` | タブの情報。`fields` に `data` があればセルの実効値・書式・数式・エラー (`effectiveValue.errorValue`) (`ranges` の範囲)。全部空の行は `{}`、行の末尾の空のセルは省く |
| `GET /v4/spreadsheets/{id}/values/{range}` | 値。`UNFORMATTED_VALUE` + `SERIAL_NUMBER` と `FORMULA` だけ。末尾の空のセル・行は省く |
| `POST .../values/{range}:append` | `RAW`・`INSERT_ROWS` だけ。最後の空でない行の下に挿し込む |
| `POST .../values:batchUpdate` | セルの書き込み (`RAW`) |
| `POST .../values:batchGetByDataFilter` | 目印 (Developer Metadata の key / value) の付いた行を読む。応答は `valueRanges[].valueRange` (`range` は `'タイトル'!A{行}:Z{行}`) |
| `POST .../values:batchUpdateByDataFilter` | 目印の付いた行に書く (`RAW`・`null` のセルは書かない)。合う行が無ければ `totalUpdatedCells` 0 (エラーにしない)。書き込みのスコープが要る |
| `GET /v4/spreadsheets/{id}/developerMetadata/{metadataId}` | 目印を読む。無ければ 404 |
| `POST /v4/spreadsheets/{id}:batchUpdate` | `deleteDimension` (行)・`updateSheetProperties` (タブの名前)・`createDeveloperMetadata` (行の範囲に付ける)・`deleteDeveloperMetadata` (key / value で指す) |
| `GET /v1/spaces:findDirectMessage?name=users/...` | DM を返す。無ければ 404 |
| `POST /v1/{space}/messages?requestId=&messageId=` | 投稿。同じ `requestId` は前の投稿を返す・同じ `messageId` は 409 |
| `GET /v1/{space}/messages/{client-... か名前}` | 投稿を読む |

読み取りのスコープ (`spreadsheets.readonly`) のトークンで書くと 403、Chat は `chat.bot` のスコープが要ります。

目印 (Developer Metadata) は行そのものに結び付けてあり、行の挿入・並べ替えで一緒に動き、行を消すと一緒に消えます (Google の資料の読み。実物では確かめていません)。テストからは `MockGoogleWorkspace.DeveloperMetadataCount` で残った目印の数を見ます。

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
