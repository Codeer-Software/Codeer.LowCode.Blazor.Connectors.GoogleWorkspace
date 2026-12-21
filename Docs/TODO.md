# TODO

残っているのは次の 4 つです。1〜3 は、このリポジトリの外のもの (実物の Google・公開の判断・Extras の口) が揃うのを待っています。4 は 1 の後に始める機能の追加です。
済んだら消して、CLAUDE.md の「確認済み・未確認・未実装」も直してください。

## 1. 実物の Google での確かめ

**揃うもの**: 検証用の Google Cloud のプロジェクト (Sheets API・Chat API を有効) とサービス アカウントの鍵、業務のデータの無いスプレッドシート、Chat を試すなら Workspace の組織と Chat アプリの設定。
追加調査の依頼書 `Docs/04-GoogleWorkspace-ResearchRequest.md` (REQ-01) の項目は、外部の回答を待たずに、自分たちで実物に送って確かめる。
環境の作り方・実測の順・結果は `Docs/TestEnvironment.md`。

**進み具合 (2026-12-18)**:

- 済み: 会社の Google Workspace の組織の中に検証用のプロジェクト・サービス アカウント・ブックを作った。REQ-01 のうちスプレッドシートの土台
  (タブの一覧・グリッドの読み出し・型の推定・目印で指す更新と削除・追記・目印が行と一緒に動くか。`Docs/TestEnvironment.md` の 6 章の順 1〜10) を実測し、
  Live テストの Sheets の 3 件が成功した。コネクターのコードを直す所は出ていない。違っていたモックの応答の形と文書は直した (`.Test` の `MockShapeTest` が実測の形を見張る)
- 残り:
  - エラーの残り (400 / 401 / 403 / 404 とトークンの口のエラーは 2026-12-18 に済み。ゴミ箱に入れたブック・期限の切れたトークン・取り消したトークン・無効にしたサービス アカウント・消した鍵は、片付けのとき (2026-12-18・21) に済み): `kid` つきの JWT (キットの `E40b`)、429・5xx
  - Chat の残り (準備・投稿の実測・本文の大きさの境目・無いスペース・アプリのいないスペースと外したスペース・メールアドレスでの指定・全員へのメンション・通知の出方 (ブラウザー)・リンクの見え方・Live テストの 2 件は 2026-12-18 に済み):
    アプリを入れていない実在の利用者 (利用者 B。保留 = キットの `F46b`・`F52d`。利用者 B を用意すれば行える。片付けの後なので、Chat の準備のやり直しが要る)・429 (`F54`。出たときに控える)・スマートフォンでミュートしたとき・通知を止めたときの通知の出方 (ミュートしていないときの投稿は、Gmail アプリでどれも通知が出て見えた。担当者が見た) (インタラクティブ機能をオフにした後の投稿は、2026-12-18 に済み)
  - (コピーのブックで見る項目・セルのエラーのほかの種類・5,000 行のタブは 2026-12-18 に済み。大きい応答は gzip で受け取るように直した。配列数式の列がある表への追加で配列数式が壊れる不具合と、流し込み先の列が読み取り専用にならない不具合を直した)
  - `LOADING` のエラー・`ARRAYFORMULA` 以外が流し込む列 (`QUERY`・`IMPORTRANGE` など)
  - 直していない所 (`Docs/GoogleSheets.md` の「制限」): 更新で値を消すと、何も無いセルでなく空の文字のセルになる (`""` を送るため。消す専用の要求に変えるかは未定)
  - (下の手順の 4 (Example を実物につなぐ) は 2026-12-18 に済み。残りは、デザイナの手順と `start-example.ps1` を実物で通すこと・本番の設定での文言)
  - 片付け (`Docs/TestEnvironment.md` の 8 章「片付けた結果」) は、2026-12-18・21 に進めた (鍵は 2 つとも消してある)。**残りは、検証のためにもらった特権管理者の権限を返すこと** (会社の管理者に頼む)
    残したプロジェクト・サービス アカウント (Sheets 用は無効)・Live 用のブックを使わなくなったら、消す。ゴミ箱に入れたブック 2 つは、ゴミ箱を空にするまで残る

**手順**:

1. 実測で前提と違う所が見つかったら、**コード・モック・文書の 3 か所で** 直す (コネクター `Source/...Server`・モック `Source/GoogleWorkspace.Mock`・`Docs/GoogleSheets.md`・`Docs/GoogleWorkspaceMock.md`・CLAUDE.md)。
   モックを直したら、モックの上で通っていたテストが実物の振る舞いに合っているかも見直し、実測した形を `MockShapeTest` に足す
