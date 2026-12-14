# Google Workspace ｜ コネクタ仕様・設計書

**Codeer.LowCode.Blazor.Connectors.GoogleWorkspace**　｜　Elaphos（CLB）向け設計案 1.0　｜　2026年12月14日

## 1. 名前とパッケージ構成

推奨名は **`Codeer.LowCode.Blazor.Connectors.GoogleWorkspace`**。Googleの製品表記に合わせ `Workspace` は1単語。検索時に対象が分かり、Google Cloudのインフラや生成AIを扱う将来のライブラリとも区別できる。`Google` は対象が広く、`GWS` は略称の説明が必要で、`GoogleSheets` はChatやDriveを加えたときに範囲が合わない。

| 用途 | 提案名 |
|---|---|
| リポジトリ、ソリューション、名前空間の幹 | `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace` |
| ホスト用NuGet | `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server` ／ net8.0 |
| Designer用NuGet | `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer` ／ net8.0-windows。Serverと同じ版 |
| テストプロジェクト | 幹に `.Test`、`.DesignerTest` を付ける。配布対象外 |
| 画面・営業資料 | Elaphos Google Workspace コネクタ |
| Provider値 | `GoogleSheets`。データソースの種類を表す。Chatはデータソース登録を要求しない |
| 主要な型 | `GoogleSheetsConnector`、`GoogleSheetsConnection`、`GoogleSheetsMetadataFile`、`GoogleChatNotifier` |

**M365と同じ1リポジトリ・1製品系列。** サーバーはServerを1つ、DesignerはDesignerを1つ導入する。SheetsやChatごとのNuGetは作らない。未使用サービスの登録・認可・初期化を要求せず、WPFをホストへ持ち込まない。ここに挙げるGoogle用の型名と設定は新規提案。公開やNuGet IDの予約は行っていない。

## 2. 最初の完成形

| 画面での操作 | 実際に起こること |
|---|---|
| デザイナで「Google スプレッドシートから追加」 | 対象タブを選び、見出し、型、安定キーを確認。CLBの一覧・検索・詳細に使う |
| 閲覧者が案件を検索 | 共有範囲または本人の権限に従い対象を読み、CLB側で業務条件を適用 |
| 担当者が依頼フォームを送信 | 管理された受付専用タブへ操作ID付きで追記。結果を確認して記録 |
| 案件コメントで他の担当者をメンション | 保存成功後、宛先本人とChatアプリのDMへ案内。リンク先はCLBで再認可 |
| 別途、チームで公開する業務連絡を実行 | 管理者が登録したスペースに投稿。個人宛て通知とは別の許可が必要 |

**P0の実演構成。** `Projects` はSheetsから読む。書き込むコメントとメンションはホストの通常DBに保存し、`ProjectId` で結び付ける。依頼の追記は `Requests` という別タブの専用操作で行う。既存のシートに行IDや履歴列を勝手に追加しない。P0で任意シートの完全CRUDを広告しない。

## 3. 既存コードに合わせる箇所

M365の参照コミットは `23a3a2b0`、Extrasは `7b2a75fc`。M365は参照時点でCLB 1.3.76。実装時に導入先の版で再確認する。

