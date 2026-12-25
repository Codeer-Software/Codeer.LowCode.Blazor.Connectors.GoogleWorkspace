# Google Workspace コネクター リリース前レビュー (1 回目) の指示書

対象: `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace` の `main` (ff45850)。`.Server`・`.Extras`・`.Designer` を通読した結果です。

- 項目は 5 つです。1 は公開の前に必ず済ませます。2〜5 も今回のリリースに入れます
- 進め方はリポジトリの決まりのとおりです: 前提と違う所は **コード・モック・文書の 3 か所** で直す / モックを実物に合わせたら `MockShapeTest` に足す / 実測は `Docs/VerifiedBehavior.md` と `Docs/Details/TestResults.md` に書く / 実物の ID・鍵・利用者の ID を書かない
- 直し終わったら `.Test`・SeleniumTest・DesignerTest・Live を流し、項目の番号ごとに「何を確かめ、どう直したか」を返してください

## 1. アポストロフィつきで入力したキーの行の更新・削除 (実測 → 必要なら修正)

**何が心配か**

更新・削除は、目印の行を `values:batchGetByDataFilter` (`valueRenderOption=FORMULA`) で読み、キーが読んだときのままかを確かめます (`GoogleSheetsConnector.CheckAnchoredRowAsync`。比較は `SheetsValues.Compare(current, key)`)。
スプレッドシートの画面で、先頭の 0 を残すために `'001` と打ったセルは、値は `001` (文字) ですが、`FORMULA` の読み方ではアポストロフィつきの `'001` で返る、という話があります (レビューした側の記憶で、確かめていません)。
そうなら、そのキーの行は、更新も削除も毎回 `Conflict` (`The rows of table … were moved while writing`) になります。
`Docs/VerifiedBehavior.md` の `FORMULA` の実測は `=` で始まる文字だけで、この形の記録がありません。Live のキーは `clb-live-` で始まるので、通っていません。

**実物で見ること** (検証用のブック。`values:batchGetByDataFilter` の `FORMULA` と、グリッドの `effectiveValue`・`userEnteredValue` の両方を控える)

| セルの入れ方 | 見ること |
|---|---|
| 画面で `'001` と打つ | `FORMULA` で返る文字 (`001` か `'001` か) |
| 画面で `'=abc` と打つ | 同じ |
| 画面で `'abc` と打つ (数にも数式にも見えない文字) | 同じ |
| `RAW` で `001` を書く (コネクターの追加と同じ書き方) | 同じ |
| `RAW` で `'001` を書く (アポストロフィも値のうち) | 同じ。上の「画面で `'001`」と見分けられるか |
| 書式を「書式なしテキスト」にした列に、画面で `001` と打つ | 同じ |

そのうえで、キーの列に画面で `'001` と打った行を、コネクター (Live か Example の画面) から更新・削除して、通るかを見ます。書く列の側 (キーでない文字の列が `'=abc`) の更新も 1 回通します (`CheckAnchoredRowAsync` の数式の見分けが、アポストロフィつきの値をどう扱うか)。

**直し方** (アポストロフィつきで返る形が 1 つでもあったとき)

- キーの確かめを、`FORMULA` で返った文字そのものでなく、「タブを読んだときの値 (`effectiveValue`) と同じ行か」で決まる形にします。更新は `readRow` を持っているので、いまの「タブを読んだときの値と同じ文字なら、数式でなく文字」と同じ考え方を、キーにも当てます。削除は `readRow` を渡していないので、渡します (見出しの読み直しは、いまのとおり更新だけ)
- 実測で分かった返り方に合わせて決めてください。アポストロフィを機械的に 1 つ落とすだけの直しは、`RAW` で書いた `'001` (アポストロフィも値) と取り違えないかを、上の表の結果で確かめてからにします
- モックの `FORMULA` の返し方を実物に合わせ、`MockShapeTest` に足します。`WriteTest` に、アポストロフィつきで入力したキーの行の更新・削除を足します。Live にも 1 件足します (読み出しの回数を増やしすぎない)