2. スプレッドシートにタブを 2 つ作る (見出しと行はモックの `mock-data.json` と同じ。`Docs/Example.md` の 1)。サービス アカウントに編集者で共有する
3. 環境変数を入れて Live テストを流す (`Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test/Live/`。無ければ Ignore になる。値はどこにも書き残さない)
   - `ConnectionStrings__GoogleSheetsLive` = 接続文字列 (`Sheets=Projects:<gid>:ProjectId,Requests:<gid>:OperationId`)。読み出しのテストが動く
   - `GoogleWorkspaceTest__AllowWrite=1` と接続文字列の `AllowWrite=true` = 追加・更新・削除のテストも動く (足す行のキーは `clb-live-` で始まり、最後に消す)
   - `GoogleWorkspaceTest__ChatKeyFile`・`GoogleWorkspaceTest__ChatSpace`・`GoogleWorkspaceTest__AllowSend=1` = Chat の投稿のテスト (投稿は消せないので、テスト用のスペースに残る)

   ```bash
   dotnet test Source/Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test --no-build --filter "FullyQualifiedName~.Live."
   ```

4. Example を実物につないで画面で確かめる (`Docs/Example.md`)。特に、更新・削除の途中で画面から行を並べ替え・挿入・削除したときの動き (目印 = Developer Metadata が行と一緒に動くか) と、セルのエラーの判定
5. 確かめた範囲を CLAUDE.md の「確認済み」と README の注意書きに書く。Live テストは、通らない所があればテストを直さずにコネクターを直す

## 2. NuGet の公開

**揃うもの**: 1 が済んだこと (少なくとも Sheets の読み出しと書き込み) と、公開の判断。

**手順**:

1. README の冒頭の注意書き (実物で確かめた範囲) を、1 で確かめた状態に合わせて直す
2. Server・Designer の csproj の版 (0.1.0)・`PackageReleaseNotes` (英語・機能名 1 行) を確かめる。参照している本体の版が公開済みの最新でよいかを確かめる
3. 公開はユーザーがする

## 3. Extras のメンションから Google Chat へ

**揃うもの**: Extras の「メール以外の届け方」を差し込む口の公開 (Extras のブランチ `feature/mention` の `IPersonalNotifier`・`RichTextFieldDesign.MentionNotifiers` など。2026-12-14 時点で未公開)。
Connectors.M365 の Teams の通知と同じ状況です (M365 の CLAUDE.md の「設計: Teams の通知」と `Docs/ExtrasNotifierRequest.md`)。

**手順**:

1. 公開された Extras の口の型と約束 (宛先の決め方・失敗の返し方・送り直し) を読む
2. 新しいパッケージ (例: `Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Extras`) に、`GoogleChatNotifier` を使う届け方を作る。宛先の `users/数字` を利用者のどの項目から取るかは、Extras の口に合わせて決める
3. Example に結線し、モックの Chat で確かめるテストを足す
4. Extras の変更は Extras の担当がする (このリポから編集しない)

## 4. 読み出しを BigQuery に任せる設定 (大きい表向け)

**ねらい**: 今は条件・並び・結合・exists・集計を全部メモリで行うので、タブを毎回丸ごと読み、`MaxRows` を超えると例外になる。
読み出しだけを BigQuery (スプレッドシートを外部テーブルとして読む SQL) に任せ、書き込みは今の Sheets API のままにすると、検索・結合・集計を Google の側で行える (2026-12-15 に方針だけ決めた。未着手)。

**揃うもの**: 1 が済んだこと (Sheets API の側を実物で確かめてから)。検証用の Google Cloud のプロジェクトで BigQuery を使えること (課金の設定・ジョブを実行する権限)。

**形の案** (実物で確かめていない。下の「先に確かめること」の結果で変わる):

- 既定にしない。接続文字列の任意の設定 (例: `QueryEngine=BigQuery;BigQueryProjectId=...`) で切り替える。書かなければ今のメモリの読み出しのまま (小さい表はメモリの方が速く、利用者の準備も増えない)
- 表は事前に作らず、問い合わせのジョブに外部テーブルの定義 (スプレッドシートの ID・タブの今のタイトルの範囲・メタ情報のファイルの列と型) を毎回付ける。タブは今までどおり sheetId で選べる
- 同じサービス アカウントの鍵で、BigQuery のスコープと Drive の読み取りのスコープを足してトークンを取る
- 本体から来る部品 (条件・結合・exists・集計・並び・ページ) を BigQuery の SQL に訳す。値はパラメータで渡す (文字列を SQL に埋め込まない)
- 更新・削除で書く行を探すのは Sheets API のまま

**先に確かめること** (外部の調査者への依頼に足すか、実物で見る):

1. ジョブに付けた外部テーブルの定義で、サービス アカウントからスプレッドシートを読めるか (要るスコープと権限)
2. 型に合わないセル・エラーのセル・空の行・見出しがどう返るか (今の読み出しはキーの重なり / 空・セルのエラー・型に合わない値を例外にしている。BigQuery 経由で同じ検査をどう保つか)
3. Sheets API で書いた直後の読み出しに遅れが無いか
4. 1 回の問い合わせにかかる時間と費用 (何行からメモリより得になるか)

**見送った案**: Google Visualization の問い合わせ言語 (`/gviz/tq`) は結合ができず、型の混ざった列の値が黙って空になるので採らない。スプレッドシートの数式 (`QUERY`・`XLOOKUP`) で作ったタブは今のコネクターでそのまま読める (読み取り専用) が、画面から入れた条件は渡せない