| 実装を確認した箇所 | Google側で合わせる箇所 |
|---|---|
| [SharePointConnector](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Server/SharePointConnector.cs)・[QueryPlanner](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Server/QueryPlanner.cs) | `IDataSourceConnector`、構造化要求、メタ情報の参照、クエリ計画。SQLの再解析は加えない |
| [SharePointConnection](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Server/SharePointConnection.cs) | `FromDataSources` で自身のProviderを選択。本人トークンは共有接続へ固定しない |
| [SharePointMetadataFile](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Server/SharePointMetadataFile.cs)・[SharePointDesignerInitializer](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Designer/SharePointDesignerInitializer.cs) | `Initialize`、`Setup`、`CreateConnectors`、メタ情報更新、設計チェック、AI用説明 |
| [TeamsNotifier](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Server/TeamsNotifier.cs)・[TeamsNotificationStatus](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Server/TeamsNotificationStatus.cs) | 型付きの `SendAsync`、`Sent / Failed / Unknown`、外部受付と利用者の閲覧を区別 |
| [LiveFixture](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Test/Live/LiveFixture.cs)・[LiveTeamsTest](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.M365/blob/23a3a2b0d10aa92fb20a8a4cf41de981b9fdf3fc/Source/Codeer.LowCode.Blazor.Connectors.M365.Test/Live/LiveTeamsTest.cs) | 通常試験と実環境を分離し、宛先を固定。未設定の試験を合格扱いにしない |
| [RichTextField](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/7b2a75fc09105402b6205a31e3601f01bef21e12/Source/Codeer.LowCode.Blazor.Extras/Fields/RichTextField.cs)・[RichTextFieldDesign](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/7b2a75fc09105402b6205a31e3601f01bef21e12/Source/Codeer.LowCode.Blazor.Extras/Designs/RichTextFieldDesign.cs) | メール依存の通知判定を拡張。通常保存と自動保存の両方を試験 |
| [MentionApi](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/7b2a75fc09105402b6205a31e3601f01bef21e12/Source/Codeer.LowCode.Blazor.Extras.Server/Mention/MentionApi.cs)・[MentionNotifyRequest](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Extras/blob/7b2a75fc09105402b6205a31e3601f01bef21e12/Source/Codeer.LowCode.Blazor.Extras/Mention/MentionNotifyRequest.cs) | 保存本文をサーバーで再確認する処理は維持。メールアドレス解決の前でチャネル別に分岐 |

### プロジェクト内の配置

| 配置 | 主な責務 |
|---|---|
| `Server/Auth` | 利用者の接続、サービスアカウント、Chatアプリの認証。トークン保管はホストの実装を注入 |
| `Server/Common` | Google REST、エラー分類、認証主体と操作ごとの実行制御、メトリクス。認証はGoogleの公式認証ライブラリを優先 |
| `Server/Sheets` | 接続、定義、メタ情報、条件の評価、追記、後続の管理行更新 |
| `Server/Chat` | ユーザー対応、DM検索、スペース検証、メッセージ、結果照合 |
| `Server/Drive` 等 | 必要になったサービスから追加。同じパッケージ内で、サービス別のAPIクライアントを遅延生成 |
| `Designer` | 登録の入口は `GoogleWorkspaceDesignerInitializer`。Sheetsの定義作成と検証、設定例。Chat送信の実行機能は載せない |
| `Example` | 既存DBとSheetsを同居。コメント、通知の永続化、再開、アカウントの連携・解除、管理画面 |

初版は `HttpClient` と型付きDTO、必要なGoogle認証ライブラリで構成し、11サービスのクライアントSDK一式の事前導入を避ける。GoogleWorkspace.ServerはExtras、M365、Slackに依存しない。Extrasと通知クライアントを結線する実装はホストに置く。

## 4. 設定と実行ユーザー

```json
{
  "DataSources": [
    {
      "Name": "GoogleSales",
      "DataSourceType": "Connector",
      "ConnectionString": "Provider=GoogleSheets;Profile=SalesReader;Workbook=Sales;TimeZone=Asia/Tokyo"
    }
  ],
  "GoogleWorkspace": {
    "Profiles": {
      "SalesReader": {
        "AuthMode": "ServiceAccount",
        "CredentialRef": "sales-reader",
        "Enabled": false,
        "Scopes": ["spreadsheets.readonly"],
        "AllowedOperations": ["Sheets.Read"]
      },
      "Mentions": {
        "AuthMode": "ChatApp",
        "CredentialRef": "chat-app",
        "Enabled": false,
        "Scopes": ["chat.bot"],
        "AllowedOperations": ["Chat.Direct"]
      }
    },
    "Workbooks": {
      "Sales": {
        "SpreadsheetId": "REPLACE_SHEET_ID",
        "Tabs": { "Projects": 101, "Requests": 102 }
      }
    }
  }
}
```

`CredentialRef` はサーバー側で解決する名前。例ではスコープを短縮し、起動時に定義表から正規URIに変換。JSON鍵やクライアント秘密、refresh tokenを接続文字列・設計ファイル・クライアントへ配布しない。同梱の完全例では `SalesReader` をCLBの参照用データソースに、`RequestsWriter` を独立の追記サービスに結び付ける。表の定義に異なるプロファイルが書かれていても、認証主体をその場で切り替えない。追記専用表は参照用モジュールの候補から除外する。実際のタブIDは環境別に設定し、0も有効とする。サンプルの数値は例示値。

