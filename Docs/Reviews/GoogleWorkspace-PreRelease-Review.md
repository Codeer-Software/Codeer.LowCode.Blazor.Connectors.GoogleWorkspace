# リリース前の総点検 (繰り返し) の記録

リポジトリの全体を、これまでの経緯を知らない状態から点検し、指摘を直し、また点検する、を指摘が無くなるまで繰り返した記録。
ブランチ `pre-release-review` で行った。巡ごとに、点検の結果と、直したこと・直さなかったことを書く。

## 進め方

- 点検は、巡ごとに、この会話の経緯を渡していない点検役 (別のコンテキストの Claude) に、領域を分けて頼んだ。渡したのは、リポジトリと、`CLAUDE.md`・`Docs/TODO.md`・`Docs/VerifiedBehavior.md` を先に読むことだけ
- 領域: (a) 送信・鍵・設定・Chat・`.Extras`、(b) スプレッドシートの読み出し・集計・メタ情報のファイル、(c) スプレッドシートの書き込みとモック、(d) パッケージ・利用者向けの文書・デザイナと Example の結線・公開リポジトリとしての点検 (実物の ID・鍵・改行と文字コード)
- 点検役の指摘は、1 つずつコードを読んで確かめてから、ここに載せた。`CLAUDE.md` の「制限」「決めてあること」と `Docs/TODO.md` に既にあることは、指摘にしていない
- 点検役は、ファイルを書き換えず、実物の Google へ要求を送らない。この記録の指摘は、どれもコードと文書を読んで見つけたもので、実物では確かめていない (実物の応答に関わる指摘は無かった)

## 1 巡目

基準を破る不具合 (別の行・列に書く、書き込みを 2 回送る、秘密が文言に出る、実物の ID が入っている) は、見つからなかった。小さい指摘が 21 件。

### 直すもの

| 番号 | 所 | 内容 |
|---|---|---|
| 1-1 | `GoogleServiceAccount.Create` | 公開鍵の PEM (`-----BEGIN PUBLIC KEY-----`) が、鍵の検証を通る (`RSA.ImportFromPem` は公開鍵も読む)。最初のトークンの取得で、署名が `CryptographicException` になり、`GoogleWorkspaceException` でない例外がコネクターの外へ出る。`GoogleChatNotifier.SendAsync` は、何も送っていないのに `Unknown` (`NotConfirmed`) を返す |
| 1-2 | `GoogleClient` のトークンの取得 | トークンの口が `Retry-After` に 60 秒を超える値を返したとき、待たずに失敗にするのでなく、自前の間隔 (1・2・4 秒) でやり直す (API の要求は、待たずに失敗にする。そろっていない) |
| 1-3 | `GoogleChatNotifier`・`GoogleChatMembers` のコンストラクター | 鍵を読んだ後の設定の検証 (時間切れ・スペース・オリジン・URL) が例外になると、読んだ鍵 (`RSA`) を破棄しない |
| 1-4 | `GoogleSheetsMetadataFile.Parse` | `Name` が無い・空の表を、黙って飛ばす (`CLAUDE.md` は、名前の誤りは例外、としている)。次のメタ情報の更新で、その表の `KeepType` の型が、黙って推定に戻る |
| 1-5 | `QueryExecutor.Sum` (`SheetsValues.ToDecimal`) | 文字の列の合計・平均で、文字 `1,5` が 15、`1,2,3` が 123 として数えられる (`Convert.ToDecimal` は桁区切りを読む)。条件の変換 (`TryConvert`) は、同じ文字を数として読まない |
| 1-6 | `SheetsValues.FromSerial` | 範囲の上の端 (9999-12-31 23:59:59.9995 以降) のシリアル値で、丸めた後の値が範囲を出て、`ArgumentOutOfRangeException` になる (行と列を示す例外にならない) |
| 1-7 | `GoogleSheetsConnection` のグリッドの応答の読み取り | `properties` がオブジェクトでない・`startRow` が整数でない応答で、`Unexpected(...)` でなく .NET の例外になる (実物は返さない形。手前のプロキシの応答など) |
| 1-8 | `GoogleSheetsConnector.DeleteAsync` | 目印を付けた後に、目印だけが無くなったとき (目印の掃除を、ほかの人が同じときに行った)、行が残っているのに、削除が成功で返る。更新は `IsUpdated=false` (ホストがエラーにする) なので、削除だけが黙る |
| 1-9 | `GoogleSheetsConnector` の目印を外す所 | 書く要求が 429 で 4 回断られた後、`finally` の目印を外す要求も、同じ割り当てに掛かって 4・8・16 秒待つ。エラーが利用者に届くまでの時間と、書き込みの錠を持つ時間が、倍になる |
| 1-10 | `GoogleSheetsConnector.InsertAsync` | 数値のキーに `1.00` を渡すと、追加の結果のキーが `1.00` で返る (その後の読み出しは `1`)。追加の直後だけ、レコードの Id の文字が違う |
| 1-11 | `GoogleSheetsConnector.UpdateAsync` | キーを、キーの列の型に変換できない値 (数値のキーに `abc`) に変える更新の文言が、「空にできない」になる |
| 1-12 | `Example/Tools/UpdateMetadata` | 接続文字列の `Provider` が `GoogleSheets` でないと、`Single()` の例外 (スタック トレースつき) で終わる |
| 1-13 | `Docs/Example.md` | SeleniumTest を「`dotnet test` で流せます」とだけ書いている。Example のサーバーを差分なしでビルドし直す手順が無いと、全部のテストが、クライアントが起動しないエラーで失敗する |
| 1-14 | `Docs/GoogleChat.md` | `MentionApi` の見本の 3 つ目の引数が、定義の無い `openScope` (Example は `null`) |
| 1-15 | `Docs/TODO.md` | 添付ファイルの案の「3 つ目のパッケージ」(`.Extras` が既に 3 つ目) |
| 1-16 | `Docs/TODO.md` の 2 | パッケージに入る README の「NuGet にはまだ公開していません」の 1 行と、README の相対リンク (nuget.org のページでは開けない) を、公開の手順に入れていない |