**返り方が `001` (アポストロフィなし) だけだったとき**: コードは直さず、実測を `VerifiedBehavior.md`・`TestResults.md` に書き、モックと `MockShapeTest` がその形になっていることだけ確かめます。

## 2. 表の右に列を足されても、読み出しを止めない

**いま**: `GoogleSheetsConnection.ReadTableAsync` は、見出しの行がメタ情報の列と完全に同じでなければ例外にします。利用者がタブの右の端に列を 1 つ足しただけで、その表の読み出し (その表にリンクしている一覧も) が、メタ情報を更新してデプロイし直すまで全部止まります。

右に足された列は、どの処理にも影響しません: 読み出しは列を位置で読み (`column.Index`)、追加は定義の列の数だけの 1 行を足し、更新は A 列からの定義の列の数だけを書きます。更新の前の確かめ (`IsSameHeader`) は、もう「定義より右の列は見ない」になっています。

**直し方**

- `ReadTableAsync` の見出しの照合を、「定義の列が、A 列から同じ並びで有ること」にします (見出しの行が定義より長いのは通す。定義の範囲の中の追加・削除・名前の変更・入れ替えは、いまのとおり例外)
- 足された列は、メタ情報を更新するまでアプリからは見えません (読まない・書かない)。それだけです
- 見出しのセルのエラーの確かめ (`ThrowIfHeaderError`) は、定義の列の範囲だけを見る形になります (定義より右のエラーのセルは、表の外)。「見出しの最後の列がエラーになって、黙って表から落ちる」のを防ぐ確かめは、メタ情報の更新 (`InferColumnsAsync`) の側に残します
- テスト: `ReadTest` に「右に列を足しても読める・追加と更新が正しい列に入る」を足し、いまの「列を足すと例外」のテストは、定義の範囲の中への挿し込みに直します。SeleniumTest の画面の文言のテストに影響があれば合わせます
- 文書: `Docs/GoogleSheets.md`・`Source/…Designer/SpecDocs/GoogleSheets.md`・`CLAUDE.md` の「読み出し」の、見出しが違えば例外、の記述を直します
- 実物でも 1 回、右に列を足したタブの読み出し・追加・更新を通します

## 3. タブ 1 つの読み出しを、要求 1 つにする (実測 → 通れば切り替え)

**いま**: タブを読むたびに、`GetSheetsAsync` (タイトル・行数・固定した行の数) とグリッドの読み出しの 2 つを送ります。読み出しの割り当ては 1 分に 60 回なので、アプリの利用者の全員を合わせて、一覧の表示が 1 分に 30 回 (リンクのある一覧は 15 回) で 429 になります。更新・削除も、読み出しを 3 つ使います。

**見ること**: `POST v4/spreadsheets/{id}:getByDataFilter` に、`dataFilters: [{gridRange: {sheetId, startRowIndex: 見出しの行 - 1}}]` と、いまの 2 つの要求の項目を合わせた `fields` (`sheets(properties(sheetId,title,sheetType,gridProperties(rowCount,frozenRowCount)),data(startRow,startColumn,rowData(values(…))))`) を渡して、

1. タブの性質とセルが 1 つの応答で返るか (範囲をタイトルで書かないので、タイトルを先に引かなくてよい)
2. 応答の形が、いまのグリッドの読み出しと同じか (`startRow`・`startColumn`・省かれる末尾の行とセル・gzip の大きさ)
3. 無い sheetId・グラフのタブ (セルのタブでない) を指したときの応答
4. 読み出しの割り当てを 1 回ぶんだけ使うか
5. `spreadsheets.readonly` のスコープで通るか (POST だが読むだけ。`AllowWrite=false` の接続が読めなくなってはいけない)

**直し方** (1〜5 が通ったとき)

- `ReadTableAsync` と `InferColumnsAsync` のタブの読み出しを、この 1 つの要求にします。読むだけの要求なので、いまの読み出しと同じにやり直します (`isRead: true`)
- 無いタブ・セルのタブでないタブの例外の文言と種類 (`NotFound`・`NotSupported`) は、いまのままにします
- 割り当ての数え方が変わるので、`CLAUDE.md`・`Docs/GoogleSheets.md` の「読み出し 1 回はタブ 1 つにつき要求 2 つ、更新 1 回は読み出し 3 つ…」を直します
- モックにこの口を足し、`MockShapeTest` に実測の形を足します。`ConnectionTest`・`ReadTest` の、送った要求を数えているテストを直します