| モード | 許可すること | 必要な分離 |
|---|---|---|
| `ServiceAccount` | 明示共有した業務台帳。読み取り専用を既定 | ファイル共有とCLB側の行・列制御。追加の書込先は別ファイル・別主体も選べる |
| `DelegatedUser` | ログイン利用者自身のGoogle権限で参照・更新 | 会社＋CLBユーザー＋接続＋検証済みGoogle主体でトークン・キャッシュを分離 |
| `ChatApp` | アプリ名義のDMと許可スペース | Chatアプリと同じCloudプロジェクトの専用認証。メール権限や全社代理を要求しない |
| `DomainWideDelegation` | 管理者が明示的に承認した代理業務のみ | 初版で無効。管理者が事前設定した主体以外への代理を拒否 |

**本人権限を守る。** `GoogleSheetsConnection` は不変の接続定義を共有できるが、トークンや取得した行を全利用者に共有しない。コネクタの呼出し時に、信頼できる認証済みスコープから会社・CLBユーザーを取得する。バックグラウンドでは保存した依頼者の現在の権限を再確認。本人の連携解除、403、トークン失効時に共通アカウントへ切り替えない。個人OAuthの許可画面は必要な製品を使い始めた時点で開く。

### DbAccessor登録の概念例

```csharp
var meta = GoogleSheetsMetadataFile.FromDeployedDesign(designFileDirectory);
var sheets = GoogleSheetsConnection.FromDataSources(dataSources, profiles)
    .Select(c => (IDataSourceConnector)new GoogleSheetsConnector(c, meta, identityResolver));
var all = existingConnectors.Concat(sheets).ToArray();
EnsureDistinctDataSourceNames(all);
var db = new DbAccessor(dataSources) { Connectors = all };
```

`EnsureDistinctDataSourceNames` は提案する検査用ヘルパー。通常DBとコネクタの論理名が衝突しないことも確認。kintone、NetSuite、M365、Sheetsのコネクタを同じ配列へ渡す。別のパッケージが既存の `Connectors` を空にしたり、順番によって同名の接続を奪ったりしない。

## 5. Sheetsのデータソース

### 5.1 デザイナの操作

1. `Tools → Google Workspace → スプレッドシートのメタ情報を更新` でブックの論理名とタブを選ぶ。デザイナからの読取は明示実行のみ。デスクトップのユーザーOAuthまたは権限を限定した設計用接続を使用できる。
2. ヘッダー行・データ開始位置・列範囲・キー・型・書込許可を編集。型推定は候補表示に限定。見出し空白・重複、必須キーの欠落、フォーム入力列への数式混在を警告または拒否。
3. `GoogleSheetsMetadataFile.FromProject` と `DesignDataFileManager.WriteProjectServerFile` で定義を保存。`FromDeployedDesign` は `GetServerFile` で読む。定義の更新前に列追加、削除、順序、型、キーの差を表示。変更があっても実データを自動移動しない。
4. `GetTableDefinitionsAsync` と `GetTableDefinitionAsync` からCLBの表定義を返す。設計情報だけでも起動・設計チェック可能。実行時は配布先ID、ヘッダーと列順を検査してから読む。

### 5.2 表の種類

| モード | 利用条件 | 公開操作 |
|---|---|---|
| `ReadOnly` | 既存の人手管理表。安定した文字列キーあり | 一覧、検索、詳細。編集・削除を無効化 |
| `AppendOnly` | 専用の連続表。操作ID、業務キー、列順が固定 | `AppendAsync` で追記。P0では通常の保存ボタンを無理にInsertへ結び付けない |
| `ManagedRows` | 列の構成を管理し、ライブラリが行メタデータを付与。原則CLBが唯一の書込元 | P1の試験合格後に単件更新・論理削除を段階提供。手動並べ替えを含む挙動を検証 |
| 連番キーしかない既存表 | 永続的な行識別を保証できない | 一覧のプレビューまたは自社DBに取込み。詳細・更新用の架空主キーを付けない |

