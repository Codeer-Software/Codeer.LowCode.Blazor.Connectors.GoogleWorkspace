# Elaphos Google Workspace コネクター追加調査 REQ-01

2026年12月16日（日本時間）　Google Sheets API v4・Google Chat API v1・サービスアカウント認証

**ソースの範囲**　[対象リポジトリ](https://github.com/Codeer-Software/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace/tree/b4cc1ea) の main 指定版 b4cc1ea は、公開ページ・個別ファイルの取得ができず未読。コードの前提は依頼書と指示書の 4 章による。現行はグリッド読取、見出し行指定の追記、書込時だけ作るPROJECT目印、数値metadataIdでの更新として評価した。

## 1　実装への反映順

|優先|いま決められること|確かめてから有効にすること|
|---|---|---|
|1　誤削除（28・31・32・68・69・72）|行削除は数値位置指定。事後の目印消失は削除対象の事前条件にならない。|UI操作別のキー追従、消失時のGET、同時編集時の判定|
|2　部分更新（29・30・66・67・71・73）|複数一致は全範囲更新。目印の作成単位は1行。|途中nullの式・書式保持、0件応答、中断後の識別|
|3　追記（19〜26）|見出し行から表を探す公式例あり。冪等キーなし。|空行や注記がある表、同時追記と応答喪失時の照合|
|4　読取（2・12・35・61〜65）|グリッドはreadonly可。目印の取得は別のスコープ要件。|ゼロと空の省略、推定マスク、10万セルの時間とサイズ|
|5　通知（46〜55）|既存DM、数値ID、非対話設定、同一要求IDの契約あり。|組織内の追加、重複エラーとカスタムID再取得|

**証拠の範囲**　実測は0件。Googleの対象APIには送信していない。応答全文は自作せず、公式例の必要部分のみ示す。公式はGoogleの一次資料、公式例は掲載された要求・応答、報告は第三者の観察、推測は本稿の推論。REST Client資料は操作仕様に限る。資料の記載なしは参照範囲で保証を見いだせない意味で、動作しないという判定ではない。

**集計基準**　判定は各小問の可否と前提の適合性を示す。依頼の主要な挙動が契約で定まるものを資料で決着とし、単にHTTP全文が未採取という理由だけでは保留にしない。複数の論点に動作上の未決部分が残る項目は全体を保留。33は容量で前提が成立しないため資料決着とした。有限回の試行では一貫性・保持期間・不発生を保証できない。

## 2　項目ごとの回答

[A ブック](#A) ｜ [B 値](#B) ｜ [C 追記](#C) ｜ [D 行操作](#D) ｜ [E 認証](#E) ｜ [F Chat](#F) ｜ [G 共通](#G) ｜ [H 現行](#H) ｜ [差異](#diff) ｜ [準備](#prep) ｜ [資料](#refs) ｜ [集計](#sum)


<a id="A"></a>

## A　ブックとタブ

### 条件による｜1　ブックの部分取得
決着: 実測が要る (キットの要求 A01a〜A01b)

資料　マスクの構文と全フィールドは定義済み。公式例は別マスクであり、指定ブックの応答全文は資料に記載なし。 〔[3](#s3)・[4](#s4)・[27](#s27)〕

実装上の意味　GetSheetsAsync　一覧用と旧指定の全文・列数が判断材料。

### 条件による｜2　ゼロの省略
決着: 実測が要る (キットの要求 A02a)

資料　sheetIdは非負。先頭が必ず0という規定も、0を一律に省略する規定もない。rowCountは確保行数、startRowIndexは範囲の先頭で意味が違う。 〔[3](#s3)・[5](#s5)・[66](#s66)〕

|対象|判定|根拠・確認点|
|---|---|---|
|sheetId|条件による|0と欠落の区別、タブ順変更後もIDを記録|
|rowCount|確認できず|空のタブでも確保行数を読む。0の入力を強制しない|
|startRowIndex|確認できず|LabのA1:B1結合で0起点を観察。GridData.startRowとは別|

実装上の意味　GetSheetsAsync　0と非0のID、結合の開始位置、行数の有無が判断材料。

### 条件による｜3　タブの同一性
決着: 実測が要る (キットの要求 A03a〜A03b)

資料　改名でIDは不変。削除再作成と複製では新しいシートを生成し、同じブックで既存IDの重複不可。削除済みIDの再利用と別ブックへの対応保証は資料に記載なし。 〔[5](#s5)・[16](#s16)〕

|対象|判定|根拠・確認点|
|---|---|---|
|改名|前提どおり|同一ID|
|同名再作成|条件による|新規オブジェクト、旧ID再利用は不明|
|タブ複製|条件による|同じブックの同時存在なら別ID|
|ファイルコピー|確認できず|ブックをまたぐID継承は不明|

実装上の意味　GetSheetsAsync　改名前後・再作成・複製・ファイルコピーのID対が判断材料。

### 違う (実際はこう)｜4　数値IDでの取得
決着: 資料で決着

資料　getとbatchGetのrangeはA1またはR1C1。数値ID直接指定なし。batchGetByDataFilterのgridRangeはsheetIdを取る。許可はdrive、drive.file、spreadsheetsの3つ。readonlyのみでは利用条件外。 〔[10](#s10)・[11](#s11)・[19](#s19)・[23](#s23)〕

|対象|判定|根拠・確認点|
|---|---|---|
|get・batchGet|前提どおり|A1またはR1C1の文字列|
|gridRange|前提どおり|sheetIdだけならそのシート、行番号も指定可能|
|readonly|違う|DataFilter取得は許可一覧外|

実装上の意味　ReadGridAsync　数値IDによる取得とreadonlyの組合せはスコープ外。

### 条件による｜5　記号を含むタイトル
決着: 実測が要る (キットの要求 A05a〜A05b)

資料　外側の単引用符は必須。公式例は内部の単引用符を一重で掲載。二重化の受理保証は資料に記載なし。日本語・絵文字をUTF-8でパス要素に符号化した要求を以下に示す。 〔[2](#s2)〕

比較用の要求例　`'O''Brien !東京🦌'!A1` → `%27O%27%27Brien%20%21%E6%9D%B1%E4%BA%AC%F0%9F%A6%8C%27%21A1`

比較用の要求例　`'O'Brien !東京🦌'!A1` → `%27O%27Brien%20%21%E6%9D%B1%E4%BA%AC%F0%9F%A6%8C%27%21A1`

実装上の意味　ReadGridAsync　一重と二重のHTTP結果・取得元タイトルが判断材料。

### 確認できず｜6　非共有・不存在・ゴミ箱
決着: 実測が要る (キットの要求 A06a〜A06c)

資料　各状態に対する403と404の固定対応、status・messageの実文は資料に記載なし。ゴミ箱と削除済みは別条件。 〔[4](#s4)・[49](#s49)〕

|対象|判定|根拠・確認点|
|---|---|---|
|未共有|確認できず|共有前後で同一ID|
|不存在|確認できず|試験用の消失済みID|
|ゴミ箱|確認できず|所有者が入れた直後と復元後|

実装上の意味　ReadGridAsync　3状態のHTTP・status・伏せたmessageが判断材料。

<a id="B"></a>

## B　値の読み出し

### 条件による｜7　タブ全体と空白
決着: 実測が要る (キットの要求 B07a)

資料　ValueRangeは末尾の空行・空列を除外。注記があればその位置までが対象。途中の空セル・全空行の具体的JSONは資料に記載なし。 〔[9](#s9)・[10](#s10)〕

|対象|判定|根拠・確認点|
|---|---|---|
|終端|前提どおり|行末・表末の空白を除外|
|途中|確認できず|空文字・空配列・欠落の位置|
|注記|条件による|範囲に含めた場合は非空値として対象|

実装上の意味　ReadGridAsync　行数、配列長、空行・注記の位置が判断材料。

### 条件による｜8　JSONの型
決着: 実測が要る (キットの要求 B08a)

資料　書式を除いた計算値。標準チェックは真偽、カスタムは設定値。通貨・比率は元の数値。文字TRUEは文字。実データでの混在順は資料に記載なし。 〔[7](#s7)・[9](#s9)・[24](#s24)・[25](#s25)〕

|対象|判定|根拠・確認点|
|---|---|---|
|数値・通貨・割合|前提どおり|12.5、通貨100、25%なら0.25（計算例）|
|日時・時刻・経過|前提どおり|2026-12-14は46370、9:30は9.5/24、25時間は25/24（計算例）|
|チェック|条件による|標準はtrue/false、文字入力は文字列TRUE、カスタムは設定値|

実装上の意味　InferColumnsAsync　H列の型と日付・時刻・割合の数値が判断材料。

### 前提どおり｜9　ゼロ埋め
決着: 資料で決着

資料　文字000031は両モードとも文字の000031。数値34は未整形では数値34、表示形式000000の整形後は文字000034。表示値だけではキーの保存型が消える。 〔[25](#s25)・[67](#s67)〕

実装上の意味　InferColumnsAsync　表示キーと保存キーの一意性は別。

### 条件による｜10　数値の精度
決着: 実測が要る (キットの要求 B10a)

資料　格納型doubleには任意精度整数の保証がない。字句の指数表記や15桁境界の丸め規則は資料に記載なし。 〔[7](#s7)・[9](#s9)〕

実装上の意味　InferColumnsAsync　入力原文と応答本文の数値トークンが判断材料。

### 条件による｜11　空文字・空白・未入力
決着: 実測が要る (キットの要求 B11a〜B11b)

資料　入力式はuserEnteredValue.formulaValue、空白文字はstringValueで識別。未入力は入力値なし。値だけでは空文字の由来を復元できない。 指定条件での応答例は資料に記載なし。 〔[6](#s6)・[7](#s7)・[25](#s25)〕

|対象|判定|根拠・確認点|
|---|---|---|
|空文字式|前提どおり|入力のformulaValueを参照|
|空白のみ|前提どおり|入力のstringValueを空白ごと比較|
|何もないセル|条件による|入力値欠落と配列の欠落を分ける|

実装上の意味　InferColumnsAsync　3セルの入力値・計算値・省略が判断材料。

### 条件による｜12　エラーと文字列
決着: 実測が要る (キットの要求 B12a〜B12b)

資料　effectiveValueのerrorValueとstringValueは別の型。valuesのエラー文字列への変換は資料に記載なし。同じ表示でもグリッドには種別がある。 〔[6](#s6)・[7](#s7)・[25](#s25)〕

実装上の意味　InferColumnsAsync　3種のエラーと文字の型・全文が判断材料。

### 条件による｜13　数式の起点と展開先
決着: 実測が要る (キットの要求 B13a〜B13c)

資料　FORMULAは式を返し、入力式はformulaValue。先頭が等号の文字列もあり得る。配列の展開先に同じ式がある保証は資料に記載なし。 〔[6](#s6)・[7](#s7)・[25](#s25)〕

実装上の意味　InferColumnsAsync　起点・展開先・等号文字の入力値が判断材料。

### 条件による｜14　表示形式と推定
決着: 実測が要る (キットの要求 B14a)

資料　NUMBER_FORMAT_TYPE_UNSPECIFIED、TEXT、NUMBER、PERCENT、CURRENCY、DATE、TIME、DATE_TIME、SCIENTIFIC。既定のeffectiveFormatは省略。自動認識の日付が必ずDATEとなる保証はない。 〔[6](#s6)〕

実装上の意味　InferColumnsAsync　自動日付と既定書式のtype有無が判断材料。

### 条件による｜15　日付と時刻
決着: 実測が要る (キットの要求 B15a)

資料　0は1899-12-30、小数は1日の割合。公式はtimeZoneに基づくと説明。固定値の設定変更後の不変性、秒以下の桁保証は資料に記載なし。 〔[7](#s7)・[24](#s24)・[67](#s67)〕

|対象|判定|根拠・確認点|
|---|---|---|
|基準日|前提どおり|0は1899-12-30|
|精度|条件による|秒は1/86400日、ミリ秒は1/86400000日。十進での完全一致は未保証|
|タイムゾーン|確認できず|固定値とNOWなどの式を別々に比較|

実装上の意味　InferColumnsAsync　固定日時と再計算式を分けた時差・ミリ秒が判断材料。

### 確認できず｜16　結合・非表示・フィルター
決着: 実測が要る (キットの要求 B16a〜B16b)

資料　結合範囲と非表示属性はグリッド側の情報。values.getには表示行のみの指定がない。結合の残りや各非表示行の出力保証は資料に記載なし。 〔[5](#s5)・[10](#s10)〕

|対象|判定|根拠・確認点|
|---|---|---|
|結合|確認できず|左上と残りを同時に取得|
|行・列の非表示|確認できず|非表示前後で同じ範囲|
|フィルター|確認できず|フィルター対象キーの有無|

実装上の意味　InferColumnsAsync　結合内の全座標と非表示キーの残否が判断材料。

### 条件による｜17　一括取得の規模
決着: 実測が要る (キットの要求 B17a)

資料　2MBは推奨ペイロード、180秒は処理制限。1応答の行数・セル数・バイト上限と所要時間は資料に記載なし。行区間の比較条件は64参照。 〔[10](#s10)・[14](#s14)・[15](#s15)〕

実装上の意味　ReadTableAsync　10万セルの本文バイト・経過時間が判断材料。

### 確認できず｜18　読み取りの一貫性
決着: 実測が要る (キットの要求 B18a)

資料　更新の原子性から読み取りの時点固定は導けない。資料に記載なし。異なる世代の混在は反例になるが、観測できなくても保証にはならない。 〔[10](#s10)・[14](#s14)・[18](#s18)〕

実装上の意味　ReadTableAsync　同時編集時に先頭・末尾の世代が混ざるかが判断材料。

<a id="C"></a>

## C　追記

### 条件による｜19　追記結果
決着: 実測が要る (キットの要求 C19a〜C19b)

資料　公式例は2行4列。tableRangeは追記前の表、updatesは追記先。nullと空文字を含む場合のupdatedCells算定は資料に記載なし。 〔[12](#s12)・[65](#s65)〕

|対象|判定|根拠・確認点|
|---|---|---|
|updatedRange|前提どおり|更新先。tableRangeは更新前|
|updatedRows・updatedColumns|条件による|公式例は2行4列、対象の疎な1行は別|
|updatedCells|確認できず|nullと空文字の寄与を比較|

実装上の意味　AppendAsync　4更新指標と書き戻し内容が判断材料。

### 条件による｜20　見出し指定と表検出
決着: 実測が要る (キットの要求 C20a〜C20e)

資料　公式例はSheet1!A1:E1でA1:D2を検出しA3:D4に追加。論理表の起点列に続くため、タブ最終非空行の次とは限らない。複雑な表の探索順は資料に記載なし。 〔[12](#s12)・[65](#s65)〕

|対象|判定|根拠・確認点|
|---|---|---|
|見出しのみ|前提どおり|公式例〔65〕で2行目を含む表を検出|
|中間の全空行|確認できず|上側の表の末尾か下側までか|
|離れた注記|確認できず|注記の前後と行移動|
|結合・見出しなしJ|確認できず|片方だけ残して比較|
|Aのみ空|確認できず|Bの印が表に含まれるか|
|既存値の保護|条件による|INSERT_ROWSは行挿入。論理的な途中挿入の排除までは保証しない|

実装上の意味　AppendAsync　空行・注記・結合・J列・A欠落別のtableRangeとupdatedRangeが判断材料。

### 前提どおり｜21　挿入と上書き
決着: 資料で決着

資料　INSERT_ROWSは新規行を挿入。OVERWRITEは書込先の既存データを上書きし得る。シート末尾で必要なら後者でも行や列を追加。表の検出位置とは別の仕様。 〔[12](#s12)〕

|対象|判定|根拠・確認点|
|---|---|---|
|INSERT_ROWS|前提どおり|行挿入|
|OVERWRITE|前提どおり|書込先を上書き|
|末尾|前提どおり|必要な行・列を追加|

実装上の意味　AppendAsync　行挿入と表末尾の判定は独立。

### 前提どおり｜22　RAWの型
決着: 資料で決着

資料　文字はそのまま。000034、=1+1、日付文字、TRUE文字は文字で、自動解析や引用符追加を前提にしない。数値・真偽は同型。nullは飛ばし、空文字は空にする。新規空セルでは外見が同じでも既存値への作用が異なる。 〔[9](#s9)・[26](#s26)・[65](#s65)〕

|対象|判定|根拠・確認点|
|---|---|---|
|文字・数値・真偽|前提どおり|RAWで入力型維持|
|既存セル|前提どおり|nullは変更なし、空文字は空にする|
|新行|条件による|元が空なら同じ外見。継承や式展開は別|

実装上の意味　AppendAsync　RAWでも送信元のJSON型で保存結果が変わる。

### 条件による｜23　日付の保存
決着: 実測が要る (キットの要求 C23a〜C23b)

資料　RAW数値と日付書式の組合せで日付表示。USER_ENTEREDは画面入力と同じ解析で、日付解釈は地域依存、等号は式になり得る。前行の書式継承保証は資料に記載なし。 〔[24](#s24)・[26](#s26)・[67](#s67)〕

|対象|判定|根拠・確認点|
|---|---|---|
|RAW|前提どおり|日付シリアルは数値|
|USER_ENTERED|条件による|表示地域と解析結果に依存|
|書式継承|確認できず|直上行だけの設定と列全体の設定を比較|

実装上の意味　AppendAsync　保存型・表示・数式化・前行の書式が判断材料。

### 確認できず｜24　追記行の継承
決着: 実測が要る (キットの要求 C24a)

資料　書式、入力規則、チェックボックスの継承指定はappendにない。前行のみ設定と列全体設定は別条件。 指定条件での応答例は資料に記載なし。 〔[6](#s6)・[12](#s12)〕

実装上の意味　AppendAsync　新行のnumberFormatとdataValidationが判断材料。

### 確認できず｜25　並行append
決着: 実測が要る (キットの要求 C25a〜C25b)

資料　個別要求は原子的。並行2件の異なる行への割当や順序保証は資料に記載なし。 〔[12](#s12)・[14](#s14)〕

実装上の意味　AppendAsync　別キーの出現数、欠落、重複、範囲衝突が判断材料。

### 前提どおり｜26　追記結果不明
決着: 資料で決着

資料　appendの公開引数にrequestIdも事後照会用の操作IDもない。応答喪失後の照合材料は書いた識別値と再取得結果。先行する重複検査は予約にならない。 〔[12](#s12)〕

実装上の意味　AppendAsync　タイムアウト後に同じ追記を繰り返すと重複し得る。

<a id="D"></a>

## D　更新・削除と目印

### 条件による｜27　行の目印とID
決着: 実測が要る (キットの要求 D27a〜D27c)

資料　IDはブック内一意の正整数で指定可能、省略時自動採番。上限の具体値は資料に記載なし。DOCUMENTはファイルにアクセスできる全プロジェクト、PROJECTは作成プロジェクトに限定。 〔[1](#s1)・[8](#s8)・[17](#s17)〕

|対象|判定|根拠・確認点|
|---|---|---|
|ID|前提どおり|正整数・ブック内一意、自動採番あり|
|範囲|条件による|数値の最大値の明記なし|
|可視性|前提どおり|DOCUMENTとPROJECTは70参照|

実装上の意味　CreateRowAnchorAsync　指定・自動ID、重複時エラーと返却locationが判断材料。

### 条件による｜28　操作別の追従
決着: 実測が要る (キットの要求 D28a〜D28w)

資料　公式は行5の上への挿入で行6へ追従する例と、対象削除で消えることを明記。セル内容の移動と行オブジェクトの移動は区別する。 指定条件での応答例は資料に記載なし。 〔[1](#s1)・[8](#s8)〕

|操作|判定|照合|観察点|
|---|---|---|---|
|1行目と2行目の間に空行を挿入|前提どおり|D28b→D28c|公式例の行5→6と同じ移動|
|1行目を行ごと削除|条件による|D28d→D28e|推測は2→1、キーも比較|
|A1:E3をヘッダーなしでA昇順に並べ替え|確認できず|D28f→D28g|範囲内の値と位置の関係|
|A1:E3でフィルター作成、A降順（先頭行は見出し）|確認できず|D28h→D28i|フィルター解除前後|
|2行目を切り取り空の5行目に貼り付け|確認できず|D28j→D28k|元と貼付先|
|2行目を行見出しから先頭へドラッグ|確認できず|D28l→D28m|同じ行オブジェクトか|
|2行目を空の5行目へコピー|確認できず|D28n→D28o|元と複製の件数|
|2行目を行ごと削除|前提どおり|D28p→D28q|対象の目印も削除|
|タブを複製し両sheetIdを比較|確認できず|D28r→D28s|両タブをGUIDで比較|
|ファイルをコピーしコピーを同じSAに共有|確認できず|D28t→D28u|別ブックでGUIDを検索|
|2行目を3行目へ上書きコピー|確認できず|D28v→D28w|コピー元と上書き先|

実装上の意味　UpdateAsync / DeleteAsync　操作ごとのID、位置、同じキーの有無が判断材料。

### 条件による｜29　部分列の更新
決着: 実測が要る (キットの要求 D29a〜D29c)

資料　単数形data[].dataFilterを使用。複数形dataFiltersは取得側。ValueRangeのnullは飛ばす。書込型DataFilterValueRangeには短い配列の末尾保持は明記、内部nullについて同じ文言はない。 指定条件での応答例は資料に記載なし。 〔[9](#s9)・[20](#s20)・[65](#s65)〕

|対象|判定|根拠・確認点|
|---|---|---|
|短い配列|前提どおり|指定より後の列は不変|
|内部null|条件による|通常のValueRangeには明記、専用型には同じ記載なし|
|空文字|条件による|比較行の式が消えるか記録|

実装上の意味　UpdateAsync / DeleteAsync　数式を挟んだnullと空文字の差、応答全文が判断材料。

### 条件による｜30　一致件数
決着: 実測が要る (キットの要求 D30a〜D30b)

資料　複数範囲に一致すると全範囲に適用。IDは一意なので複数一致はkey/valueで作る。0件のHTTPと集計値の省略規則は資料に記載なし。 〔[8](#s8)・[20](#s20)〕

|対象|判定|根拠・確認点|
|---|---|---|
|0件|確認できず|HTTPとtotalUpdatedCells、responsesの有無|
|1件|前提どおり|一致範囲に適用|
|複数|前提どおり|全一致範囲。どれかより値が大きければ要求失敗|

実装上の意味　UpdateAsync / DeleteAsync　0件のHTTPと2行の実値・件数が判断材料。

### 条件による｜31　検索と更新の間
決着: 実測が要る (キットの要求 D31a〜D31c)

資料　単一要求ならクライアント往復間の位置ずれはない。更新の全成否は原子的。フィルター解決と同時編集の直列化・分離レベルは資料に記載なし。 〔[14](#s14)・[18](#s18)・[20](#s20)〕

|対象|判定|根拠・確認点|
|---|---|---|
|2段|前提どおり|往復間に移動可能|
|1段|条件による|要求の全成否は原子的だが、キー検索→目印作成間は現行でも別要求|

実装上の意味　UpdateAsync / DeleteAsync　2段と1段で移動後に変化したキーが判断材料。

### 前提どおり｜32　物理削除の指定
決着: 資料で決着

資料　deleteDimensionはDimensionRange、deleteRangeはGridRangeとshiftDimension。DataFilterによる行削除や、キー照合が成功した時だけ後続削除する条件分岐はない。検索と削除の隙間は残る。 〔[16](#s16)・[20](#s20)・[21](#s21)・[23](#s23)・[52](#s52)・[57](#s57)〕

|DataFilterの用途|メソッドまたはRequest|結果|
|---|---|---|
|読取|spreadsheets.getByDataFilter / values.batchGetByDataFilter|グリッド／値を取得|
|値の操作|values.batchUpdateByDataFilter / values.batchClearByDataFilter|更新／値だけを消去。行は残る|
|目印|developerMetadata.search / updateDeveloperMetadata / deleteDeveloperMetadata|目印を検索・変更・削除。行は残る|

実装上の意味　UpdateAsync / DeleteAsync　削除後の照合は事前の競合排除にならない。

### 違う (実際はこう)｜33　常設時の容量
決着: 資料で決着

資料　ブック本体と各タブに各30,000文字。行単位の件数上限は資料に記載なし。codeer.lowcode.rowは18文字、GUIDが36文字なら1件54文字、同じタブで最大555件相当。5,000件は270,000文字で成立しない。 〔[1](#s1)・[8](#s8)〕
指定形の1件を空白なしUTF-8で表し、sheetIdを1桁、GUIDを36文字、行番号を0〜4999とする概算。1,307,797バイト。これは送信せずに計算したサイズ。5,000件付与後の時間比較は成立せず、少数の前後差はD33aでのみ採取可能。
実装上の意味　UpdateAsync / DeleteAsync　現行の一時方式では同時残存量が対象。

### 確認できず｜34　目印の可視性
決着: 実測が要る (キットの要求 D34a)

資料　RESTからは検索・削除可能。標準画面に専用管理機能があるか、Apps Script固有の可否は対象REST資料に記載なし。対象行削除で消失する。 〔[1](#s1)・[8](#s8)〕

実装上の意味　UpdateAsync / DeleteAsync　UIでの表示・削除と検索結果、別プロジェクトとの差が判断材料。

### 違う (実際はこう)｜35　スコープ対照
決着: 資料で決着

資料　目印関連の4メソッドはいずれもdrive、drive.file、spreadsheetsのいずれか。spreadsheets.readonlyは一覧にない。グリッド取得は対応。 〔[4](#s4)・[19](#s19)・[20](#s20)・[21](#s21)・[22](#s22)〕

|対象|判定|根拠・確認点|
|---|---|---|
|spreadsheets.get|前提どおり|readonlyあり〔4〕|
|values.batchGetByDataFilter|違う|readonlyなし〔19〕|
|developerMetadata.search|違う|readonlyなし〔21〕|
|developerMetadata.get|違う|readonlyなし〔22〕|
|values.batchUpdateByDataFilter|前提どおり|readonlyなし〔20〕|

実装上の意味　UpdateAsync / DeleteAsync　読み取り専用設定と内部処理のスコープを区別。

### 前提どおり｜36　キー列による条件更新
決着: 資料で決着

資料　DataFilterはA1・GridRange・目印の択一。findReplaceは一致した内容の置換、updateCellsは座標指定。キー列の値を条件に同じ行の別列を書く結合操作なし。 〔[16](#s16)・[23](#s23)〕

実装上の意味　UpdateAsync / DeleteAsync　キー検索と更新を同時に行う契約はない。

### 前提どおり｜37　バッチの全成否
決着: 資料で決着

資料　Sheets全要求に原子性の記載あり。values.batchUpdateも対象。spreadsheets.batchUpdateは各要求を検証し、無効な要求があれば全体を適用しない。同時編集による直後の変更は別。 〔[14](#s14)・[18](#s18)・[28](#s28)〕

|対象|判定|根拠・確認点|
|---|---|---|
|values.batchUpdate|前提どおり|全要求の記載〔14〕|
|spreadsheets.batchUpdate|前提どおり|個別記載もあり〔18〕|

実装上の意味　UpdateAsync / DeleteAsync　単一バッチと複数HTTPの境界が異なる。

### 条件による｜38　保護と検証規則
決着: 実測が要る (キットの要求 D38a〜D38e)

資料　警告のみなら全員編集可。制限付きは許可編集者に依存。strictは不正値拒否を意味するがRAW経由のエラー形式や適用差は資料に記載なし。 〔[5](#s5)・[6](#s6)・[26](#s26)〕

|対象|判定|根拠・確認点|
|---|---|---|
|保護範囲・タブ|条件による|警告、許可済み、許可なしを分離|
|入力規則|条件による|strictの真偽で同一RAW値を比較|

実装上の意味　UpdateAsync / DeleteAsync　保護別・strict別のHTTPと再読値が判断材料。

### 前提どおり｜39　版と条件付き書込
決着: 資料で決着

資料　DriveのversionとmodifiedTimeはファイル単位。headRevisionIdはバイナリ限定。Sheetsの行版、当該更新のIf-MatchやDrive版指定は公開契約にない。 〔[5](#s5)・[16](#s16)・[27](#s27)・[42](#s42)〕

|対象|判定|根拠・確認点|
|---|---|---|
|version・modifiedTime|前提どおり|Driveのファイル単位|
|headRevisionId|違う|バイナリのみ|
|行版・If-Match|確認できず|当該Sheets書込の公開引数に条件指定なし|

実装上の意味　UpdateAsync / DeleteAsync　更新日時は行単位の競合防止条件にならない。

<a id="E"></a>

## E　認証

### 条件による｜40　JWTとトークン交換
決着: 実測が要る (キットの要求 E40a〜E40c)

資料　RS256、typ JWT、kid任意。iss・空白区切りscope・aud・iat・expで署名しフォーム交換。expはiatから最長1時間。時刻ずれの許容秒数は資料に記載なし。 〔[41](#s41)〕

|対象|判定|根拠・確認点|
|---|---|---|
|kid|前提どおり|交換用JWTで省略可能|
|exp|前提どおり|iatから3600秒以内|
|時計ずれ|確認できず|明示された許容幅なし|

実装上の意味　RequestTokenAsync　kid有無、期限境界、expires_inと伏せた全文が判断材料。

### 条件による｜41　交換失敗の分類
決着: 実測が要る (キットの要求 E41a〜E41f)

資料　トークン交換のerrorは文字列。APIのerrorオブジェクトと異なる。原因とコードは一対一でない。 指定条件での応答例は資料に記載なし。 〔[41](#s41)〕

|対象|判定|根拠・確認点|
|---|---|---|
|別鍵|条件による|invalid_grant／Invalid JWT Signature.の例|
|iss相違|条件による|他の実在SAと存在しないissの差は資料に記載なし|
|無効SA|確認できず|disabled_clientは無効鍵の記述で、SA停止と同一とは限らない|
|削除済み鍵|条件による|invalid_grantの原因に記載|
|誤scope|前提どおり|invalid_scopeの例|
|長すぎるexp|条件による|invalid_grant。診断例の65分は許容時間の保証ではない|

実装上の意味　RequestTokenAsync　条件別HTTP・error・error_descriptionが判断材料。

### 確認できず｜42　期限切れと失効
決着: 実測が要る (キットの要求 E42a〜E42b)

資料　期限・失効別の401、UNAUTHENTICATEDとWWW-Authenticate全文を固定する資料に記載なし。HTTPと本文の両方を観察する。 〔[41](#s41)・[49](#s49)〕

実装上の意味　RequestTokenAsync　期限切れ・失効別の認証ヘッダーが判断材料。

### 確認できず｜43　署名JWTの直接利用
決着: 実測が要る (キットの要求 E43a〜E43b)

資料　サービス定義の公開を条件とする一般説明のみ。対象2サービスでの受理、audとscopeの組み合わせは個別資料に記載なし。トークン交換用audとは用途が異なる。 〔[41](#s41)〕

|対象|判定|根拠・確認点|
|---|---|---|
|Sheets|確認できず|候補audはhttps://sheets.googleapis.com/（推測）|
|Chat|確認できず|候補audはhttps://chat.googleapis.com/（推測）。失敗だけでは非対応の証明にならない|

実装上の意味　RequestTokenAsync　サービス別の直接JWTと交換済みBearerの差が判断材料。

### 条件による｜44　無効API・課金・組織
決着: 実測が要る (キットの要求 E44a〜E44b)

資料　Sheets通常枠超過は429。全原因を403として扱えない。ErrorInfoのreasonとdomainは識別材料だが、原因ごとの常時出現・固定文字列は資料に記載なし。 〔[14](#s14)・[49](#s49)〕

|対象|判定|根拠・確認点|
|---|---|---|
|API無効|確認できず|別の無効な検証プロジェクト|
|課金|確認できず|契約上制限が存在する場合のみ|
|枠超過|前提どおり|通常枠は429|
|組織拒否|条件による|リソース側拒否とトークン発行拒否を区別|

実装上の意味　RequestTokenAsync　無効・契約制限・ポリシー別のdetailsが判断材料。

### 条件による｜45　外部共有
決着: 実測が要る (キットの要求 E45a)

資料　SAはWorkspaceドメインに属さず、ドメイン共有だけでは権限なし。外部共有禁止なら原則対象外。共有ドライブの外部・非メンバー制限も重なる。 指定条件での応答例は資料に記載なし。 〔[48](#s48)・[53](#s53)〕

|対象|判定|根拠・確認点|
|---|---|---|
|ユーザー所有|条件による|ファイル個別の共有権限を照合|
|共有ドライブ|条件による|外部と非メンバーの制限を別々に記録|

実装上の意味　SendAsync　組織例外、共有操作の可否と実際の読取が判断材料。

<a id="F"></a>

## F　Google Chat

### 条件による｜46　DM検索
決着: 実測が要る (キットの要求 F46a〜F46d)

資料　既存DMがなければ404 NOT_FOUND。未開封と未作成は別。不存在・別組織・ブロック別の結果は資料に記載なし。 〔[29](#s29)・[40](#s40)〕

|対象|判定|根拠・確認点|
|---|---|---|
|既存DMなし|前提どおり|404 NOT_FOUND|
|未開封|条件による|DMの存在有無が判断基準|
|不存在・別組織・ブロック|確認できず|F46b〜dで個別に採取|

実装上の意味　FindDirectMessageAsync　各ユーザー状態とname・HTTP・statusが判断材料。

### 前提どおり｜47　DMの新設
決着: 資料で決着

資料　chat.bot単独では新設不可。spaces.setupはユーザー認証でDIRECT_MESSAGE、singleUserBotDm=true、memberships空。spaces.createは管理者承認のchat.app.spaces.create等で利用可だが人とアプリのDM作成手段ではない。 〔[29](#s29)・[30](#s30)・[31](#s31)・[51](#s51)〕

|対象|判定|根拠・確認点|
|---|---|---|
|spaces.setup|違う|ユーザー認証が必要|
|spaces.create|条件による|管理者承認で通常スペースの作成可|
|本人の手動操作以外|条件による|ユーザー認証によるsetupが候補。現在のchat.botでは不可|

実装上の意味　FindDirectMessageAsync　現行のアプリ単独フローでは既存DMが必要。

### 条件による｜48　利用者ID
決着: 実測が要る (キットの要求 F48a〜F48b)

資料　Directoryのuser.idまたはPeopleのperson ID。OIDC subとの恒久的な同値保証は資料に記載なし。アプリ認証のメール別名は検索・メンションとも非対応。検索は403と明記。 〔[29](#s29)・[40](#s40)〕

|対象|判定|根拠・確認点|
|---|---|---|
|Directory・People|前提どおり|数字のIDを文字列で扱う|
|OIDC|確認できず|subと同一とする契約なし|
|メール検索|違う|アプリ認証では403|
|メールメンション|違う|アプリ認証では非対応|

実装上の意味　FindDirectMessageAsync　同一テスト人物のID照合とメール指定結果が判断材料。

### 条件による｜49　要求IDの再利用
決着: 実測が要る (キットの要求 F49a〜F49c)

資料　同一認証で同じrequestIdなら既存メッセージを返し、異なる内容でも更新しない。返却は要求の反映を含み不完全なことがある。保持期限は資料に記載なし。 〔[32](#s32)〕

|対象|判定|根拠・確認点|
|---|---|---|
|同じ本文|前提どおり|既存のnameを比較|
|異なる本文|条件による|更新しない。応答本文と保存本文を別に見る|
|期間|確認できず|最後に同一nameだった経過時間は下限にすぎない|

実装上の意味　SendAsync / ConfirmAsync　同一・変更本文のname、GET結果、時間差が判断材料。

### 条件による｜50　カスタムIDと再取得
決着: 実測が要る (キットの要求 F50a〜F50f)

資料　client-込み63文字以内、英小文字・数字・ハイフン、スペース内一意。カスタムIDのGETは可能。chat.botでは閲覧可能な投稿に限定。重複時409 ALREADY_EXISTS固定は資料に記載なし。 〔[32](#s32)・[33](#s33)〕

|対象|判定|根拠・確認点|
|---|---|---|
|文字・長さ|前提どおり|client-の後ろ最大56文字|
|重複|条件による|一意性規定あり。409固定は未決|
|カスタムGET|条件による|自身の投稿でも対象へのアクセスが前提|

実装上の意味　SendAsync / ConfirmAsync　別UUIDで重複、63・64文字、DMとスペースのGETが判断材料。

### 違う (実際はこう)｜51　リンクとサイズ
決着: 実測が要る (キットの要求 F51a〜F51c)

資料　公式上限は内容を含むメッセージ32,000バイト。text単独またはHTTP要求全体を数えるとの規定はない。山括弧と縦棒のリンクは公式構文。特殊文字と超過応答は資料に記載なし。 〔[32](#s32)・[35](#s35)〕

|対象|判定|根拠・確認点|
|---|---|---|
|表示ラベル|前提どおり|F51aでラベルと実リンクを照合|
|予約文字|条件による|縦棒を%7C、閉じ山括弧を%3E、空白を%20とした場合と未処理の場合を比較|
|上限|条件による|32,000バイト。全体の計算手順は不明|

実装上の意味　SendAsync / ConfirmAsync　URLのリンク先、境界前後のUTF-8バイトとHTTPが判断材料。

### 条件による｜52　参加とメンション
決着: 実測が要る (キットの要求 F52a〜F52e)

資料　アプリは投稿先のメンバーである必要がある。通常メッセージは非参加者のメンションと全員指定の構文あり。各失敗の応答・非参加者への通知保証は資料に記載なし。 〔[35](#s35)・[55](#s55)〕

|対象|判定|根拠・確認点|
|---|---|---|
|未参加・退出|条件による|参加要件あり、エラーの差は不明|
|存在しない先|確認できず|HTTPとstatus|
|非メンバー|条件による|記法と通知を分ける|
|全員|条件による|通常投稿で構文あり。サイレント投稿はメンション不可|

実装上の意味　SendAsync / ConfirmAsync　参加状態ごとの応答とリンク表示・通知が判断材料。

### 条件による｜53　投稿と端末通知
決着: 実測が要る (キットの要求 F53a)

資料　ミュート・応答不可で通知されない。create成功はメッセージ作成を表し端末到達を証明しない。配達確認フィールドなし。 指定条件での応答例は資料に記載なし。 〔[32](#s32)・[64](#s64)〕

実装上の意味　SendAsync / ConfirmAsync　通知設定を切替えた端末での表示が判断材料。

### 条件による｜54　Chatの上限
決着: 実測が要る (キットの要求 F54a)

資料　通常メッセージ書込はプロジェクト毎分3,000、スペース毎秒1。別のアプリ固有枠の数値や429本文、Retry-After必須の規定は資料に記載なし。 〔[36](#s36)〕

|対象|判定|根拠・確認点|
|---|---|---|
|プロジェクト|前提どおり|メッセージ作成・変更・削除の合算|
|スペース|前提どおり|通常書込の共有上限。インポートは別|
|応答|条件による|429、Retry-Afterの有無を記録|

実装上の意味　SendAsync / ConfirmAsync　自然発生429の本文とヘッダーが判断材料。

### 条件による｜55　非対話アプリ
決着: 実測が要る (キットの要求 F55a)

資料　API呼出専用は対話をオフにでき、受け口不要。chat.bot自体は管理者承認不要。公開範囲・インストール制限は別。非対話設定での検索・追加・DM成立の一連の画面挙動は資料に記載なし。 〔[37](#s37)・[38](#s38)・[51](#s51)〕

|対象|判定|根拠・確認点|
|---|---|---|
|受け口|前提どおり|API専用は不要|
|公開と追加|条件による|Visibilityや管理者の許可リストと非対話時の画面を比較|
|管理者|条件による|chat.bot自体は不要、chat.app.*利用時は公開と承認が必要|

実装上の意味　SendAsync / ConfirmAsync　保存、組織内での発見・追加、DM検索の順が判断材料。

<a id="G"></a>

## G　上限とエラー

### 条件による｜56　APIエラー
決着: 実測が要る (キットの要求 G56a〜G56b)

資料　400・500・503は公式の障害説明あり。標準形式ではHTTP、code、status、messageと詳細を区別。全経路のJSON保証なし。messageはリソース名等を含み得る。 〔[14](#s14)・[15](#s15)・[49](#s49)〕

|対象|判定|根拠・確認点|
|---|---|---|
|400|条件による|不正範囲と存在しないタブを比較|
|403・404|条件による|A06とD35。未共有を一律404としない|
|429|前提どおり|通常枠超過。詳細は57|
|500・503|条件による|内部エラー・サービス不能や処理の複雑さ。本文固定なし|

実装上の意味　GoogleClient.SendAsync　400・403・404・429・500・503別の本文とID混入が判断材料。

### 条件による｜57　枠と再試行
決着: 実測が要る (キットの要求 G57a)

資料　Sheets読取・書込は各プロジェクト毎分300、各利用者毎分60。SAは単一アカウント。429時のRetry-After、RESOURCE_EXHAUSTED、RATE_LIMIT_EXCEEDEDと枠名の常時出力は資料に記載なし。 〔[14](#s14)・[49](#s49)〕

実装上の意味　GoogleClient.SendAsync　detailsのquota情報とRetry-After有無が判断材料。

### 確認できず｜58　エラー後の書込結果
決着: 実測が要る (キットの要求 G58a)

資料　180秒超でタイムアウト。500・503・タイムアウトが必ず未反映となる保証も、対象操作の反映率も資料に記載なし。原子性だけでは応答喪失時の成否は不明。 〔[12](#s12)・[14](#s14)・[15](#s15)〕

実装上の意味　GoogleClient.SendAsync　失敗キーが後続の読取に存在するかが判断材料。

### 確認できず｜59　リダイレクト
決着: 実測が要る (キットの要求 G59a)

資料　指定APIの通常のURLは固定。ページはトークン。3xxを決して返さない保証や全転送先一覧は資料に記載なし。 〔[4](#s4)・[32](#s32)・[39](#s39)・[41](#s41)〕

実装上の意味　GoogleClient.SendAsync　自動追従なしの初回HTTPとLocation有無が判断材料。

### 前提どおり｜60　ページング
決着: 資料で決着

資料　values.getにページ引数なし。Chat一覧はnextPageTokenが空なら終了。共通設計は途中の0件を許す。特定の一覧での発生頻度は保証しない。 〔[10](#s10)・[39](#s39)・[50](#s50)〕

|対象|判定|根拠・確認点|
|---|---|---|
|Sheets|前提どおり|自動ページなし|
|Chat|条件による|一覧のアプリ認証にはchat.app.messages.readonlyが必要。chat.botの送信・個別GETとは権限が異なる|

実装上の意味　GoogleClient.SendAsync　終端の判定材料は件数よりトークン。

<a id="H"></a>

## H　現行のグリッドと一時目印

### 条件による｜61　グリッドの省略
決着: 実測が要る (キットの要求 H61a〜H61e)

資料　startRow・startColumnは0基準。0の省略規則、空行の{}、中間セル・末尾セル・末尾行の具体表現は資料に記載なし。ValueRangeの末尾除外規定をGridDataに転用できない。 〔[4](#s4)・[5](#s5)・[6](#s6)・[9](#s9)〕

|対象|判定|根拠・確認点|
|---|---|---|
|開始位置|条件による|1行目、2行目、B2で比較|
|中間空行・セル|確認できず|values未出力と空オブジェクトを分ける|
|末尾|確認できず|effectiveValueだけと書式込みで配列長を比較|

実装上の意味　ReadGridAsync　3マスクと開始行違いの生JSON・配列位置が判断材料。

### 条件による｜62　エラー列挙と表示
決着: 実測が要る (キットの要求 H62a)

資料　型は下表。messageはブックのロケール依存で固定文ではない。公式の除算表記と実際の感嘆符の差は資料に記載なし。 〔[7](#s7)〕

|type|公式の対応|表示判定|
|---|---|---|
|ERROR_TYPE_UNSPECIFIED|—|未指定値、使用非推奨|
|ERROR|#ERROR!|ロケール別の表示は別途採取|
|NULL_VALUE|#NULL!|ロケール別の表示は別途採取|
|DIVIDE_BY_ZERO|#DIV/0|公式表は感嘆符なし。依頼の #DIV/0! と照合|
|VALUE|#VALUE!|ロケール別の表示は別途採取|
|REF|#REF!|ロケール別の表示は別途採取|
|NAME|#NAME?|ロケール別の表示は別途採取|
|NUM|#NUM!|ロケール別の表示は別途採取|
|N_A|#N/A|ロケール別の表示は別途採取|
|LOADING|Loading...|ロケール別の表示は別途採取|

実装上の意味　ReadGridAsync　type別のmessageとformattedValue・画面表示が判断材料。

### 条件による｜63　計算値の格納先
決着: 実測が要る (キットの要求 H63a)

資料　日付・日時・時刻・通貨はnumberValue、標準チェックはboolValue。空文字式のstringValueが明示されるかは資料に記載なし。 〔[6](#s6)・[7](#s7)・[24](#s24)〕

|対象|判定|根拠・確認点|
|---|---|---|
|日付・日時・時刻|前提どおり|numberValueのシリアル|
|通貨|前提どおり|numberValue|
|チェック|条件による|カスタム設定は別|
|空文字式|確認できず|入力式と結果の両方を記録|

実装上の意味　ReadGridAsync　空文字式、false、0のフィールド有無が判断材料。

### 条件による｜64　グリッドの負荷
決着: 実測が要る (キットの要求 H64a〜H64c)

資料　10万セルの所要時間や応答バイト上限は資料に記載なし。rangesの複数指定は同一応答。別要求で区間を切れば1応答の範囲を制御できる。 〔[4](#s4)・[14](#s14)・[15](#s15)〕

実装上の意味　ReadGridAsync　同じA1:T5000の値・グリッド・分割差が判断材料。

### 前提どおり｜65　グリッドの権限
決着: 資料で決着

資料　spreadsheets.getはspreadsheets.readonlyを明記。rangesとfieldsでグリッドを返す場合の追加スコープなし。 〔[4](#s4)〕

実装上の意味　ReadGridAsync　現行の読取マスク自体に追加権限は不要。

### 条件による｜66　目印作成の応答
決着: 実測が要る (キットの要求 H66a〜H66b)

資料　repliesのcreateDeveloperMetadata.developerMetadataが作成リソース。公式例はIDとlocationを含む。行rはROWSの[r−1,r)。複数行と無境界は不可。違反時の全文は資料に記載なし。 〔[1](#s1)・[8](#s8)・[17](#s17)・[66](#s66)〕

|対象|判定|根拠・確認点|
|---|---|---|
|自動採番|前提どおり|正整数のID|
|1行|前提どおり|画面5行目ならstartIndex=4、endIndex=5|
|2行|違う|範囲の要件外。HTTP本文は未決|

実装上の意味　CreateRowAnchorAsync　自動採番と2行指定時のエラーが判断材料。

### 条件による｜67　目印だけの削除
決着: 実測が要る (キットの要求 H67a〜H67b)

資料　deletedDeveloperMetadata配列に削除対象が入るので件数を数えられる。0件時のエラー・空配列・省略の区別は資料に記載なし。 〔[16](#s16)・[17](#s17)・[23](#s23)〕

|対象|判定|根拠・確認点|
|---|---|---|
|削除数|前提どおり|削除したリソース列の長さ|
|一致なし|確認できず|削除後に再送して捕捉|

実装上の意味　DeleteRowAnchorAsync　ID方式とkey＋GUID方式で削除直後に再送が判断材料。

### 条件による｜68　位置の取得
決着: 実測が要る (キットの要求 H68a〜H68b)

資料　公式例はSheet7!A7:Z7。rangeは対象範囲で値配列の長さと異なる。引用符・行全体形式・終端列の固定規則は資料に記載なし。searchのdimensionRangeは数値の位置を直接表す。 〔[1](#s1)・[8](#s8)・[9](#s9)・[19](#s19)・[21](#s21)〕

|対象|判定|根拠・確認点|
|---|---|---|
|A1表記|前提どおり|公式例は列付き|
|終端列|条件による|Rangeは要求範囲であり配列長とは異なる|
|数値位置|前提どおり|searchでsheetId、startIndex、endIndexを取得|

実装上の意味　ReadAnchoredRowAsync　空の末尾列を含むrangeと検索位置、0件応答が判断材料。

### 条件による｜69　行消去後の存在判定
決着: 実測が要る (キットの要求 H69a〜H69b)

資料　行削除で付随する目印も消える。消失後のGETのHTTP、貼り付け時の転写は資料に記載なし。404だけでは消失原因や正しい業務キーの削除まで証明できない。 〔[8](#s8)・[22](#s22)〕

|対象|判定|根拠・確認点|
|---|---|---|
|対象行削除|前提どおり|目印消失|
|消失後GET|確認できず|HTTPとstatus|
|上書き貼付|確認できず|内容のコピーと行の削除を分離|

実装上の意味　DeleteAsync　削除前後のGET・search、上書き貼付の両行が判断材料。

### 前提どおり｜70　可視性の単位
決着: 資料で決着

資料　PROJECTは作成プロジェクト単位。ファイル権限とスコープを満たす同一SA・同一プロジェクト別SAは検索可、編集権限があれば削除可。DOCUMENTはプロジェクト横断共有向き。機密の保管用途ではない。 〔[1](#s1)・[8](#s8)・[21](#s21)〕

|対象|判定|根拠・確認点|
|---|---|---|
|同一SA|前提どおり|作成元プロジェクト内|
|同一プロジェクト別SA|条件による|ブック権限とスコープも必要|
|別プロジェクト|条件による|DOCUMENTのみ共有可能|

実装上の意味　UpdateAnchoredRowAsync　プロジェクトを変えると同じファイルでも見える目印が変わる。

### 条件による｜71　飛ばす列
決着: 実測が要る (キットの要求 H71a〜H71b)

資料　行目印と開始列を同一フィルターでAND指定する方法なし。行先頭基準。短い配列より後は保持。内部nullの扱いはValueRangeからの推測で、専用型での式・書式保持は資料に記載なし。 〔[9](#s9)・[20](#s20)・[23](#s23)〕

|対象|判定|根拠・確認点|
|---|---|---|
|先頭の列|条件による|行全体が対象ならAからの配列|
|中間のnull|確認できず|式と書式を比較|
|配列の後|前提どおり|既存値を保持|
|開始列指定|違う|目印との積集合なし|

実装上の意味　UpdateAnchoredRowAsync　B・Dだけ変更後のA・C・Eの式と書式が判断材料。

### 前提どおり｜72　一括化の可否
決着: 資料で決着

資料　目印作成・削除はRequestにあるが、updateCellsはstartまたはrangeのみ。values.batchUpdateByDataFilterは別メソッド。目印で対象を解決する3操作を単一batchUpdateに内包できない。 〔[16](#s16)・[18](#s18)・[20](#s20)〕

実装上の意味　UpdateAnchoredRowAsync　1要求の原子性は3往復に及ばない。

### 条件による｜73　残存目印の探索
決着: 実測が要る (キットの要求 H73a〜H73d)

資料　metadataKeyのみで検索可能。ID別に削除できる。容量を消費し同じ条件の検索に一致する。作成時刻や処理中であることを示す専用フィールドはなく、利用者操作への追加影響は資料に記載なし。 〔[1](#s1)・[8](#s8)・[16](#s16)・[17](#s17)・[21](#s21)・[23](#s23)〕

|対象|判定|根拠・確認点|
|---|---|---|
|検索|前提どおり|キー単独で可能|
|削除|条件による|同じキーの処理中の目印も一致する|
|影響|条件による|容量消費あり。追加の性能・表示影響は未決|

実装上の意味　DeleteRowAnchorAsync　残したIDだけの削除と他IDの残存、画面差が判断材料。

<a id="diff"></a>

## 3　コードの前提と食い違う所

表の「推測」は保証範囲の差。実際の障害発生を示すものではない。GSC は GoogleSheetsConnection.cs、GSR は GoogleSheetsConnector.cs、GC は GoogleClient.cs、GN は GoogleChatNotifier.cs。

|項目の番号|コードの前提|資料で分かったこと|該当するファイルと箇所 (メソッド名)|確からしさ|
|---|---|---|---|---|
|2・61|0の欠落、末尾切詰め、空行の扱い|GridDataの具体的省略は未規定|GSC GetSheetsAsync / ReadGridAsync / ReadTableAsync|資料からの推測|
|5|内部の単引用符を重ねる|公式例は一重。二重化の成否は未決|GSC ReadGridAsync / AppendAsync|資料からの推測|
|13・14・63|入力式・表示型から列属性が分かる|既定書式の省略あり。配列展開先の式は未規定|GSC InferColumnsAsync|資料に明記（書式）|
|15|常に壁時計値|公式はtimeZoneに基づくと記載。固定値の不変性は別|SheetsValues.cs SerialEpoch|資料からの推測|
|20・25|表の最終行に必ず1件|論理表の検出。業務上の末尾・同時割当は保証外|GSC AppendAsync|資料からの推測|
|28・31・69|ソートもキーに追従し、消失なら正しい行を削除|行削除で消失。ソート別追従や消失原因は別|GSR UpdateAsync / DeleteAsync、GSC DeleteRowAsync / RowAnchorExistsAsync|資料からの推測|
|29・71|途中nullは保持|通常型と専用型の記載が違う|GSC UpdateAnchoredRowAsync|資料からの推測|
|30・67・68|0件は成功で0または省略、A1から位置を復元できる|0件形式と行文字列の固定性は未規定|GSC UpdateAnchoredRowAsync / DeleteRowAnchorAsync / ReadAnchoredRowAsync / FirstRowOf|資料からの推測|
|35・65|全読取にreadonlyで足りる|グリッド可。目印行取得・検索・ID取得の許可一覧にはない。通常の読取だけで障害とは限らない|GC、GSC ReadAnchoredRowAsync / RowAnchorExistsAsync|資料に明記|
|41・56〜59|本文は共通のerrorオブジェクト|トークン交換は文字列error。全経路のJSON・Retry-Afterは未保証|GC RequestTokenAsync / SendAsync|資料に明記（交換）|
|49・50|同一要求の応答が完全、別要求の同じIDは409、GET成功で同じ送信|再送応答は不完全な場合あり。409固定や本文同一性は未規定|GN SendAsync / ConfirmAsync|資料に明記（再送）|
|51|textだけで32,000バイト|上限の単位はメッセージ。正確な算入対象は未規定|GN SendAsync、GoogleChatNotification.cs|資料に明記|
|62|DIVIDE_BY_ZEROを感嘆符付きで表示する想定|公式表は #DIV/0。ERRORも列挙済みで汎用分岐と同じ表示|SheetsValues.cs ErrorText / FromCell|資料に明記（表記）|

33は旧常設案だけの差。29の単数形と数値ID利用は指示書4章で既に反映されており、現行との差には数えない。

<a id="prep"></a>

## 4　実測の準備と記録方法

### 4.1　対象環境

|環境|項目|権限・制約|
|---|---|---|
|個人Googleアカウントでの試験候補|1〜43のSheets側、44のAPI無効、56〜59のSheets側、60のvalues、61〜73|個人所有の合成データ、Cloudプロジェクト作成とSA利用が可能なこと。70は同一プロジェクトの別SAと別プロジェクトも用意。39のDrive照会は別API。無料枠内の通常呼出を想定し、契約・組織制限の再現は含まない。|
|Google Workspace組織|43のChat側、44の組織制限、45〜55、59・60のChat側|Chat構成資料〔37〕はChat利用可能なBusinessまたはEnterpriseを前提とする。外部比較は許可済み試験組織間のみ。|
|管理者の協力が必要な条件|44・45、46の別組織条件、47のアプリによる通常スペース新設、50の拡張読取、55の制限付き配布|ポリシー確認、外部共有、Marketplaceの許可、chat.app.*の承認。通常のchat.botによる自己投稿の確認と区別。|

1. [Cloud Console](https://console.cloud.google.com/projectcreate) で検証プロジェクトを作成。対象を選択し、APIとサービス → [ライブラリ](https://console.cloud.google.com/apis/library) でGoogle Sheets API、Chat試験用にGoogle Chat APIを有効化。署名に管理鍵を使う場合はIAM Service Account Credentials APIも有効化。〔43〜45・72〕
2. IAMと管理 → [サービス アカウント](https://console.cloud.google.com/iam-admin/serviceaccounts) → 作成。Chatにはアプリと同じプロジェクトのSAを使用。Sheetsの権限はブックの共有からSAのメールを指定。読み取り用は閲覧者、変更用は編集者。スコープ差の比較では同じ編集者のままトークンだけ替える。鍵は文書・キット・リポジトリに保存しない。〔41・45・53〕
3. 個人が新しいブックを作成し、ファイル → 設定で地域を日本、タイムゾーンを東京にする。以下の表は依頼書の再現条件。元のProjectsへの変更要求はない。表示変更や再計算の比較はコピー側で行う。
4. [Google Chat API の構成](https://console.cloud.google.com/apis/api/chat.googleapis.com/hangouts-chat) で表示名、正方形画像のHTTPS URL、説明を設定。対話機能はオフ。保存後、設定可能な公開範囲を検証者に限定し、試験者が追加・既存DMの有無を記録。対話オン用のVisibility手順がオフでも現れるとは仮定しない。DMがない場合はF46までとし、投稿はアプリ参加済みの検証先だけ。〔29・37・51・55〕

### 4.2　ブックの再現条件

|タブ|内容|
|---|---|
|Projects A〜C|1行目ProjectId、Title、Status。6行以上。文字000031からの連番、1件だけ数値34に000000書式。日本語・引用符・等号・プラス・アンパサンド・井桁・パーセント・改行・前後空白。空セルと ="" を別行。|
|Projects D〜G|Amount、DueDate、ContactAt、WorkTime。0・小数・負・16桁超・通貨・未入力、日付と文字2026-12-14と空、日時、9:30と経過25:00:00。|
|Projects H〜J|Active、Calc、空見出し。標準チェック両値・文字TRUE、=D2*2、=1/0、=NA()、=VLOOKUP("x",A:A,2,FALSE)、先頭引用符で文字 #N/A。Jに値1つ。途中に全空行、末尾から3行空け注記、結合1か所。追加の割合・配列式・自動日付等は検証コピーに用意。|
|Requests|1行目に6列の見出し、次に2行。追記キーは毎回clb-live-で始める。|
|Lab|空の別タブ。C20とD28は別々の初期状態。C20のBだけの行は画面で置く試験マーカー。既存Projectsを転用しない。|
|Load|A1:T5000の固定合成値。列Aはclb-live-連番、他列は固定長文字と数値。式の再計算が混ざらないようにする。|

### 4.3　トークン取得

gcloudを使う例。ローカルに秘密鍵を書き出さず、SAのGoogle管理鍵で署名する。署名実行者には対象テストSAに対する iam.serviceAccounts.signJwt 権限が必要。通常の gcloud auth print-access-token だけでは下記の3スコープを個別指定した比較にはならない。gcloudの署名は自動ヘッダーのため、kidなしの厳密な比較だけは別途、担当者側の既存署名処理と承認済みの鍵管理環境が必要。〔41・46・47・72〕

PowerShell 7で gcloud auth login を行い、対象プロジェクトを選択。下記を同じプロセスで実行する。短命の署名済みJWTはユーザー専用の一時領域で扱い、鍵そのものは生成・保存しない。

```powershell
$sa = Read-Host '検証用SAメール'
$scopes = @{
  CLB_GOOGLE_SHEETS_TOKEN = 'spreadsheets'
  CLB_GOOGLE_SHEETS_READONLY_TOKEN = 'spreadsheets.readonly'
  CLB_GOOGLE_CHAT_TOKEN = 'chat.bot'
}
$endpoint = 'https://oauth2.googleapis.com/token'
foreach ($item in $scopes.GetEnumerator()) {
  $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
  $claim = @{iss=$sa; scope=('https://www.googleapis.com/auth/' + $item.Value)
    aud=$endpoint; iat=$now; exp=($now+3600)}
  $src = New-TemporaryFile
  $dst = $src.FullName + '.jwt'
  try {
    $claim | ConvertTo-Json -Compress | Set-Content -LiteralPath $src.FullName -Encoding utf8NoBOM -NoNewline
    gcloud iam service-accounts sign-jwt $src.FullName $dst --iam-account=$sa
    if ($LASTEXITCODE -ne 0) { throw '署名失敗' }
    $jwt = (Get-Content -LiteralPath $dst -Raw).Trim()
    $form = @{grant_type='urn:ietf:params:oauth:grant-type:jwt-bearer'; assertion=$jwt}
    $reply = Invoke-RestMethod -Method Post -Uri $endpoint -Body $form -ContentType 'application/x-www-form-urlencoded'
    [Environment]::SetEnvironmentVariable($item.Key,$reply.access_token,'Process')
    if ($item.Value -eq 'spreadsheets') { $env:CLB_GOOGLE_ASSERTION_JWT = $jwt }
  } finally {
    Remove-Item -LiteralPath $src.FullName,$dst -Force -ErrorAction SilentlyContinue
  }
}
```

Sheetsのみならchat.botの行を除く。VS Codeを全ウィンドウ終了後、同じシェルから code で起動。期限前に再取得。E40・E41の追加変数は該当条件の署名済みassertionのみ。無効化・削除済み鍵の対照は既に存在する検証用証跡がある場合に限る。E42〜45とH70の別認証はキット冒頭の対応するプロセス変数を使う。試験後はプロセスを終了。REST Clientの履歴・ログ・画面共有に秘密が残らない隔離環境を使用。〔68〕

D39aは任意で、Drive APIが有効な場合にdrive.metadata.readonlyをCLB_GOOGLE_DRIVE_TOKENに設定。G60a・bは管理者承認済みの場合だけchat.app.messages.readonlyをCLB_GOOGLE_CHAT_LIST_TOKENに設定する。設定していない条件の要求は送らない。

### 4.4　順序と判定

1. A01b → projectsId、requestsId、testId、last。A02〜B18、H61〜65で参照。H61ではゼロの欠落と空オブジェクトを区別し、A列キーを配列の添字に対応付ける。負荷比較は同じデータ・通信条件で単発3回の中央値、HTTP本文の展開前後、失敗回数を別記。
2. C19〜26 → updatedRangeの行をrへ。各回のtableRange・更新数・注記位置を前後比較。変更対象は合成データだけ。G58で結果が不明なら同じキーの存在を記録。
3. D28a → D27a → 対象行rからstart=r−1、end=r、nextEnd=r+1。D27bまたはH66a → mid。H68a/bでキーと位置を照合。D28の各組は操作ごとに独立。D29・H71は式の文字列と書式を前後比較。D30の0件試験はH67またはH69で消えたIDを使用。H69は他の編集がない状態で1回ずつ。H73で台帳と照合し試験分だけ片付ける。Lab・Load・コピーは専用であることを確かめ、作成者が画面で試験分を片付ける。
4. F55 → F46aのnameからspaces/を除いた値をspaceへ。F49は両ID固定。F50aはUUIDのみ変更、F50bは保存値を比較。その他は毎回両IDを更新する。429、5xx、3xxは自然発生時の記録にとどめる。

**証跡1件の書式**

```text
項目・要求番号 ／ 日時（JST、ミリ秒） ／ 検証条件・スコープ
操作前の状態 ／ 画面操作 ／ 操作後の状態
要求　メソッド・URL・ヘッダー全行・空行・本文
応答　HTTPステータス・ヘッダー全行・空行・本文
経過時間 ／ 応答バイト ／ 判定 ／ 再現回数 ／ 例外
```

ブックは <spreadsheet-id>、利用者は users/000000000000000000001、メールは example.com、プロジェクト・スペース・ホスト・目印は一貫した仮名。URL、Location、error.message、details、本文中の埋込みも対象。Authorization、Cookie、JWT、assertion、アクセストークン、署名、鍵は全体を伏せる。欠落・null・空文字・0・falseは書き替えない。

<a id="refs"></a>

## 5　参照資料と原文

番号は本文の参照ID。基準日は閲覧日。引用符を分けた断片は原文の別の箇所。APIの設計指針〔49・50〕はサービス個別の実装保証と区別する。


<a id="s1"></a>

**〔1〕** [Read, write, and search metadata](https://developers.google.com/workspace/sheets/api/guides/metadata)　閲覧 2026-12-16　“Sheet7!A7:Z7” ／ “Each sheet within a spreadsheet” ／ “30,000 characters”

<a id="s2"></a>

**〔2〕** [Google Sheets API Overview](https://developers.google.com/workspace/sheets/api/guides/concepts)　閲覧 2026-12-16　“Single quotes are required for sheet names with spaces or special characters.”

<a id="s3"></a>

**〔3〕** [Use field masks](https://developers.google.com/workspace/sheets/api/guides/field-masks)　閲覧 2026-12-16　“sheets.properties(sheetId,title,sheetType,gridProperties)”

<a id="s4"></a>

**〔4〕** [Method: spreadsheets.get](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/get)　閲覧 2026-12-16　“This parameter is ignored if a field mask was set in the request.” ／ “https://www.googleapis.com/auth/spreadsheets.readonly”

<a id="s5"></a>

**〔5〕** [Sheets · Sheet / GridData](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/sheets)　閲覧 2026-12-16　“The first row this GridData refers to, zero-based.” ／ “The first column this GridData refers to, zero-based.” ／ “This field cannot be changed once set.”

<a id="s6"></a>

**〔6〕** [Cells](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/cells)　閲覧 2026-12-16　“If the effective format is the default format, effective format will not be written.”

<a id="s7"></a>

**〔7〕** [Other](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/other)　閲覧 2026-12-16　“Represents a double value.” ／ “Corresponds to the `#DIV/0` error.” ／ “in the spreadsheet's locale”

<a id="s8"></a>

**〔8〕** [REST Resource: spreadsheets.developerMetadata](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.developerMetadata)　閲覧 2026-12-16　“If the associated object is deleted then its metadata is deleted too.” ／ “a single row or column” ／ “the developer project that created the metadata”

<a id="s9"></a>

**〔9〕** [REST Resource: spreadsheets.values](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values)　閲覧 2026-12-16　“Null values will be skipped.” ／ “To set a cell to an empty value, set the string value to an empty string.”

<a id="s10"></a>

**〔10〕** [Method: spreadsheets.values.get](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/get)　閲覧 2026-12-16　“A1 notation or R1C1 notation”

<a id="s11"></a>

**〔11〕** [Method: spreadsheets.values.batchGet](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/batchGet)　閲覧 2026-12-16　“A1 notation or R1C1 notation”

<a id="s12"></a>

**〔12〕** [Method: spreadsheets.values.append](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/append)　閲覧 2026-12-16　“Values are appended after the last row of the table.” ／ “Rows are inserted for the new data.”

<a id="s14"></a>

**〔14〕** [Usage limits](https://developers.google.com/workspace/sheets/api/limits)　閲覧 2026-12-16　“All Sheets requests are applied atomically.” ／ “we recommend a 2 MB maximum payload.”

<a id="s15"></a>

**〔15〕** [Troubleshoot API errors](https://developers.google.com/workspace/sheets/api/troubleshoot-api-errors)　閲覧 2026-12-16　“Limit the number of concurrent requests to the API per spreadsheet to 1 request per second.”

<a id="s16"></a>

**〔16〕** [Requests](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/request)　閲覧 2026-12-16　“The dimensions to delete from the sheet.” ／ “The range of cells to delete.” ／ “The coordinate to start writing data at.” ／ “The range to write data to.”

<a id="s17"></a>

**〔17〕** [Responses](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/response)　閲覧 2026-12-16　“The developer metadata that was created.” ／ “The metadata that was deleted.”

<a id="s18"></a>

**〔18〕** [Method: spreadsheets.batchUpdate](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/batchUpdate)　閲覧 2026-12-16　“the updates in the request will be applied together atomically”

<a id="s19"></a>

**〔19〕** [Method: spreadsheets.values.batchGetByDataFilter](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/batchGetByDataFilter)　閲覧 2026-12-16　“https://www.googleapis.com/auth/spreadsheets” ／ “Ranges that match any of the data filters in the request will be returned.”

<a id="s20"></a>

**〔20〕** [Method: spreadsheets.values.batchUpdateByDataFilter](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/batchUpdateByDataFilter)　閲覧 2026-12-16　“the specified values are applied to all of those ranges.” ／ “existing values in the matched ranges remain unaffected.”

<a id="s21"></a>

**〔21〕** [Method: spreadsheets.developerMetadata.search](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.developerMetadata/search)　閲覧 2026-12-16　“The metadata matching the criteria of the search request.” ／ “https://www.googleapis.com/auth/spreadsheets”

<a id="s22"></a>

**〔22〕** [Method: spreadsheets.developerMetadata.get](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.developerMetadata/get)　閲覧 2026-12-16　“Requires one of the following OAuth scopes:” ／ “https://www.googleapis.com/auth/spreadsheets”

<a id="s23"></a>

**〔23〕** [DataFilter](https://developers.google.com/workspace/sheets/api/reference/rest/v4/DataFilter)　閲覧 2026-12-16　“Limits the selected developer metadata to that which has a matching”

<a id="s24"></a>

**〔24〕** [DateTimeRenderOption](https://developers.google.com/workspace/sheets/api/reference/rest/v4/DateTimeRenderOption)　閲覧 2026-12-16　“counts the days since December 30th 1899.”

<a id="s25"></a>

**〔25〕** [ValueRenderOption](https://developers.google.com/workspace/sheets/api/reference/rest/v4/ValueRenderOption)　閲覧 2026-12-16　“Values will be calculated, but not formatted in the reply.”

<a id="s26"></a>

**〔26〕** [ValueInputOption](https://developers.google.com/workspace/sheets/api/reference/rest/v4/ValueInputOption)　閲覧 2026-12-16　“The values the user has entered will not be parsed and will be stored as-is.”

<a id="s27"></a>

**〔27〕** [REST Resource: spreadsheets](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets)　閲覧 2026-12-16　“The time zone of the spreadsheet”

<a id="s28"></a>

**〔28〕** [Method: spreadsheets.values.batchUpdate](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/batchUpdate)　閲覧 2026-12-16　“The total number of cells updated.”

<a id="s29"></a>

**〔29〕** [Method: spaces.findDirectMessage](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces/findDirectMessage)　閲覧 2026-12-16　“If no direct message space is found, returns a `404 NOT_FOUND` error.”

<a id="s30"></a>

**〔30〕** [Method: spaces.setup](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces/setup)　閲覧 2026-12-16　“user authentication” ／ “singleUserBotDm”

<a id="s31"></a>

**〔31〕** [Method: spaces.create](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces/create)　閲覧 2026-12-16　“App authentication” ／ “administrator approval” ／ “https://www.googleapis.com/auth/chat.app.spaces.create”

<a id="s32"></a>

**〔32〕** [Method: spaces.messages.create](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces.messages/create)　閲覧 2026-12-16　“Subsequent requests with the same request ID return the existing message” ／ “Contains up to 63 characters and only lowercase letters, numbers, and hyphens.”

<a id="s33"></a>

**〔33〕** [Method: spaces.messages.get](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces.messages/get)　閲覧 2026-12-16　“If you've set a custom ID for your message” ／ “a message the Chat app has access to”

<a id="s35"></a>

**〔35〕** [Format messages](https://developers.google.com/workspace/chat/format-messages)　閲覧 2026-12-16　“Chat apps can also mention users that haven't joined the space”

<a id="s36"></a>

**〔36〕** [Usage limits](https://developers.google.com/workspace/chat/limits)　閲覧 2026-12-16　“Message writes per minute” ／ “Writes per second”

<a id="s37"></a>

**〔37〕** [Configure a Google Chat app](https://developers.google.com/workspace/chat/configure-chat-api)　閲覧 2026-12-16　“leave Enable interactive features turned off and skip to the next step.”

<a id="s38"></a>

**〔38〕** [Authenticate and authorize Chat apps and Google Chat API requests](https://developers.google.com/workspace/chat/authenticate-authorize)　閲覧 2026-12-16　“Lets Chat apps view chats and send messages.”

<a id="s39"></a>

**〔39〕** [Method: spaces.messages.list](https://developers.google.com/workspace/chat/api/reference/rest/v1/spaces.messages/list)　閲覧 2026-12-16　“If empty, there are no subsequent pages.”

<a id="s40"></a>

**〔40〕** [Identify and specify Google Chat users](https://developers.google.com/workspace/chat/identify-reference-users)　閲覧 2026-12-16　“service accounts don't support email aliases”

<a id="s41"></a>

**〔41〕** [Using OAuth 2.0 for Server to Server Applications](https://developers.google.com/identity/protocols/oauth2/service-account)　閲覧 2026-12-16　“Key ID is optional” ／ “Invalid JWT Signature.” ／ “This value has a maximum of 1 hour after the issued time.”

<a id="s42"></a>

**〔42〕** [REST Resource: files](https://developers.google.com/workspace/drive/api/reference/rest/v3/files)　閲覧 2026-12-16　“This is currently only available for files with binary content in Google Drive.”

<a id="s43"></a>

**〔43〕** [Create a Google Cloud project](https://developers.google.com/workspace/guides/create-project)　閲覧 2026-12-16　“Click Create.”

<a id="s44"></a>

**〔44〕** [Enable Google Workspace APIs](https://developers.google.com/workspace/guides/enable-apis)　閲覧 2026-12-16　“Click Enable.”

<a id="s45"></a>

**〔45〕** [Create access credentials](https://developers.google.com/workspace/guides/create-credentials)　閲覧 2026-12-16　“Click Create service account.”

<a id="s46"></a>

**〔46〕** [gcloud iam service-accounts sign-jwt](https://docs.cloud.google.com/sdk/gcloud/reference/iam/service-accounts/sign-jwt)　閲覧 2026-12-16　“sign a JWT with a managed service account key”

<a id="s47"></a>

**〔47〕** [gcloud auth login](https://docs.cloud.google.com/sdk/gcloud/reference/auth/login)　閲覧 2026-12-16　“Obtains access credentials for your user account via a web-based authorization flow.”

<a id="s48"></a>

**〔48〕** [Troubleshoot issues with shared drives - Google Workspace Learning Center](https://support.google.com/a/users/answer/12382709?hl=en)　閲覧 2026-12-16　“you can’t share with people outside your organization.”

<a id="s49"></a>

**〔49〕** [AIP-193: Errors](https://google.aip.dev/193)　閲覧 2026-12-16　“the primary way to send a machine-readable identifier.”

<a id="s50"></a>

**〔50〕** [AIP-158: Pagination](https://google.aip.dev/158)　閲覧 2026-12-16　“including zero results”

<a id="s51"></a>

**〔51〕** [Authenticate as a Google Chat app](https://developers.google.com/workspace/chat/authenticate-authorize-chat-app)　閲覧 2026-12-16　“no administrator approval is required”

<a id="s52"></a>

**〔52〕** [Method: spreadsheets.values.batchClearByDataFilter](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets.values/batchClearByDataFilter)　閲覧 2026-12-16　“Only values are cleared”

<a id="s53"></a>

**〔53〕** [Service accounts overview](https://docs.cloud.google.com/iam/docs/service-account-overview?hl=en)　閲覧 2026-12-16　“Service accounts do not belong to your Google Workspace domain”

<a id="s55"></a>

**〔55〕** [Send a message using the Google Chat API](https://developers.google.com/workspace/chat/api/guides/v1/messages/create)　閲覧 2026-12-16　“The Chat app must be a member of the space.”

<a id="s57"></a>

**〔57〕** [Method: spreadsheets.getByDataFilter](https://developers.google.com/workspace/sheets/api/reference/rest/v4/spreadsheets/getByDataFilter)　閲覧 2026-12-16　“used to select which ranges to retrieve from the spreadsheet.”

<a id="s64"></a>

**〔64〕** [Turn Google Chat notifications on or off - Computer - Google Chat Help](https://support.google.com/chat/answer/7655718?hl=en)　閲覧 2026-12-16　“you won’t receive notifications.”

<a id="s65"></a>

**〔65〕** [Basic writing](https://developers.google.com/workspace/sheets/api/samples/writing)　閲覧 2026-12-16　“to avoid changing some existing cells by setting the corresponding array elements to `null`” ／ “Sheet1!A1:E1” ／ “Sheet1!A1:D2” ／ “Sheet1!A3:D4”

<a id="s66"></a>

**〔66〕** [DimensionRange](https://developers.google.com/workspace/sheets/api/reference/rest/v4/DimensionRange)　閲覧 2026-12-16　“All indexes are zero-based.” ／ “the start index is inclusive and the end index is exclusive.”

<a id="s67"></a>

**〔67〕** [Date and number formats](https://developers.google.com/workspace/sheets/api/guides/formats)　閲覧 2026-12-16　“based on the spreadsheet's `timeZone`”

<a id="s68"></a>

**〔68〕** [REST Client - Visual Studio Marketplace](https://marketplace.visualstudio.com/items?itemName=humao.rest-client)　閲覧 2026-12-16　“Don't follow the 3XX response as redirects”

<a id="s72"></a>

**〔72〕** [Method: projects.serviceAccounts.signJwt](https://docs.cloud.google.com/iam/docs/reference/credentials/rest/v1/projects.serviceAccounts/signJwt)　閲覧 2026-12-16　“The signed JWT.”

<a id="sum"></a>

## 6　集計

**資料で決着　16件**　4、9、21、22、26、32、33、35、36、37、39、47、60、65、70、72

**実測が要る　57件**　複数問を含む項目は未決の観察点を示す。
|番号|何を見れば決着するか|要求|
|---|---|---|
|1|一覧用と旧指定の全文・列数|A01a〜A01b|
|2|0と非0のID、結合の開始位置、行数の有無|A02a|
|3|改名前後・再作成・複製・ファイルコピーのID対|A03a〜A03b|
|5|一重と二重のHTTP結果・取得元タイトル|A05a〜A05b|
|6|3状態のHTTP・status・伏せたmessage|A06a〜A06c|
|7|行数、配列長、空行・注記の位置|B07a|
|8|H列の型と日付・時刻・割合の数値|B08a|
|10|入力原文と応答本文の数値トークン|B10a|
|11|3セルの入力値・計算値・省略|B11a〜B11b|
|12|3種のエラーと文字の型・全文|B12a〜B12b|
|13|起点・展開先・等号文字の入力値|B13a〜B13c|
|14|自動日付と既定書式のtype有無|B14a|
|15|固定日時と再計算式を分けた時差・ミリ秒|B15a|
|16|結合内の全座標と非表示キーの残否|B16a〜B16b|
|17|10万セルの本文バイト・経過時間|B17a|
|18|同時編集時に先頭・末尾の世代が混ざるか|B18a|
|19|4更新指標と書き戻し内容|C19a〜C19b|
|20|空行・注記・結合・J列・A欠落別のtableRangeとupdatedRange|C20a〜C20e|
|23|保存型・表示・数式化・前行の書式|C23a〜C23b|
|24|新行のnumberFormatとdataValidation|C24a|
|25|別キーの出現数、欠落、重複、範囲衝突|C25a〜C25b|
|27|指定・自動ID、重複時エラーと返却location|D27a〜D27c|
|28|操作ごとのID、位置、同じキーの有無|D28a〜D28w|
|29|数式を挟んだnullと空文字の差、応答全文|D29a〜D29c|
|30|0件のHTTPと2行の実値・件数|D30a〜D30b|
|31|2段と1段で移動後に変化したキー|D31a〜D31c|
|34|UIでの表示・削除と検索結果、別プロジェクトとの差|D34a|
|38|保護別・strict別のHTTPと再読値|D38a〜D38e|
|40|kid有無、期限境界、expires_inと伏せた全文|E40a〜E40c|
|41|条件別HTTP・error・error_description|E41a〜E41f|
|42|期限切れ・失効別の認証ヘッダー|E42a〜E42b|
|43|サービス別の直接JWTと交換済みBearerの差|E43a〜E43b|
|44|無効・契約制限・ポリシー別のdetails|E44a〜E44b|
|45|組織例外、共有操作の可否と実際の読取|E45a|
|46|各ユーザー状態とname・HTTP・status|F46a〜F46d|
|48|同一テスト人物のID照合とメール指定結果|F48a〜F48b|
|49|同一・変更本文のname、GET結果、時間差|F49a〜F49c|
|50|別UUIDで重複、63・64文字、DMとスペースのGET|F50a〜F50f|
|51|URLのリンク先、境界前後のUTF-8バイトとHTTP|F51a〜F51c|
|52|参加状態ごとの応答とリンク表示・通知|F52a〜F52e|
|53|通知設定を切替えた端末での表示|F53a|
|54|自然発生429の本文とヘッダー|F54a|
|55|保存、組織内での発見・追加、DM検索の順|F55a|
|56|400・403・404・429・500・503別の本文とID混入|G56a〜G56b|
|57|detailsのquota情報とRetry-After有無|G57a|
|58|失敗キーが後続の読取に存在するか|G58a|
|59|自動追従なしの初回HTTPとLocation有無|G59a|
|61|3マスクと開始行違いの生JSON・配列位置|H61a〜H61e|
|62|type別のmessageとformattedValue・画面表示|H62a|
|63|空文字式、false、0のフィールド有無|H63a|
|64|同じA1:T5000の値・グリッド・分割差|H64a〜H64c|
|66|自動採番と2行指定時のエラー|H66a〜H66b|
|67|ID方式とkey＋GUID方式で削除直後に再送|H67a〜H67b|
|68|空の末尾列を含むrangeと検索位置、0件応答|H68a〜H68b|
|69|削除前後のGET・search、上書き貼付の両行|H69a〜H69b|
|71|B・Dだけ変更後のA・C・Eの式と書式|H71a〜H71b|
|73|残したIDだけの削除と他IDの残存、画面差|H73a〜H73d|


### 依頼外で実装に効く挙動

- fields指定時にはincludeGridDataが無視される。要求したマスクにない項目は、元のセルの空白と区別がつかない。〔4〕
- updateCellsにrangeを渡し、データが指定範囲に満たない場合、残った範囲のマスク対象フィールドがクリアされる。values系の短い配列の保持規則とは異なる。〔16・20〕
- Chatの同一要求IDの応答は送信内容を反映した不完全なものになり得る。保存済みデータの読み返しと意味が異なる。〔32・33〕
- Chatのサイレントメッセージにメンションを含めるとエラーになる。〔35〕
