# Google Workspace ｜ API調査書

**Elaphos / Codeer.LowCode.Blazor**　2026年12月14日　｜　Google公式リファレンス・Discovery定義を調査　｜　実テナント未検証

## 1. どの業務をどこまで扱うか

最初のデモは、Google スプレッドシートの案件台帳をCLBの一覧・詳細で開き、案件へのコメントで担当者をメンションしてGoogle Chatの個人宛てに知らせる。Googleのサービスは別々に有効化できる。導入するライブラリとDesignerの入口を1つにし、API・権限・実行者の選択は分ける。

| サービス | CLBに追加する操作案 | 最初に使う権限の例 | 段階 |
|---|---|---|---|
| Sheets v4 | 表からモジュール作成、一覧・検索・詳細、専用表への追記 | `spreadsheets.readonly`。追記時は `spreadsheets` 等 | P0 |
| Google Chat v1 | CLBメンションの本人DM、許可スペースへの通知 | アプリ認証 `chat.bot` | P0 |
| Drive v3 | 案件の添付、フォルダ、PDF取出し | `drive.file` でアプリが扱えるファイルから | P1 |
| Calendar v3 | 点検日・訪問予定の同期、変更 | `calendar.events.readonly`、書込 `calendar.events` | P1 |
| Gmail v1 | 本人のメールボックスから送信 | `gmail.send` | P1 |
| Docs v1 | テンプレートに案件情報を差し込み文書生成 | `drive.file` | P2 |
| Slides v1 | 案件別の報告スライドを生成 | `drive.file` | P2 |
| Forms v1 | 回答を取り込み、CLBで審査・集計 | `forms.responses.readonly`、定義は `forms.body.readonly` | P2 |
| Meet v2 | 会議スペースの発行と参照 | `meetings.space.created` | P2 |
| Tasks v1 | 本人のタスクリストに作業を登録・更新 | `tasks.readonly`、書込 `tasks` | P2 |
| Admin SDK Directory v1 | 管理者によるユーザー照合・在籍情報の同期 | `admin.directory.user.readonly` | P2、管理者向け |

スコープは `https://www.googleapis.com/auth/` 以降の表記。表は選択肢の例。複数の列に書いた権限をまとめて最初から要求しない。P0～P2と保留はCLBの開発案。

### API定義をどこまで確認したか