### 5.3 クエリ処理

`SelectAsync(ConnectorSelectQuery)` はまず対象、投影、条件木、順序、ページ、総件数の要求を検査する。条件は等値・大小・範囲・NULL・AND/ORと型に合う文字列検索を先行。`AggregateAsync` の集計やJoin、未対応関数は明示エラー。初版では値取得後にCLBで判定する。

1. 検証したタブIDから現在名を解決。初期値として1表5,000行、100,000セル、1応答8 MiBを上限とし、必要なら小分けにする。これらはCLBの提案値。処理中に表が変わる可能性を表示する。
2. 表の終端を定義で固定するか、キー列をグリッド末尾まで上限内で確認する。列の検査に収まらない場合は拒否。空白1行だけを見て打ち切らない。先頭5,000件を全体と誤表示しない。
3. 見出しと列順を確認し、行末の省略を補正。空行と不正行、文字列と数値、日付と日時を区別。すべての対象行で主キーの欠落・重複を検査する。文字列コードの先頭ゼロを維持。
4. サーバーで行・列の権限を適用し、条件評価、最終キーを加えた安定ソート、件数計算、ページ切出し、許可列の投影を実行する。件数はページ切出し前。権限外の行を集計、ログ、クライアントに出さない。
5. 同じ要求内での読み出しをまとめる。既定で行の共有キャッシュは作らない。サービスアカウントで異なる利用者が読む場合も認可を省略しない。大規模表や複数サービス間のJoinは自社DBへの同期を選択する。

### 5.4 追記と編集の安全条件

`AppendAsync` は業務操作キー、変更できない操作ID、列順を含む入力ハッシュを確定する。同一キーと同一内容は同じジョブを返し、内容違いは競合。対象タブ単位に直列化し、`RAW` で送信する。`updatedRows=1`、対象タブ・範囲、再読込で操作IDと内容の一致を確認。応答喪失時に一致1件なら照合済み、0件・複数件・内容違いなら要照合。安易な再追記はしない。

`ManagedRows` の導入は管理者の明示操作。ブック・タブ・業務キー・行メタデータの一致を再読込する。`metadataId` が未設定、複数行一致、別タブ、列構成変更、版の差異は更新停止。指定値が列頭から配置される点を考慮し、許可されていないセルや数式の保持を実機検証する。更新後も再確認する。単純な行番号指定への切替は禁止。物理削除、一括UPDATE、厳密な楽観ロックに依存する処理は保留。

## 6. メンション通知とGoogle Chat

### 6.1 Extrasに必要な変更

現行の `RichTextField.CreateMentionChange` は `Design.UsesMentionMail` を条件にする。通常保存後には `InitializeDataAsync`、自動保存後には `AcceptChanges` を経て別要求で通知する。`MentionApi.FindTarget` もメールフィールド・メールアドレス列を必要とする。**GoogleWorkspace.Serverを追加するだけでは、メール設定なしのメンションが通知経路に入らない。**

| 変更先 | 仕様案 | 互換性 |
|---|---|---|
| `RichTextFieldDesign` | 任意の `MentionNotificationProfile` を追加。メールまたはプロファイルがある場合に差分通知を有効化 | 既存のメール欄、アドレスの検査、既存プロジェクトの挙動は維持 |
| `RichTextField` | 差分検出条件を上記へ拡張。保存失敗時、仮ID、別レコードの再読込時には送信しない | 通常保存・自動保存の両経路を維持。通知先のURLやGoogle IDをクライアントから受け取らない |
| `MentionApi` | 送信者のフィールド書込とレコード読取、保存済み本文、宛先IDなどの共通検証を先行。メール固有の解決はその後に実行 | 旧 `MentionApi` のコンストラクタを残し追加の引数・オーバーロードで登録。既存のメール件数の意味を変えない |
| ホスト | サーバー検証済みのイベントを `IMentionNotificationSink` に渡す。Google Chat、Teams、将来のSlackはアダプターで実装 | Extrasは各社のSDKや認証設定を参照しない。チャネル選択と配送履歴はホストが管理 |