通らない所があったら、切り替えずに、見た結果を `VerifiedBehavior.md` に書いて返してください (5 が通らないときは、ここで止めます)。

## 4. リクエストごとの、鍵のファイルの読み込みと RSA の取り込みをやめる

**いま**: ホストは、リクエストごとに `GoogleSheetsConnection.FromDataSources` を呼びます (Example の `DataService` は Scoped で、コンストラクタで呼ぶ。README の使い方も同じ形)。`FromDataSources` は、データソースごとに `settings.Validate()` と `settings.GetIdentityKey()` を呼び、どちらも `CreateServiceAccount()` で、鍵のファイルを読んで `RSA` に取り込みます。
リクエスト 1 つにつき、ファイルの読み込みと RSA の取り込みが 2 回ずつ走り、作った `RSA` は破棄されません (Google のデータソースを使わないリクエストでも)。

**直し方**

- `FromDataSources` の中で、データソースの (名前・接続文字列・鍵のファイルを使うなら、そのファイルの更新日時と大きさ) が前に見たものと同じなら、検証も鍵の読み込みもせずに、前の接続を返します (`GoogleSheetsMetadataFile` が App.zip の差し替えを日時と大きさで知るのと同じ考え方)。鍵のファイルを差し替えたら、いまと同じく別の接続になること
- 誤った設定を、正しい設定で作った接続に相乗りさせない、といういまの性質は残します (接続文字列が違えば、検証からやり直す)
- 検証と見分けのために作って使い終わった `GoogleServiceAccount` の `RSA` は破棄します (接続が持つものだけ残す)
- テスト: `SettingsTest` か `ConnectionTest` に、「同じ設定で 2 回呼んでも鍵のファイルを読み直さない」「鍵のファイルを差し替えると別の接続になる」を足します
- デザイナの側 (`GoogleWorkspaceDesignerInitializer.ReadSettings` → `FromDataSources`) も同じ口を通るので、デザインチェックのたびの読み込みも無くなります。DesignerTest で、接続文字列を直した後に誤りの案内が消えることを確かめます

## 5. メタ情報のファイルを使わない構成の、見出しが変わったときの案内

**いま**: `GoogleSheetsConnector` の `metadataFile` が null のとき、表の定義は最初の 1 回だけスプレッドシートから作り、接続が生きている間持ち続けます (`GoogleSheetsConnection._definitions`)。見出しを変えた後は、アプリを起動し直すまで読めません。
ところが、そのときの例外の文言 (`ReadTableAsync`) は「Update the Google Sheets metadata in the designer (and deploy the design again)」で、この構成では当てはまりません。

**直し方**

- 見出しが定義と違ったときに、スプレッドシートから作った定義 (`_definitions` のもの) なら、その表の定義を捨てて、次の読み出しで作り直します (起動し直さなくてよくする)。その読み出し自体は、いまのとおり例外で終えます (同じ要求の中で、読んだ後に定義を替えない)。文言は、この構成では「もう一度読み直す」案内にします
- メタ情報のファイルから作った定義のときは、いまの文言のままです
- テスト: `ReadTest` (メタ情報のファイルなしの構成) に、見出しを変える → 1 回目は例外 → 2 回目は新しい見出しで読める、を足します
- `GoogleSheetsConnector` のコンストラクタの doc コメント (「null なら表ごとに最初の 1 回、スプレッドシートから作る」) に、作り直す条件を足します

## 返すもの

- 項目 1〜5 のそれぞれについて: 実測の結果 (1・3)・直した所 (コード / モック / 文書)・足したテスト
- 流したテストの件数と結果 (`.Test`・SeleniumTest・DesignerTest・Live)
- 直している途中で、この指示書の前提と違う所が見つかったら、直さずに、その所と見た結果を先に返してください