### 直さないもの (理由)

| 番号 | 所 | 内容と、直さない理由 |
|---|---|---|
| 1-17 | `GoogleSheetsConnection.Settings` | 公開の `Settings` が、書き換えられる設定のオブジェクトをそのまま返す (接続を作った後に書き換えると、検証を通らずに使われる)。公開する型の形の話で、ホストが書き換える理由が無い。形を変えるかは、公開の前に担当者が決める (`Docs/TODO.md` の 4 に書く) |
| 1-18 | `GoogleChatNotification` ほかの位置指定のレコード | 後から項目を足すと、コンストラクターの形が変わり、ビルド済みの呼ぶ側が動かなくなる。1-17 と同じく、公開する型の形の話 (同じ所に書く) |
| 1-19 | `GoogleChatNotifier`・`GoogleChatMembers`・`GoogleSheetsConnection` | `HttpClient` と鍵を持つのに `IDisposable` でない。どれも、アプリの中で 1 つを使い回す前提 (文書と Example がその形)。1-17 と同じ所に書く |
| 1-20 | 鍵のファイルの差し替えの見分け | 更新日時と大きさが同じ差し替えは、気づかない。日時を保つ写し方で、大きさも同じ鍵に替えたときだけで、起動し直せば直る。`Docs/GoogleSheets.md` に 1 文を足すだけにする (1 巡目の直しに入れる) |
| 1-21 | `GoogleChatMentionNotifier` のリンク | レコードの Id が `..` だと、リンクのパスが 1 つ上になる (`%2E%2E` にしても、`Uri` が畳む)。リンクは許可したオリジンの中のままで、違う画面が開くだけ。直さない |

読み出しの側で、テストの無い所 (日付の区切りの集計・`Having`・`CountDistinct`・2 段の結合・`NOT EXISTS`・Z 列より右の列・1900-03-01 より前のシリアル値・日本語やドイツ語のカルチャでの実行) は、コードを読んだ限り正しい、という報告だった。足すかは 2 巡目の後で決める。