プロファイル例は `MailOnly`、`ChatOnly`、`MailAndChat`。既存メールを使う場合は従来のMailDispatcherを一度だけ呼ぶ。通常のメールにGmailアダプターを採用する場合も二重送信を禁止。Chatの失敗でメールを勝手に追加しない。Extrasを変更できないホストでは、確定後の独自イベントから `GoogleChatNotifier` を直接使える。この場合、既存メンションへの自動接続は未対応と表示する。

### 6.2 通知の流れ

```mermaid
flowchart TD
  A["CLBで保存成功"] --> B["保存本文と送信者の権限を再確認"]
  B --> C{"宛先の閲覧権限と差分を確認"}
  C -->|不可| D["送信せず理由を記録"]
  C -->|可| E["チャネル別の送信予定を登録"]
  E --> F["メールを選択した場合は既存処理"]
  E --> G["Chatの本人IDを解決"]
  G --> H{"本人とのDMが存在するか"}
  H -->|いいえ| I["本人にアプリ追加を案内"]
  H -->|はい| J["同じ要求IDで投稿と照合"]
```

- クライアントから届く候補IDをそのまま外部宛先にしない。個別IDは現在の本文に存在し、サーバー上の許可候補かつ受信者が対象を閲覧できる場合だけ解決。本人と重複を除外。権限を確かめられない宛先は送信保留。
- 既存の `AllIds` は画面由来であり、そのままGoogle Chatへの一斉送信を許さない。P0のChatは個別の新規メンションだけ。`users/all`、退職者、別会社、未連携、外部宛てを拒否。メール側の上限とは別にChatの初期上限を1イベント20人とし、超過時はChat全体を要確認。
- 現行通知は保存とは別要求。送信直前の画面終了により通知要求自体が失われ得る。確実な配送を契約する場合は、ホストが保存前後の差分と変更IDを業務DBに同時保存し、サーバー発で予約する方式を選ぶ。双方の経路を同じ通知に二重使用しない。
- 保存版またはサーバーの変更IDを取得できない場合、同じ本文の再通知と正当な再メンションを区別しきれない。確実な重複防止を要求する設定では安定した変更IDを必須にする。画面側の任意文字列を権限の根拠にしない。

### 6.3 公開型の提案

```csharp
// Extras側で定義する、製品に依存しない通知の入力
public sealed record MentionEvent(string CompanyId, string ChangeId, string ModuleName,
    string RecordId, string FieldName, string ActorId, IReadOnlyList<string> RecipientIds);

public interface IMentionNotificationSink
{
    Task EnqueueAsync(MentionEvent item, CancellationToken cancellationToken);
}

// GoogleWorkspace.Server側。送信先はホストが検証済みの対応表から生成
public abstract record ChatDestination;
public sealed record ChatDirect(string UserResourceName) : ChatDestination;
public sealed record ChatSpace(string SpaceName, string? MentionUserName) : ChatDestination;
public sealed record GoogleChatNotification(ChatDestination Destination, string Topic,
    Uri DeepLink, Guid RequestId, string MessageId);
public enum GoogleChatNotificationStatus { Sent, Failed, Unknown }
public sealed record GoogleChatNotificationResult(GoogleChatNotificationStatus Status,
    string? MessageName, string? ReasonCode, bool Retryable);
public interface IGoogleChatNotifier
{
    Task<GoogleChatNotificationResult> SendAsync(GoogleChatNotification notification,
        CancellationToken cancellationToken = default);
}
```

ホストのGoogle Chatアダプターが `IMentionNotificationSink` と `IGoogleChatNotifier` の間を結ぶ。実装クラス名は `GoogleChatNotifier`。型の所属は別プロジェクト。`ChatDirect` では `users/数字` だけを許し、`spaces:findDirectMessage` で本人との既存DMを解決する。`ChatSpace` は別操作で、会社・プロフィールごとの許可リストに一致した場合だけ使用する。

**本文の扱い。** 通知には既定で「点検記録でメンションされました」とディープリンクだけを入れる。メール本文やHTML、添付、個人名、顧客名を自動転送しない。Google書式のユーザー指定やURLを任意の入力から作らない。許可したHTTPSオリジンでリンクを構築し、クリック後もログインと行権限を再検査。URL自体にアクセス権を与えない。

