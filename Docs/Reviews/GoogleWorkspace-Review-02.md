# Elaphos Google Workspace コネクター　コードレビュー

2026年12月25日　対象 [main / ff45850](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/tree/ff4585006cc7d507cf3302d14bba0ce6e77c75e0)　.NET SDK 8.0.428

**共同編集する台帳への書き込みは、誤削除・誤更新への対策を入れてから公開するのが妥当です。** 既定の読み取り専用運用でも、下記 5・6 は一覧と集計の正しさに影響します。

## 判定と検証範囲

- 既存の `.Test` は Live を除く **285件すべて成功**。ビルドでは既存の `WriteTest.cs` 743行目に CS1998 が1件出ました。
- 追加の **8ケースすべてで問題を再現**。Sheets とメタ情報の7件は添付のテスト、Chat の1件は README の呼び出し例を使った確認です。いずれも同梱モックを使用しました。
- 実際の Google 環境、Selenium、Windows デザイナの画面操作は今回の検証範囲外です。リポジトリの既存ソースは変更していません。

行に一時的な目印を付け、行が並べ替えられたときに更新先を追跡する仕組みは有用です。影響が大きいのは、目印の行が消えた場合と、行以外の情報が変わった場合です。書き込みの 5xx を自動再送しない方針も維持してください。

## 1〜3　再送待ちの間に別の人が編集すると、書き込み先が変わる

