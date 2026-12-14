# Google Workspace ｜ 実環境の準備・受入試験

**Elaphos / CLB**　｜　2026年12月14日　｜　実際のアカウント作成・書込・投稿は未実施

## 1. まずどの環境を用意するか

| 確認したいこと | 最小の環境 | 判定 |
|---|---|---|
| スプレッドシートの読取と追記 | 手持ちの[Googleアカウント](https://developers.google.com/workspace/sheets/api/quickstart/python)、Google Cloudプロジェクト、合成データのブック | ここから開始。Sheets API自体に[追加料金なし](https://developers.google.com/workspace/sheets/api/limits) |
| 利用者ごとのアクセス制御 | テスト用のGoogleアカウント2人と、共有範囲の異なるブック | 同じCLB画面で片方だけ読めることを確認 |
| 本人へのChat通知 | Google Chatを使えるWorkspace組織、検証用Chatアプリ、テストユーザー | [組織内テスター](https://developers.google.com/workspace/chat/test-interactive-features)を指定。単体送信は1人、本人除外を含むメンションは2人で実施 |
| 共有ドライブ、管理者API、全社代理 | 各機能を使用できる契約と管理者の協力 | P1以降の該当機能ごとに確認。初回の要件に含めない |

**費用を抑える順序。** Sheetsは手元のGoogleアカウントで先に進める。Chatは既存のWorkspace組織にテスト専用アプリを作れるならそこを使用する。新規なら[日本向けGoogle Workspaceのプランと14日間試用](https://workspace.google.com/intl/ja/pricing.html)からBusiness Starterを第一候補にし、契約前にChat、アプリ追加、管理者、対象人数、ドメイン確認、支払開始日と解約条件を確認する。個人Gmailだけで組織のChatアプリ検証まで済むとは扱わない。契約や課金を確定する手続きは本書の検査には含まれない。

## 2. Google Cloudプロジェクトの準備

1. [Google Cloudコンソール](https://console.cloud.google.com/projectcreate)でテスト専用プロジェクトを作成する。例は `Elaphos Workspace Test`。Chatを試す場合はテスターの所属組織で作成できるか管理者に確認する。[プロジェクト作成手順](https://developers.google.com/workspace/guides/create-project)
2. [APIライブラリ](https://console.cloud.google.com/apis/library)でプロジェクトを選択し `Google Sheets API` を有効にする。Chatの試験時には `Google Chat API` を追加する。Drive上のファイル検索や複製を試す段階で `Google Drive API` を追加。固定IDによるSheets読取だけならDrive APIは要求しない。[API有効化](https://developers.google.com/workspace/guides/enable-apis)
3. Google Auth PlatformのBranding、Audience、Data Accessを設定。組織内だけで使う場合は選択可能ならInternal。個人アカウント等はExternalのTestingで許可したテストユーザーを登録。アプリ表示名、連絡先、実際に要求するスコープを確認。[同意画面](https://developers.google.com/workspace/guides/configure-oauth-consent)
4. APIごとに利用する認証を選ぶ。サービスアカウントで固定のスプレッドシートを読むだけなら、利用者向けOAuthクライアントの作成は不要。ユーザーOAuthを使う場合だけ次の設定を行う。[認証情報の作成](https://developers.google.com/workspace/guides/create-credentials)
5. Cloudコンソールで各APIの実効クォータと組織制限を確認。必要なAPIのみ有効化し、有料の上位枠への移行を試験の前提にしない。

### A. 共有ブックを読む

[IAMと管理 → サービスアカウント](https://console.cloud.google.com/iam-admin/serviceaccounts)で `elaphos-sheets-reader` を作成。シートを読む目的でCloudプロジェクトのオーナーや編集者ロールを付けない。後で対象ファイルの共有画面からサービスアカウントのメールに閲覧権限を付与する。組織の共有制限で付与できない場合は管理者へ確認し、ユーザーOAuthでも検証できる。

ワークロードの[デフォルト認証情報](https://cloud.google.com/docs/authentication/application-default-credentials)や[Workload Identity Federation](https://cloud.google.com/iam/docs/workload-identity-federation)など長期鍵を配布しない方法を優先する。ローカル開発で組織が鍵を許容する場合は保護されたサーバー領域だけで管理する。`CredentialRef` はホストの認証情報の参照名。クライアント、配布デザイン、git、ログに鍵を入れない。追記用は別の検証用主体に対象ファイルの編集権限を付ける。

### B. ログインした本人の権限で読む

[クライアント](https://console.cloud.google.com/auth/clients)でウェブアプリケーションを作成し、ホストが実装したコールバックURLを完全一致で登録する。例の `https://localhost:7210/oauth/google/callback` は仮値。URI、ポート、末尾スラッシュも合わせる。Designer単体でユーザー認証する場合は[デスクトップアプリ](https://developers.google.com/identity/protocols/oauth2/native-app)用の別クライアントを用意する。

最初に必要な範囲は本人を結び付ける `openid` と `https://www.googleapis.com/auth/spreadsheets.readonly`。メール表示などの追加権限は必要な場合のみ。連携前のCLBユーザーを保持し、コールバックでstate等を検証して同一ユーザーに結び付ける。[Webサーバーの認可フロー](https://developers.google.com/identity/protocols/oauth2/web-server)と[Testing時の有効期限](https://developers.google.com/identity/protocols/oauth2)を参照。権限不足時に別人のトークンやサービスアカウントを使わない。

## 3. サンプル台帳を作る

`examples/create-test-spreadsheet.json` はSheets APIの新規ブック作成用リクエスト本文。既存のファイルIDや認証情報は含まない。**この操作を実行すると、試験ユーザーのDriveに新しいブックが1つ作られる。** 本番用コネクタの45操作には含めていない。

1. 試験ユーザーで[spreadsheets.create](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/create)を開く。[APIs Explorer](https://developers.google.com/explorer-help)の「Try it!」などでリクエスト本文に上記JSONを設定する。既存ファイルに対する更新APIへ貼らない。
2. 作成権限を確認して1度だけ実行。応答の `spreadsheetId` と `spreadsheetUrl` を記録し、タイトル、タブ名、2つのヘッダーを目視確認する。作成の応答が不明ならDriveでタイトルを確認してから判断する。
3. `Projects` はタブID 101、`Requests` は102。手作業で同じ表を作る場合は実際のタブIDを `Tabs` に反映する。`spreadsheetId` と、タブを表す `gid` を混ぜない。
4. 共有を必要なテスターに限定する。Bによる拒否試験中はBへ閲覧を付けない。閲覧専用と編集可能な接続の違いを試す。この例では両タブが同一ファイルのため、ファイル編集者の権限は両方に及ぶ。本番で権限を分けるなら別ファイルにする。

| タブ | チェックポイント |
|---|---|
| Projects | 3行。案件IDは文字列 `000031`、`000032`、`000033`。金額の合計23,000円。U01かつ進行中は2件で、0円の行も含む |
| Requests | 追記前2行。`examples/requests.append.json` の1件を追加すると3行。重複送信試験後も3行 |
| 共通 | 1行目は6列の見出し。日付はこのサンプルではISO文字列。シリアル値の日付試験はコピーで別途行う |

### CLBでの接続と最初のリクエスト

実装後は `examples/connections.example.json` の `REPLACE_SHEET_ID` と認証参照を設定し、対象のプロファイルだけ `Enabled=true`。メタ情報の形式例は `examples/GoogleSheetsMetadata.v1.json`。実際のタブIDと列を確認してから、Designerで読み直しモジュールを生成する。接続できない場合は順にプロジェクト、API有効化、認証主体、スコープ、共有、ID、範囲を確認する。

| 操作 | リクエストの要点 | 期待結果 |
|---|---|---|
| メタ情報を読む | `GET /v4/spreadsheets/{id}?fields=spreadsheetId,properties(timeZone),sheets(properties(sheetId,title))` | タブ名とIDが一致 |
| 一覧を読む | `GET /v4/spreadsheets/{id}/values:batchGet`。`ranges='Projects'!A1:F500`、`valueRenderOption=UNFORMATTED_VALUE` | 先頭ゼロ・0円・日本語が一致 |
| 追記する | `POST /v4/spreadsheets/{id}/values/{range}:append`。`range='Requests'!A:F`、`valueInputOption=RAW`、`insertDataOption=INSERT_ROWS` | 1行更新、操作IDを再照合。試験用の専用表だけで有効化 |

## 4. Google Chatの本人DMを通す

1. [Google Chat API](https://console.cloud.google.com/apis/library/chat.googleapis.com)を対象組織のプロジェクトで有効化。アプリの設定と投稿用サービスアカウントに同じCloudプロジェクトを使う。APIキーだけでの投稿は想定しない。[アプリ認証](https://developers.google.com/workspace/chat/authenticate-authorize-chat-app)
2. DMの受信口を手早く用意する場合は[Apps ScriptのChatアプリ公式サンプル](https://developers.google.com/workspace/chat/quickstart/apps-script-app)のChat appテンプレートを使用。テストデプロイのIDを取得する。CLBに受信用の公開エンドポイントを設けずにアプリ追加とDMを検証できる。返信サンプルとCLBからの送信は別処理。
3. Google Chat APIの「Configuration」でアプリ名、アイコン、説明、インタラクティブ機能を設定。スペースも試す場合は参加機能を有効化。Connection settingsをApps Scriptとし、テストデプロイIDを指定。HTTP型を選ぶ場合は[公式のHTTP構成](https://developers.google.com/workspace/chat/quickstart/gcf-app)と[Googleからの要求検証](https://developers.google.com/workspace/chat/verify-requests-from-chat)に従う。
4. Visibilityでテストユーザーを限定して保存。管理者のアプリ導入制限を確認。各テスターが[Google Chat](https://chat.google.com/)の「チャットを新規作成」でアプリ名を検索し、アプリとのDMを開く。[テスト導入手順](https://developers.google.com/workspace/chat/test-interactive-features)
5. テスターの `users/{数値ID}` を確認する。専用アプリが受け取った検証済み対話イベントの `user.name`、または管理者がDirectory APIの `users.get` で取得した本人の `id` を用いる。別ユーザーとの取り違えを防ぐため、本人確認を経た対応だけ登録。生のイベント本文をログ保存しない。[Chatユーザーの指定](https://developers.google.com/workspace/chat/identify-reference-users)
6. CLBサーバーからアプリ認証の `chat.bot` で `spaces:findDirectMessage` に `name=users/{数値ID}` を渡す。`spaces/...` が返れば送信準備完了。403ならアプリ、主体、組織制限、メール別名の使用有無を確認。404なら本人がDMを作成したか確認する。
7. 宛先とリンク先をテスト用に固定。`examples/chat.delivery.json` はホスト内のテスト例。ファイル全体を送信せず、`body` だけを本文とし、`query` のIDは新規のテストイベントごとに発行する。実在しないサンプルIDとURLは置き換える。再試行は同じIDを使う。
8. CLBでAがBを1件メンション。Bだけに届き、リンク先で認可を通ることを確認。閲覧権限を取り消した状態でリンクを開いても内容が出ないことを確認。スペース通知は別の限定スペースで実施する。

通知を受けるユーザーにGmail送信スコープは不要。Chatアプリの初期導入に全社代理やDirectory一覧の取得を必須にしない。

## 5. オフラインの検査とLiveの条件

ZIP展開先で `py -3 testing/verify.py` または `python3 testing/verify.py`。Python 3.10以降の標準ライブラリのみ。11サービス45操作、初版の8経路、合成ケース41件、案件台帳と通知設定を検査する。OpenAPIの形式検査を再現する場合は、別途 `openapi-spec-validator` のある環境で `python -m openapi_spec_validator contract/p0.openapi.yaml` を実行する。

Live試験は実装時にNUnitで切り分ける。設定案は `GoogleWorkspaceLive__Enabled=true` に加えて、書込は `GoogleWorkspaceLive__AllowWrite=true`、投稿は `GoogleWorkspaceLive__AllowSend=true` とする。対象プロファイルの許可、検証ファイルID、固定宛先の完全一致も必要。未設定なら理由を付けてIgnoreとする。通常CIではネット接続・外部送信を実行しない。

| ID | 試験操作 | 合格条件 |
|---|---|---|
| S01 | 個人OAuthで閲覧ありA、閲覧なしB、Aの順に同一ファイルを開く | Bへのデータ漏れなし。拒否を0件にしない |
| S02 | 専用アカウントで同一ブックを閲覧し、CLBの行・列権限を変える | 同じGoogle認証でも表示範囲がCLBの許可内に収まる |
| S03 | 先頭ゼロ、空列、末尾省略、0、false、改行、数式、日付を確認 | 意図した型で復元。変換不能は行・列を示す |
| S04 | 列順変更、タブ名変更、同名タブの作り直し、キー重複 | IDと定義で変化を検出。別の表に書き込まない |
| S05 | 途中空白、上限超過、同値のソート、2ページ目、総件数 | 取りこぼしなし。未対応条件や打切りを成功にしない |
| S06 | 専用表へ1件追記し、同じ操作キーで再実行 | 追加は1件。違う内容なら競合 |
| S07 | 応答喪失、プロセス再起動、並べ替え、複数一致を模擬 | 操作IDで照合。勝手な再追記なし |
| S08 | P1の管理行を並べ替え、行削除、競合更新 | 主キー・メタデータ・版が一致しない操作を拒否 |
| C01 | 既存メールだけ、Chatだけ、両方の3構成 | 各設定の通りに一人一回。Chatだけならメール欄不要 |
| C02 | 通常保存、自動保存、保存失敗、仮ID、本文の削除 | 確定した新規メンションだけが通知対象 |
| C03 | 自分、他社、未連携、権限なし、全員、改変ID | 対象外の宛先に送信ゼロ |
| C04 | DM未開設、アプリ未参加、リンク先の閲覧権限取消 | 無断で共有へ転送しない。リンク先も認可 |
| C05 | 同じ投稿の応答喪失を模擬し同じIDで復旧 | 同一宛先にメッセージ1件だけ。受付と既読を混同しない |
| C06 | 異なるChatアプリと同じテスターを使用 | 別アプリのDMやキャッシュを流用しない |
| X01 | kintone、NetSuite、SharePoint、Sheetsの同時登録 | 単一DbAccessorで全接続を維持。重複名は起動前に拒否 |
| X02 | 利用者が連携解除。401、403、429、5xxをモックで発生 | 主体が変わらない。更新の無条件再送なし。秘密のログなし |
| X03 | Drive作成後の応答不明、Calendarの412と410、Gmail送信不明 | Drive照合、予定の競合・再同期、メールの保留が個別に働く |
| X04 | Forms再提出、Docs・Slides複製、Meet発行、Tasks日付、Directory無権限 | 追加した操作ごとに実際の結果と権限境界を記録 |

**試験完了の扱い。** `testing/live-results.json` にケース別・認証別の実測と根拠を残す。Sheetsの成功をChatの合格に算入しない。承認フロー、外部メール、招待、大量送信を伴う操作は対象の隔離後に確認。終了時にテスト専用の共有と認証を解除し、試用契約の更新日を確認する。