## 7. 送信保証、履歴と障害復旧

| 記録 | キーと保存項目 |
|---|---|
| `GoogleAccountLink` | 会社、CLBユーザー、プロファイル、発行者、sub、許可範囲、暗号化トークン参照、失効時刻 |
| `ChatRecipient` | 会社、アプリの識別子、CLBユーザー、検証した `users/...`、確認日時、登録根拠、無効化状態 |
| `Delivery` | 会社、変更ID、チャネル、宛先、業務操作名、固定の要求ID・独自メッセージID、送信本文の保護された参照とハッシュ、状態、実行回数、次回日時 |
| `ExternalBinding` | 会社、接続、製品、業務キー、外部ID、版、同期状態。ファイル複製、予定、受付行に使用 |
| `SyncCursor` | 会社、接続、主体、対象、条件版、完了位置。途中ページを完了扱いにしない |

会社・変更ID・チャネル・宛先・操作で一意制約。複数ワーカーは条件付き更新で送信権を取得。`Queued → Sending → Sent / Failed / Unknown` を記録。未解決の宛先や再認可待ちは、送信する前の `Blocked` として扱う。ワーカーは配送直前に権限と連携状態を再確認。送信内容・送信主体・接続先を変更する場合は同一要求の再試行として扱わない。

| 操作 | 応答が失われた場合 |
|---|---|
| Sheets追記 | 操作IDとペイロードを照合。存在未確定でも無条件の再送を禁止 |
| Chat投稿 | `spaces/{space}/messages/client-…` で照合。再試行時は同一認証主体・宛先・本文・`requestId`・`messageId` を再利用。確定できない場合はUnknownを維持 |
| Gmail送信 | Unknown。人が照合する。Gmail読取権限の追加や自動再送を行わない |
| Drive作成、Docs・Slides複製 | 既知ID、親、操作の記録と照合し、既存ファイルから続行。別名で複製を繰り返さない |
| Calendar作成・更新 | 事前採番した予定IDで取得。変更競合はETagで検出し、先方の変更を上書きしない |

認証更新は主体ごとに排他。401・権限不足に対し利用者や接続先を切り替えない。流量はCloudプロジェクト・主体・API・操作種別・Chatのスペースで制御する。Sheetsの初期値は毎分240/プロジェクト、48/主体を読書別に設定し、Chatは同一スペースへの送信間隔を1.2秒以上にする。参照と重複排除可能な操作だけ最大3回の自動再試行。運用時は他システムの使用量とサーバーの応答に合わせて調整する。

監査ログには相関ID、操作、主体の内部参照、HTTP分類、Googleの理由コード、所要時間、試行数を残す。Googleのトークン、Webhook、メッセージ本文、リンクのクエリ、シートの値、ファイル、APIエラーの生文を残さない。長期停止からの復旧時は認可・変更ID・版を見直す。

## 8. 段階ごとの完成条件

| 段階 | 作るもの | 判定 |
|---|---|---|
| P0a | 認証分離、Sheets読取、定義保存、CLB画面、Chatの単独DM送信 | SheetsとChatが各単独で起動。本人・共用の権限差、DMなし、別会社、通信断を確認 |
| P0b | 専用表への追記、許可スペース、Extrasの通知プロファイル、メールとの併用 | 既存メールを壊さずChat単独でも通知。並べ替え後の読取、追記の照合、不正な宛先の拒否 |
| P1 | ManagedRowsの実証、Drive、Calendar、Gmail送信 | 管理表以外では編集不可。ファイル・予定・メールを二重作成しない。操作単位で承認 |
| P2 | Docs、Slides、Forms、Meet、Tasks、Directory | 顧客要件のある操作を個別に開放。追加スコープと責任者を明示 |
| 保留 | シート座標での上書き・消去、予定削除、Gmail下書き | 業務上の必要性、権限、復旧手順を確認するまで公開しない |

**実装への引き渡し。** 共通部とP0の自動試験を先に作り、P1以降の権限は最初の同意画面に含めない。実機確認結果はAPI・認証モード・ユーザー種別単位で公開する。今回の成果物は設計・検証用データで、配布可能なC#コネクタ実装は含まない。
