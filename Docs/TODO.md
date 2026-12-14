# TODO

残っているのは次の 3 つです。どれも、このリポジトリの外のもの (実物の Google・公開の判断・Extras の口) が揃うのを待っています。
済んだら消して、CLAUDE.md の「確認済み・未確認・未実装」も直してください。

## 1. 実物の Google での確かめ

**揃うもの**: 検証用の Google Cloud のプロジェクト (Sheets API・Chat API を有効) とサービス アカウントの鍵、業務のデータの無いスプレッドシート、Chat を試すなら Workspace の組織と Chat アプリの設定。
外部の調査者への依頼書 `Docs/04-GoogleWorkspace-ResearchRequest.md` の回答があれば先に読む。

**手順**:

1. 依頼書の回答が来たら、前提と違う所を **コード・モック・文書の 3 か所で** 直す (コネクター `Source/...Server`・モック `Source/GoogleWorkspace.Mock`・`Docs/GoogleSheets.md`・`Docs/GoogleWorkspaceMock.md`・CLAUDE.md)。
   モックを直したら、モックの上で通っていたテストが実物の振る舞いに合っているかも見直す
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

1. README の「まだ実物の Google には一度もつないでいません」を、1 で確かめた状態に合わせて直す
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