Googleの[Discovery仕様](https://developers.google.com/discovery/v1/using)に従い、11 APIから今回使う候補45操作を抽出。`contract/operations.json` に版、取得元、取得時のSHA-256、メソッド、基底URLと相対パス、入出力型、認可候補、CLBでの扱いを記録。内訳はP0が8、P1が17、P2が16、保留が4。全件初期無効。Google製品全体の操作数や実装済みの件数を示すものではない。

- `discoveryRequiredParameters` は定義で必須とされたパラメータ。`connectorRequiredParameters` は今回さらに要求するものを含む。本文の条件付き必須項目は別途検査する。例えばChatの `findDirectMessage` では必ず `name` を渡す。
- `exampleScope` は採用候補。`discoveryScopes` はメソッドで列挙された選択肢。実装では完全なURIを記録した `exampleScopeUri` と `discoveryScopeUris` を参照する。Gmailの `https://mail.google.com/` のような独立したURIには接頭辞を付けない。スコープだけでアクセスは得られない。認証の種類、ユーザー権限、ファイル共有、アプリの参加状態、組織の管理ポリシーも検査する。
- `{+parent}` や `{+name}` には構造のあるリソース名を使用。固定のパス要素とIDを区別してエンコードする。`range` のような単一パラメータは要素全体をURLエンコード。APIの通常パスとメディア用アップロードパスを区別する。

## 2. 認証と実行権限

| モード | Googleから見た主体 | 使い所と条件 |
|---|---|---|
| ユーザーOAuth | ユーザー本人 | 自分のシート・予定・メールを本人権限で操作。CLBへのサインインとGoogle APIの許可を別に管理 |
| サービスアカウントへの直接共有 | 専用のサービスアカウント | 部内の台帳。対象ファイルだけ共有。担当者別の行制御・出力制御をCLBにも設定 |
| Chatアプリ認証 | 登録済みChatアプリ | 専用サービスアカウントと `chat.bot` を使用。利用者のDMや参加済みスペースにアプリとして投稿 |
| ドメイン全体の委任 | 管理者が許可した範囲で代理対象のユーザー | 無人バッチなど個別の承認要件がある場合の追加案。初期無効。本人OAuthと切り替え可能な暗黙の代替にしない |

**アプリ配布の考え方。** 顧客が自分のCloudプロジェクトで利用する構成を先行させる。組織内部用、個人アカウントでの評価、不特定顧客へのOAuthアプリ公開で審査要件が異なる。外部向けに機密または制限付きスコープを使う場合は該当の確認手続き、必要に応じセキュリティ評価を見積もる。NuGetのインストールでは権限は付与されない。

**本人の識別。** サーバーの認可コードフローでリダイレクトURI、state、必要に応じPKCE、OIDCの発行者・audience・有効期限・nonceを検証。Googleアカウントの紐付けは `iss + sub`。Workspace組織を制限する場合は検証した `hd` 等も照合する。メールアドレス変更や共有端末で別人のトークンを使わない。IDトークンでWorkspace APIを呼ばない。バックグラウンド処理には `access_type=offline` を使い、refresh tokenを暗号化保存。外部のTesting状態で業務スコープを含む場合、通常7日でrefresh tokenが失効する。権限取消時は再接続を案内する。

**根拠**　[サーバーOAuth](https://developers.google.com/identity/protocols/oauth2/web-server)・[OAuthの有効期限](https://developers.google.com/identity/protocols/oauth2)・[OpenID Connect](https://developers.google.com/identity/openid-connect/openid-connect)・[サービスアカウントと委任](https://developers.google.com/identity/protocols/oauth2/service-account)・[認証情報の管理](https://cloud.google.com/iam/docs/best-practices-service-accounts)・[公開時のポリシー](https://developers.google.com/identity/protocols/oauth2/production-readiness/policy-compliance)

## 3. Sheets v4 ｜ CLBの表に対応する範囲

基底 `https://sheets.googleapis.com/v4/spreadsheets/{spreadsheetId}`。`spreadsheetId` はファイルの識別子、`sheetId` はタブの整数ID、表示名は変更可能。固定のシートIDで選び、現在のタイトルをA1記法に変換する。タイトル内の `'` は二重にし、引用符で囲む。例は `'営業''大阪'!A1:F2001`。

| HTTP・基底からの続き | 用途 | 必要な入力・判定 |
|---|---|---|
| GET 基底 | ブック構造、タイムゾーン、タブ・列の確認 | `fields` で必要な情報だけ指定。`sheets.properties.sheetId`、タイトル、グリッド、必要に応じ表や保護領域 |
| GET `/values/{range}` | ヘッダー・小範囲の読取 | `majorDimension=ROWS`、値の解釈を指定 |
| GET `/values:batchGet` | 複数範囲の取得 | `ranges` を複数指定。`valueRanges` の順序と数を検査 |
| POST `/values/{range}:append` | 一覧末尾への追記 | `valueInputOption=RAW`、`insertDataOption=INSERT_ROWS`。応答 `updates.updatedRange` と件数を照合 |
| POST `:batchUpdate` | メタデータ付与、セル・書式・構造の操作 | 組み合わせた要求は原子的に適用。更新後に他の利用者の変更が続く可能性あり |
| POST `/developerMetadata:search` | 行に付けたメタデータの検索 | 業務IDと行の関連を確認。複数一致なら停止 |
| POST `/values:batchGetByDataFilter` | 行メタデータ等による参照 | `dataFilters` と対応範囲・行数を検査 |
| POST `/values:batchUpdateByDataFilter` | 管理下の行を更新 | 一意の `metadataId` を指定。照合済みの範囲だけに適用 |
| PUT `/values/{range}`、POST `/values/{range}:clear` | 座標指定の上書き、値の消去 | 初期保留。行の削除にはならない |

### 3.1 読み取り時の落とし穴

- `FORMATTED_VALUE` は表示文字列。型変換の基本は `UNFORMATTED_VALUE` と `SERIAL_NUMBER`。数式セルは計算結果になる。式そのものの確認が必要なら `FORMULA` または `spreadsheets.get` のグリッドで確認。編集禁止列は設計に明示する。
- 末尾の空行・空セルは省略される。列数を定義に合わせて補う。行全体が空ならスキップし、主キー以外に値がある行で主キーが欠ける場合はエラー。`false`、0、空欄、数式による空文字の区別が必要ならグリッド情報も使う。
- 日付は1899-12-30起点のシリアル値。時刻は日の小数。シリアル値にタイムゾーンは含まれない。日付だけの列、日時列、経過時間を別々に設定。書式だけから整数IDか日付かを決定しない。
- 先頭ゼロ、長いコード、高精度数値は文字列で保存する。表示書式だけで `000031` に見せている数値31を元コードに復元できる保証はない。セルのエラーと業務上の文字列を識別するには `effectiveValue.errorValue` 等を使う。
- `DataFilter` は範囲やメタデータの選択に用いる。SQL条件や任意の列値検索の代替にはならない。単純な一覧にも範囲上限を設定する。ファイルへのスコープはタブ単位に制限できない。行やタブごとの機密分離が必要ならファイルを分ける。

### 3.2 書き込み時の落とし穴

```http
POST /v4/spreadsheets/{spreadsheetId}/values/%27Requests%27%21A%3AF:append?valueInputOption=RAW&insertDataOption=INSERT_ROWS HTTP/1.1
Host: sheets.googleapis.com
Content-Type: application/json

{"majorDimension":"ROWS","values":[["demo-op-0003","000033","点検依頼","新規",11000,"2026-12-14"]]}
```

`RAW` は入力文字列を数式や日付に再解釈させない。`null` は入力時にスキップ、空文字はセルを空にする。`append` は指定範囲内の論理表を探して追記する。範囲の最終物理行に追記する保証はない。注記、結合、空白行、別の表が混ざるシートで汎用Insertを行わない。応答不明なら行に埋め込んだ操作IDを再検索する。

行番号は並べ替えや行挿入で変わる。P1では[Developer Metadata](https://developers.google.com/workspace/sheets/api/guides/metadata)を行に関連付け、対象の業務キーを再照合する。メタデータキーそのものは一意でないため、複数行にマッチする更新を禁止。単一の更新バッチに原子性があっても、事前の読取りと更新の間に他者が書ける。厳密な競合拒否を必要とする処理ではDBを正とする。

**権限の差。** [通常のbatchGet](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/batchGet)には `spreadsheets.readonly` が使える。[batchGetByDataFilter](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/batchGetByDataFilter)は参照用途でも許可候補が `spreadsheets`、`drive.file`、`drive`。機能追加のために読み取り専用の接続を暗黙に昇格させない。

**公式資料**　[識別子とA1](https://developers.google.com/workspace/sheets/api/guides/concepts)・[スコープ](https://developers.google.com/workspace/sheets/api/scopes)・[値の取得と更新](https://developers.google.com/workspace/sheets/api/guides/values)・[値の形式](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values)・[日付](https://developers.google.com/workspace/sheets/api/guides/formats)・[追記](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/append)・[バッチの原子性](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/batchUpdate)・[フィルター更新](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/batchUpdateByDataFilter)・[テーブル](https://developers.google.com/workspace/sheets/api/guides/tables)

## 4. Google Chat v1 ｜ 本人通知とスペース通知

基底 `https://chat.googleapis.com/v1/`。M365のTeamsアクティビティに近い利用者体験は、Chatアプリから個人にメッセージを送る方法。固定スペースへの告知は別操作。

| モード | 認証・宛先 | 使う場面と制限 |
|---|---|---|
| アプリから本人DM | `chat.bot`、`users/{数値ID}` → `spaces/{id}` | メンションの既定。対象者とアプリとの既存DMが必要 |
| アプリからスペース | `chat.bot`、参加済みで許可された `spaces/{id}` | チーム共有を明示した通知。`<users/数値ID>` をサーバーで組立。メッセージは他のメンバーにも見える |
| Incoming webhook | 特定スペースの発行済みURL | 簡易な一方向の連絡。URLのkey・tokenは秘密。本人DMの自動解決には使わない。今回の台帳には含めない |
| 本人OAuthで投稿 | `chat.messages.create` など | 本人名義の投稿が必要な場合の追加案。送信者と権限がアプリ通知とは異なる |

| メソッド | 入力 | 応答と復旧 |
|---|---|---|
| `GET spaces:findDirectMessage` | `name=users%2F123456789012345678901` | アプリと本人の既存DMの `name`。404なら未開設等を案内。共有スペースには転送しない |
| `GET spaces/{space}` | 設定済みのスペース | 対象とアクセスを確認。表示名を主キーにしない |
| `POST spaces/{space}/messages` | `requestId`、`messageId`、本文 | `Message.name` を保持。投稿受付と端末通知・既読は別 |
| `GET spaces/{space}/messages/{message}` | サーバーIDまたは独自ID | 応答喪失時の照合。取得権限がない場合も投稿済みの可能性を残す |
| `GET spaces/{space}/members` | 対象スペース、ページ指定 | P1。メンバー確認が必要な場合だけ使用 |

**本人の照合。** アプリ認証では `findDirectMessage` と本文中のメンションにメール別名は使えない。過去の検証済みイベントの `user.name`、DirectoryのユーザーID、Peopleの該当IDなどから管理する。CLBのユーザーIDやメール、OIDCの文字列を根拠なく数値IDへ変換しない。`users/all` は通常通知で禁止する。

```http
POST /v1/spaces/DEMO/messages?requestId=11111111-1111-4111-8111-111111111111&messageId=client-11111111111141118111111111111111 HTTP/1.1
Host: chat.googleapis.com
Content-Type: application/json

{"text":"点検記録でメンションされました。<https://app.example.invalid/mentions/demo-12|記録を開く>"}
```

`requestId` は送信前に保存するUUID。同一認証主体・同一要求・同じIDでの再試行をGoogleが重複排除する。`messageId` は `client-` で始まり英小文字・数字・ハイフンで最大63文字、同一スペース内で一意。本文・宛先が変われば同じIDを使わない。本文等を含む上限は32,000バイト。初版は短い定型文とCLBへのリンクを推奨する。

**公式資料**　[アプリ認証](https://developers.google.com/workspace/chat/authenticate-authorize-chat-app)・[ユーザー識別](https://developers.google.com/workspace/chat/identify-reference-users)・[DMの検索](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces/findDirectMessage)・[投稿](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces.messages/create)・[投稿の取得](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces.messages/get)・[書式とメンション](https://developers.google.com/workspace/chat/format-messages)・[Webhook](https://developers.google.com/workspace/chat/quickstart/webhooks)

## 5. 実務で続けて使う3サービス

### Drive v3 ｜ 添付とPDF

基本パス `https://www.googleapis.com/drive/v3/`。一覧 `GET files` は `q`、`fields`、`pageToken` を使う。親フォルダと `trashed=false` を指定し、空ページでも `nextPageToken` があれば継続する。共有ドライブを対象にする場合はメソッドに応じ `supportsAllDrives=true`、`includeItemsFromAllDrives=true`、`corpora=drive`、`driveId` を使う。リンクは既存のアクセス権に依存する。ファイル添付時に外部共有権限を自動追加しない。

- アップロードは `POST https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart` 等。大きいファイルや不安定な接続は `uploadType=resumable`。再開用URIは秘密扱いとし、進捗照会後に再開。通常のメタデータ用 `POST files` と区別する。
- PDFなどのバイナリは `GET files/{fileId}?alt=media`。Googleドキュメント等のPDF化は `GET files/{fileId}/export?mimeType=application%2Fpdf`。後者は出力10 MB制限。Google形式の原本を単純なバイナリとして読まない。
- 更新は `PATCH files/{fileId}`、複製は `POST files/{fileId}/copy`。対応する通常ファイルで `files.generateIds` を先行利用すれば結果照合に使える。Google形式には事前採番の制約がある。テンプレート複製では操作IDと作成済みIDを追跡。
- `drive.file` ではアプリで作成した、または対象に選択・共有されたファイルだけが見える。利用者がアクセス可能な全ファイルを列挙できる権限と異なる。サービスアカウントによる作成は共有ドライブまたはユーザーOAuthを計画し、専用のマイドライブ容量を前提にしない。

[認可](https://developers.google.com/workspace/drive/api/guides/api-specific-auth)・[共有ドライブ](https://developers.google.com/workspace/drive/api/guides/about-shareddrives)・[共有ドライブのパラメータ](https://developers.google.com/workspace/drive/api/guides/enable-shareddrives)・[アップロード](https://developers.google.com/workspace/drive/api/guides/manage-uploads)・[ファイル作成と事前採番](https://developers.google.com/workspace/drive/api/guides/create-file)・[PDF等のexport](https://developers.google.com/workspace/drive/api/reference/rest/v3/files/export)

### Calendar v3 ｜ 訪問・点検の予定

基底 `https://www.googleapis.com/calendar/v3/calendars/{calendarId}/events`。一覧GET、単件GET、作成POST、変更PATCHを対象とする。削除は保留。空き時間照会は `POST /calendar/v3/freeBusy`。`primary` は実行ユーザーに依存するので、共有予定表は明示IDで指定する。

- 時刻指定はRFC 3339のオフセットとタイムゾーン、終日は日付を使用。終了日は排他的。繰返しは親IDと各回の `originalStartTime` 等を保管する。
- 作成時にGoogleの許容形式に従ったイベントIDを指定する。CLBではUUIDをハイフンなしの小文字16進に変換し保存。重複時はGETして同じ業務イベントか確認。変更時はETagと `If-Match`、412なら再読込。参加者の追加・削除と `sendUpdates` には外部通知の影響がある。
- 全ページ取得後に `nextSyncToken` を進める。差分は同じカレンダー・主体・対応する検索条件で実行し、削除済みイベントも反映。410なら古いトークンを捨てて再同期。既存の業務データを全削除しない。

[予定作成](https://developers.google.com/workspace/calendar/api/guides/create-events)・[insert](https://developers.google.com/workspace/calendar/api/v3/reference/events/insert)・[更新条件](https://developers.google.com/workspace/calendar/api/guides/version-resources)・[差分同期](https://developers.google.com/workspace/calendar/api/guides/sync)

### Gmail v1 ｜ 本人名義で送信

`POST https://gmail.googleapis.com/gmail/v1/users/me/messages/send`。RFC準拠のMIMEを組み立て、メール全体をbase64url化して `raw` に設定。`me` はGoogleの認証主体。送信だけなら `gmail.send` を選ぶ。本文読取や下書き管理まで拡張しない。`gmail.compose` を使う下書き作成は保留。

成功応答のメッセージIDとスレッドIDを保存する。送信先の受信や既読は保証されない。タイムアウト時に同じメールを自動再送しない。MIMEのMessage-IDは照合材料であり、重複排除の保証には使えない。APIの呼出枠とメールボックスの送信制限を別に監視する。

[送信方法](https://developers.google.com/workspace/gmail/api/guides/sending)・[機密・制限付きスコープ](https://developers.google.com/workspace/gmail/api/auth/scopes)・[利用枠](https://developers.google.com/workspace/gmail/api/reference/quota)

## 6. 追加6サービス

| APIと根拠 | 主要な操作 | 設計上の注意 |
|---|---|---|
| [Docs](https://developers.google.com/workspace/docs/api/how-tos/merge) | Driveで雛形を複製後、`GET v1/documents/{documentId}`、`POST v1/documents/{documentId}:batchUpdate` | `replaceAllText` 等で差し込み、未置換があれば公開しない。必要に応じ[writeControl](https://developers.google.com/workspace/docs/api/reference/rest/v1/documents/batchUpdate)で元の版を指定 |
| [Slides](https://developers.google.com/workspace/slides/api/guides/merge) | Driveで複製後、`GET v1/presentations/{presentationId}`、`POST v1/presentations/{presentationId}:batchUpdate` | 定型報告書に文字・画像を差し込み。複製済みIDを再利用。画像を不用意に公開しない |
| [Forms](https://developers.google.com/workspace/forms/api/reference/rest/v1/forms.responses/list) | `GET v1/forms/{formId}`、`GET v1/forms/{formId}/responses` と個別回答 | 質問IDで列を結び、`responseId` と提出時刻で更新。`timestamp >=` の境界を再取得し重複除外。全ページ成功後に同期位置を進める |
| [Meet](https://developers.google.com/workspace/meet/api/reference/rest/v2/spaces/create) | `POST v2/spaces`、`GET v2/spaces/{space}` | [ユーザー認証](https://developers.google.com/workspace/meet/api/guides/authenticate-authorize)で会議スペースを発行。予定招待や録画取得は別操作。Calendarによる会議作成との二重発行を避ける |
| [Tasks](https://developers.google.com/workspace/tasks/reference/rest/v1/tasks) | `GET tasks/v1/users/@me/lists`、`GET / POST tasks/v1/lists/{tasklist}/tasks`、単件PATCH | `due` は日付部分のみ。時刻付き期限を外部で保証しない。親タスクと完了状態を保持 |
| [Directory](https://developers.google.com/workspace/admin/directory/reference/rest/v1/users/list) | `GET admin/directory/v1/users`、`GET admin/directory/v1/users/{userKey}` | 対象顧客を指定し、権限のある管理者が最小項目だけ取得。名前や再利用され得るメールを主キーにしない。Chat初期導入の必須条件にしない |

## 7. 上限、費用、障害

2026年12月14日時点のREST API公表値。契約や対象プロジェクトに実際に設定された値をCloudコンソールで確認する。CLB用の初期値は設計書で別に定める。

| 公式資料 | 代表的な上限・考慮点 |
|---|---|
| [Sheets](https://developers.google.com/workspace/sheets/api/limits) | 読み・書きはそれぞれプロジェクト毎分300、同一プロジェクトのユーザー毎分60。推奨ペイロード2 MB、処理180秒超でタイムアウト。Sheets API自体は追加料金なし |
| [Chat](https://developers.google.com/workspace/chat/limits) | メッセージ書込はプロジェクト毎分3,000、各スペースの書込は各アプリが共有する毎秒1件の制約もある。Webhookには別の制約あり |
| [Drive](https://developers.google.com/workspace/drive/api/guides/limits) | 毎分のクォータ単位はプロジェクト1,000,000、ユーザー当たり325,000。メソッドにより消費量が違う |
| [Calendar](https://developers.google.com/workspace/calendar/api/guides/quota) | 毎分プロジェクト10,000、ユーザー当たり600リクエストが公表値。短時間に同じ予定表へ集中させない |
| [Gmail](https://developers.google.com/workspace/gmail/api/reference/quota) | 毎分プロジェクト1,200,000、ユーザー当たり6,000クォータ単位。`messages.send` は100単位。送信可能件数をこの割算だけで保証しない |

Drive・Calendar・Gmailの利用枠や料金にはGoogle Cloudプロジェクトの階層と適用時期による違いがある。Workspaceのユーザー契約費とは別に確認する。MCPサーバー用の件数や課金ルールを、このRESTコネクタの見積もりに使わない。

- 400は要求内容、401はトークン、403は権限・管理者制限・API無効・クォータの理由を確認。404は対象不在に加え、その主体から見えない場合もある。通常の空表と区別。
- 429と一時的な5xxでは指数バックオフと乱数を使う。明確な流量超過と受理不明を区別し、書き込みの再試行方法は操作単位で決める。`Retry-After` があれば尊重。
- 409・412はサービス別に重複や競合を照合。410の意味も対象APIに依存する。全APIで共通に上書きや再作成を試みない。

**収録範囲**　この資料と同梱データは実装のための調査結果。Workspace全APIの網羅や、テナントの管理ポリシーを含めた動作保証は行っていない。