**優先度　高**　 共通の原因は [GoogleClient.cs L173-183](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleClient.cs#L173-L183) と [GoogleClient.cs L222-240](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleClient.cs#L222-L240) にあります。送信先 URL と本文をループの前に決めており、HTTP 429 で待機してから同じ要求を送ります。待機中に表が変わっても、書き込み直前の照合には戻りません。同一プロセスのロックはブラウザーや別プロセスからの編集には効きません。

以下の3件ではモックが最終書き込みに一度だけ 429 を返します。8秒の待機をテスト用の処理に差し替え、その間に共同編集者が変更した状況を作ります。

| 番号 | 操作 | 待機中の変更 | 確認した結果 |
| --- | --- | --- | --- |
| 1 | 案件 000032 を削除 | 別の人が 000032 を削除 | 直下の 000033 も消えた。エラーは削除後に返る |
| 2 | 案件 000032 の状態を「完了」に更新 | B列の前に1列挿入 | 担当者 U01 が「完了」に変わり、成功扱いになった |
| 3 | 案件 000034 をタブ 101 に追加 | タブ 101 を改名し、タブ 102 に元の名前を付ける | タブ 102 に案件が入り、成功扱いになった |

### 1　削除後にエラーを返しても、別の行は戻らない

[GoogleSheetsConnector.cs L232-256](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnector.cs#L232-L256)、[GoogleSheetsConnection.cs L726-764](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L726-L764)、[WriteTest.cs L362-372](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test/WriteTest.cs#L362-L372)

既存のテストも、元の行が消えると次の行まで消える挙動を確認しています。削除の要求は行番号を使用します。元の目印が行とともに消えると、同じ ID の目印を再作成できるため、行移動を検出する仕組みが効きません。[GoogleSheets.md L179-186](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Docs/GoogleSheets.md#L179-L186) の「約0.3秒」という説明には、リトライ待ちが含まれていません。分単位の 429 では、待機が通常およそ4秒、8秒、16秒と続きます。

**修正案**　共同編集する台帳では Elaphos の論理削除を推奨します。物理削除は追加・更新と別の設定にして、明示的に許可した場合に限ります。許可しても、429 の後は目印とキーを再確認し、消えていれば何も削除しません。最終確認から削除実行までの競合はこれだけでは解消できません。既存の誤削除テストは「000033 が残る」を合格条件に変更します。

### 2　行の目印が追跡するのは行だけ

[GoogleSheetsConnector.cs L188-204](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnector.cs#L188-L204)、[GoogleSheetsConnection.cs L680-693](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L680-L693)

確認時点の列順で A 列からの配列を作るため、後から列が増えると元の D 列が別の項目になります。再試行時には見出し・キー・書き込み対象セルを再照合し、変更があれば競合として中止します。最終照合後の変更に備え、列構成を変更できる時間や担当者を限定する運用上の制約も明記してください。

### 3　タブ ID を検査した後、追記時にはタブ名だけを使用

[GoogleSheetsConnector.cs L129-132](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnector.cs#L129-L132)、[GoogleSheetsConnection.cs L516-526](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L516-L526)

`values:append` の A1 記法は名前で対象を選びます。応答の `updatedRows == 1` では書き込み先の ID を保証できません。再送時にはタブ ID・見出し・重複キー・件数を読み直し、ID が変わっていた場合を含め、元の前提が崩れていれば中止します。タブ ID を指定できる `AppendCellsRequest` を検討する場合は、途中に空行のある台帳で追記位置が変わるため、既存の挙動との整合を確認してください。

**共通の修正方針**　位置に依存する Sheets の書き込みは、低レベルの HTTP 処理から無条件に再送しない設計にします。暫定対応は、429 で処理を打ち切って再操作を案内する方法です。自動再試行を残すなら、明確に未処理と分かる場合に限り、再検証からやり直します。書き込み結果が不明な場合の自動再送は避けます。

参考　[values.append](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/append) ・ [AppendCellsRequest](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/request#AppendCellsRequest) ・ [DeleteDimensionRequest](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/request#DeleteDimensionRequest)

## 4　上限ちょうどで追加すると、その後は同じ設定で表を開けない

**優先度　高**　[GoogleSheetsConnector.cs L126-139](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnector.cs#L126-L139)、[GoogleSheetsConnection.cs L475-497](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L475-L497)

`MaxRows=3`、既存3件の表で、異なるキーの4件目を追加します。追加時は重複だけを確認して追記します。次の読み出しで上限超過となり、一覧だけでなく、事前に全行を読む更新・削除も失敗します。復旧にはシート上で行を減らすか、設定の上限を引き上げる必要があります。

**修正案**　書き込みロック内で `sheet.Rows.Count >= MaxRows` なら、追記要求を送る前に上限を伝えます。見出し・未使用行を含む物理行数は判定に使いません。上限の1件手前からの追加、上限ちょうどでの追加拒否、拒否後の更新・削除も確認してください。

## 5　数式が混ざる列で、手入力された金額が一覧と集計から漏れる

**優先度　高**　[GoogleSheetsConnection.cs L257-275](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L257-L275)、[GoogleSheetsConnection.cs L339-346](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L339-L346)、[GoogleSheetsConnection.cs L458-497](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L458-L497)、[GoogleSheets.md L140-144](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Docs/GoogleSheets.md#L140-L144)

金額列の E2 に数式を置き、E5 に 50,000 を手入力し、A5 のキーを空欄にします。数式があると列全体が読み取り専用になります。この情報を未使用行の判定にも使うため、5行目を無視して正常終了します。利用者が入力漏れに気付けません。

**修正案**　列全体の書き込み保護は維持します。未使用行の判定では各セルの `userEnteredValue` と `effectiveValue` を見て、直接入力された数値・文字などがあればキーの存在を確認します。チェックボックスの FALSE、数式、配列数式の展開先だけの行は従来どおりスキップします。型推定と通常読取の双方で判定を揃えます。

参考　[Google Sheets の CellData](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/cells#CellData)

## 6　行数取得の直後に行が挿入されると、末尾の案件が欠ける

**優先度　高**　[GoogleSheetsConnection.cs L402-407](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L402-L407)、[GoogleSheetsConnection.cs L458-462](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnection.cs#L458-L462)

余白のない、見出しと案件3件の計4行のタブを使います。シート情報の取得直後、2行目に空行を挿入すると、末尾の 000033 が5行目へ移動します。要求範囲は取得済みの `1:4` のままで、一覧には2件だけが返ります。処理の前後ともに存在した案件が欠けるため、集計やキー重複チェックにも影響します。

**修正案**　`spreadsheets.getByDataFilter` の `gridRange` でタブ ID と開始行を指定し、終端を省略する方法を検討します。取得時のフィールドにタブ情報を含めれば、通常読取の API 呼び出しを減らせる可能性もあります。現行の取得方法を維持するなら、セル取得時にも総行数を返させ、範囲を超えた場合は再読取か競合エラーにします。

参考　[getByDataFilter](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/getByDataFilter) ・ [GridRange](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/other#GridRange)

## 7　対象タブ未設定のままメタ情報を更新すると以前の定義が消える

**優先度　中**　[GoogleSheetsConnectionSettings.cs L151-175](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnectionSettings.cs#L151-L175)、[GoogleSheetsConnectionSettings.cs L189-208](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsConnectionSettings.cs#L189-L208)、[GoogleSheetsMetadataFile.cs L95-109](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleSheetsMetadataFile.cs#L95-L109)、[GoogleWorkspaceDesignerInitializer.cs L146-155](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer/GoogleWorkspaceDesignerInitializer.cs#L146-L155)

2表を保存した後に `Sheets=,,` で更新すると、対象0件で検証を通過し、既存ファイルが空の表一覧に置き換わります。手修正した `KeepType` も失われます。影響するのはデザインのメタ情報です。Google 上のセルは変わりません。

**修正案**　設定検証で対象0件をエラーにし、更新処理でも既存定義を空にする前に止めます。失敗後も元のファイルの内容が同じことを検証します。

## 8　Chat の README サンプルを繰り返すと2件目が届かない

**優先度　中**　[README.md L97-106](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/README.md#L97-L106)、[GoogleChatNotifier.cs L169-179](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleChatNotifier.cs#L169-L179)、[GoogleChatNotifier.cs L209-227](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server/GoogleChatNotifier.cs#L209-L227)、[LiveChatTest.cs L62-73](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test/Live/LiveChatTest.cs#L62-L73)

同じ DM に案件 000031 と 000032 のリンクを順に送り、README のとおり毎回 `RequestId` を発行して `MessageId` に固定値を渡しました。既存投稿の照合が成功し、2回とも `Sent` になりますが、投稿は最初の1件だけです。これは同じ通知の二重送信を防ぐ仕様とサンプルの組み合わせで起こります。Extras のメンション通知は通知ごとに ID を組み立てています。

**修正案**　README と [GoogleChat.md L90-98](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/blob/ff4585006cc7d507cf3302d14bba0ce6e77c75e0/Docs/GoogleChat.md#L90-L98) の例で、通知ごとに ID を生成します。送信をやり直す場合には保存した同じ ID を使います。

```csharp
// 1 通の通知につき一度だけ発行し、再送時にも使えるように保存する。
var id = Guid.NewGuid();
var notification = new GoogleChatNotification(
    new ChatDirect(userResourceName), topic, link, id, $"client-{id:N}");
var result = await notifier.SendAsync(notification);
```

参考　[Google Chat messages.create の requestId と messageId](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces.messages/create)

## 再現テスト

添付の `GoogleWorkspaceReviewTests.cs` を `Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test/` に置き、リポジトリ直下で実行します。モックと一時ディレクトリだけを使います。項目 1〜7 は修正後に満たしたい条件をアサートしているため、対象コミットでは失敗します。項目 8 はサンプルの使い方に対する指摘なので、別途確認しました。

```sh
dotnet test Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test -m:1 --filter "FullyQualifiedName~GoogleWorkspaceReviewTests"
```

### Chat のサンプルを確認する方法

同じテストクラスに次のメソッドを追加します。固定 ID のままでは 2 回とも同じ `MessageName` になり、投稿数は 1 件です。上記の修正例に合わせて通知ごとに ID を変えた場合の期待値は 2 件です。

```csharp
[Test]
public async Task 同じ宛先へ別案件のリンクを送る()
{
    await using var h = await MockHarness.StartAsync();
    var notifier = h.CreateNotifier();
    foreach (var key in new[] { "000031", "000032" })
    {
        var result = await notifier.SendAsync(new GoogleChatNotification(
            new ChatDirect("users/100000000000000000001"), "点検記録でメンションされました",
            new Uri("https://app.example.com/Main/Project/" + key),
            Guid.NewGuid(), "client-mention-0001"));
        TestContext.WriteLine($"{key} {result.Status} {result.MessageName}");
    }
    Assert.That(h.Mock.Messages, Has.Count.EqualTo(2));
}
```
