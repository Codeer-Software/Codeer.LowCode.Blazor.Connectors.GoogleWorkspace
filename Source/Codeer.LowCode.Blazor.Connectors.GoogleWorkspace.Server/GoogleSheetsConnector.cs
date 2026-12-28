using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.DataIO.Db.Definition;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// Google スプレッドシート 1 つ (データソース 1 つ) を受け持つコネクター。本体が渡す問い合わせを、Sheets API のタブの読み書きにする。
    /// Sheets API には行を絞る条件が無いので、読み出しはタブを丸ごと読み、条件・並び・ページ・件数・結合・集計をメモリで処理する。
    /// ホストは DbAccessor (Codeer.LowCode.Blazor.DbAccess) の Connectors に渡す: <c>new DbAccessor(dataSources) { Connectors = connections.Select(e => new GoogleSheetsConnector(e, metadataFile)).ToArray() }</c>。
    /// 書き込みは接続文字列の AllowWrite=true のときだけ。トランザクションに入らない (1 件ごとに確定し、ロールバックで戻らない)。
    /// 更新は、行に一時の目印 (Developer Metadata) を付けて、目印で指して書く (確かめた後にほかの人が行を並べ替え・挿入・削除しても、別の行に書かない)。
    /// 削除は行番号でしか指せないので、目印の位置を読んでから、「その行に目印があること」を確かめる要求と一緒に消す (行が動いていれば何も消さず、Conflict で伝える)。
    /// 防げないのは、その間にほかの人が同じ行を消したときだけ (詰まって同じ番号に来た行を消す。消したことには気づき、WriteResultUnknown で伝える)。
    /// 追加は、タブを読んでから足す。その間に見出しの上へ空の行を挿し込まれると、足した行が見出しの行の位置に入る (防げない。応答で気づき、WriteResultUnknown で伝える)。
    /// </summary>
    public class GoogleSheetsConnector : IDataSourceConnector
    {
        readonly GoogleSheetsConnection _connection;
        readonly GoogleSheetsMetadataFile? _metadataFile;

        /// <param name="connection">スプレッドシートへの接続 (<see cref="GoogleSheetsConnection.FromDataSources"/>)。</param>
        /// <param name="metadataFile">
        /// 表の定義の出所。指定すると表の定義をこのファイルから読み、スプレッドシートの見出しとセルから作らない (ファイルに無い表は無い)。
        /// デザイナは <see cref="GoogleSheetsMetadataFile.FromProject"/>、Web アプリは <see cref="GoogleSheetsMetadataFile.FromDeployedDesign"/>。
        /// null なら表ごとに最初の 1 回、スプレッドシートから作る。作った定義は接続が持ち、読み出しで見出しの行が定義と違うと分かったときに捨てる
        /// (その読み出しは例外で終わり、次の読み出しで作り直す。定義より右に列が足されただけのときは、定義と違うことにならないので、作り直さない。
        /// 足された列は、アプリを起動し直すか、見出しの変更で定義を作り直すまで、表の定義に出ない)。
        /// </param>
        public GoogleSheetsConnector(GoogleSheetsConnection connection, GoogleSheetsMetadataFile? metadataFile = null)
        {
            _connection = connection;
            _metadataFile = metadataFile;
        }

        internal GoogleSheetsConnection Connection => _connection;

        public string DataSourceName => _connection.Settings.Name;

        // ---------------------------------------------------------------- 定義

        //表の定義。ファイルから読むときも、タブの ID とキーの列は接続文字列の Sheets のものにする
        internal Task<SheetsTableDefinition> GetDefinitionAsync(string table)
        {
            if (_metadataFile == null) return _connection.GetTableDefinitionAsync(table);
            if (!_connection.Settings.Sheets.TryGetValue(table, out var binding)) throw _connection.TableNotInSheets(table);
            var columns = _metadataFile.Load(DataSourceName).GetValueOrDefault(table) ?? throw _metadataFile.TableNotFound(DataSourceName, table);
            return Task.FromResult(SheetsTableDefinition.Create(DataSourceName, table, binding, columns));
        }

        public async Task<List<DbTableDefinition>> GetTableDefinitionsAsync()
        {
            var list = new List<DbTableDefinition>();
            //ファイルから読むときは、ファイルにあって接続文字列の Sheets にもある表
            var names = _metadataFile == null
                ? _connection.Settings.Sheets.Keys.ToList()
                : _metadataFile.Load(DataSourceName).Keys.Where(_connection.Settings.Sheets.ContainsKey).ToList();
            foreach (var name in names.OrderBy(e => e, StringComparer.Ordinal)) list.Add((await GetDefinitionAsync(name)).ToTableDefinition());
            return list;
        }

        //表が無いときは、どこを直せばよいか (接続文字列の Sheets・メタ情報の更新) を入れた例外で伝える
        public async Task<DbTableDefinition?> GetTableDefinitionAsync(string tableName)
            => (await GetDefinitionAsync(tableName)).ToTableDefinition();

        // ---------------------------------------------------------------- 読み出し

        public async Task<ConnectorSelectResult> SelectAsync(ConnectorSelectQuery query)
        {
            var (rows, totalCount) = await QueryExecutor.ReadAsync(new ReadSession(_connection), await QueryPlanner.SelectAsync(query, GetDefinitionAsync));
            return new ConnectorSelectResult { Rows = rows, TotalCount = totalCount };
        }

        public async Task<ConnectorAggregateResult> AggregateAsync(ConnectorAggregateQuery query)
            => await QueryExecutor.AggregateAsync(new ReadSession(_connection), await QueryPlanner.AggregateAsync(query, GetDefinitionAsync));

        // ---------------------------------------------------------------- 書き込み

        string Owner => $"Google Sheets data source '{DataSourceName}'";

        //書けるか (AllowWrite・キーの列のある表)
        async Task<SheetsTableDefinition> GetWritableDefinitionAsync(string table)
        {
            var definition = await GetDefinitionAsync(table);
            if (!_connection.Settings.AllowWrite)
                throw new GoogleWorkspaceException($"{Owner} is read-only. Write AllowWrite=true in the connection string to add, update or delete rows.");
            if (definition.IsReadOnlyTable)
                throw new GoogleWorkspaceException($"Table '{table}' of {Owner} is read-only because no key column is written for it in Sheets of the connection string (TableName:SheetId:KeyColumnHeader).");
            return definition;
        }

        GoogleWorkspaceException KeyNotBound(SheetsTableDefinition definition)
            => new($"A row of table '{definition.Name}' can only be written by its key. Bind the Id field to the column '{definition.KeyColumn}'.");

        /// <summary>
        /// 行を足す。タブを読んでキーが重ならないことを確かめてから、見出しの全部の列の値を 1 行にして末尾に足す (values:append)。
        /// キーが空なら、文字の列のときだけ GUID を採番する。読み取り専用の列 (数式・配列数式の流し込み先) と値の無い列は、書かない (null を送る)。
        /// </summary>
        public async Task<ConnectorInsertResult> InsertAsync(ConnectorInsertCommand command)
        {
            var definition = await GetWritableDefinitionAsync(command.TableName);
            if (command.KeyColumnNames.Count != 1 || command.KeyColumnNames[0] != definition.KeyColumn) throw KeyNotBound(definition);
            var values = Values(definition, command.Values, true);
            var key = definition.Key;
            //空の文字のキーは、キーなしと同じ (そのまま書くと、キーの空の行ができて、タブが読めなくなる)
            if (!values.TryGetValue(key.Name, out var keyValue) || keyValue == null || keyValue is string { Length: 0 })
            {
                if (key.Type != SheetsColumnType.String)
                    throw new GoogleWorkspaceException($"The key column '{key.Name}' of table '{definition.Name}' is not text, so the connector cannot make a key. Enter the key.", GoogleWorkspaceErrorKind.InvalidRequest);
                keyValue = Guid.NewGuid().ToString();
                values[key.Name] = keyValue;
            }
            if (!SheetsValues.TryConvert(key.Type, keyValue, out var keyConverted))
                throw new GoogleWorkspaceException($"The key '{SheetsValues.Shorten(Convert.ToString(keyValue, CultureInfo.InvariantCulture))}' cannot be written to the key column '{key.Name}' of table '{definition.Name}'.", GoogleWorkspaceErrorKind.InvalidRequest);
            //重なりは、セルに入る値で確かめる (日付の列に時刻つきの値を渡されると、書かれるのは日付だけ)
            keyConverted = SheetsValues.ToStored(key.Type, keyConverted);

            //書かない列は null。"" を送ると、見えない空の文字がセルに入る (ISBLANK が FALSE になる)。配列数式の流し込み先に入ると、配列数式が #REF! になって列の値が全部消える (実測)
            var row = new JsonArray();
            foreach (var column in definition.SheetColumns)
            {
                var value = column.IsReadOnly ? null : values.GetValueOrDefault(column.Name);
                var cell = value == null ? null : SheetsValues.ToCell(definition.Name, column, value);
                row.Add(cell is JsonValue text && text.TryGetValue<string>(out var s) && s.Length == 0 ? null : cell);
            }

            await _connection.WriteLock.WaitAsync();
            try
            {
                //足す要求が 429 で断られたら (何も書かれていない)、待った後に、タブの読み直しからやり直す。
                //足す要求は、タブの名前と列の位置で書く先が決まるので、待っている間にタブの名前・見出し・行が変わっていると、同じ要求は別の所に書く。
                //送る前にトークンが切れていたとき・401 で断られたときも、同じ (取り直して、そのまま送ることは、しない。何も書かれていない)
                for (var attempt = 1; ; attempt++)
                {
                    var sheet = await _connection.ReadTableAsync(definition);
                    if (FindRow(definition, sheet, keyConverted) >= 0)
                        throw new GoogleWorkspaceException($"Table '{definition.Name}' already has a row with the same key.", GoogleWorkspaceErrorKind.Conflict);
                    //上限ちょうどの表に足すと、その後は読み出しが上限の例外になり、読んでから書く更新・削除もできなくなる (行を減らすか、上限を上げるまで)。
                    //数えるのは、読み出しと同じ、値のある行 (見出し・空の行・まだ使っていない行は数えない)
                    if (_connection.Settings.MaxRows <= sheet.Rows.Count)
                        throw new GoogleWorkspaceException($"Table '{definition.Name}' already has {_connection.Settings.MaxRows.ToString(CultureInfo.InvariantCulture)} rows (MaxRows of the connection string), " +
                            "so a row cannot be added (the table could not be read with one more row). Nothing was written. Raise MaxRows, or move old rows to another tab.", GoogleWorkspaceErrorKind.InvalidRequest);
                    if (await _connection.AppendAsync(definition.Name, sheet.Title, (JsonArray)row.DeepClone(), attempt)) break;
                }
            }
            finally
            {
                _connection.WriteLock.Release();
            }
            //読み出しで返すキーの列の値と同じ型
            return new ConnectorInsertResult { KeyValues = new[] { ToResultValue(key, keyConverted) } };
        }

        //比較用の値 → 読み出しで返す値の型 (日付は DateOnly)
        static object ToResultValue(SheetsColumnDefinition column, object converted)
            => column.Type == SheetsColumnType.Date ? DateOnly.FromDateTime((DateTime)converted) : converted;

        /// <summary>
        /// 行を書き換える。タブを読んでキーで行を決め (複数あればエラー)、版 (ExpectedVersion)・ほかの条件 (Where) に合うことを確かめ、
        /// 行に一時の目印 (Developer Metadata) を付け、目印の行を数式のまま読んでキーが変わっていないこと・書くセルに数式が無いことを確かめてから、
        /// 目印で行を指して書く列のセルだけを書く (values:batchUpdateByDataFilter・RAW)。目印は行と一緒に動くので、確かめてから書くまでの間に行が並べ替えられても別の行には書かない。
        /// 確かめてから書くまでの間 (続けて送る 2 つの要求の間) に、行の番号を変えない編集 (上書きの貼り付け・セルを消して上に詰める) で、目印の行に別のレコードが来たときだけは、そのレコードに書く (防げない)。
        /// 書く要求の応答の、行のキーで気づき、WriteResultUnknown で伝える。
        /// </summary>
        public async Task<ConnectorUpdateResult> UpdateAsync(ConnectorUpdateCommand command)
        {
            var definition = await GetWritableDefinitionAsync(command.TableName);
            var key = GetKey(definition, command.Key);
            var values = Values(definition, command.Values, false);

            await _connection.WriteLock.WaitAsync();
            try
            {
                long? anchor = null;
                var isThrottled = false;
                try
                {
                    //書く要求が 429 で断られたら (何も書かれていない)、待った後に、タブの読み直しからやり直す (目印は付けたまま。行と一緒に動く)。
                    //書く要求は A 列からの位置で書くので、待っている間に列が挿し込まれると、同じ要求は別の列に書く。行の値 (版・条件) も、待っている間に変わる。
                    //送る前にトークンが切れていたとき・401 で断られたときも、同じ
                    for (var attempt = 1; ; attempt++)
                    {
                        var session = new ReadSession(_connection);
                        var sheet = await session.ReadAsync(definition);
                        var index = FindRow(definition, sheet, key);
                        if (index < 0) return new ConnectorUpdateResult { IsUpdated = false };
                        var row = sheet.Rows[index];
                        if (command.ExpectedVersion is { } expectedVersion)
                        {
                            if (definition.FindColumn(expectedVersion.ColumnName) == null) throw new GoogleWorkspaceException($"Table '{definition.Name}' has no column '{expectedVersion.ColumnName}'.");
                            FilterNode version = expectedVersion.Value == null
                                ? new PredicateNode(expectedVersion.ColumnName, PredicateOperator.IsNull, null)
                                : new PredicateNode(expectedVersion.ColumnName, PredicateOperator.Equal, expectedVersion.Value);
                            if (SheetsFilter.Evaluate(version, definition, row) != true) return new ConnectorUpdateResult { IsUpdated = false };
                        }
                        if (command.Where != null &&
                            !await QueryExecutor.IsMatchAsync(session, definition, await QueryPlanner.FilterAsync(definition, command.Where, GetDefinitionAsync), row))
                            return new ConnectorUpdateResult { IsUpdated = false };
                        if (values.Count == 0) return new ConnectorUpdateResult { IsUpdated = true };

                        //書いた後の行のキー (キーを変える更新なら、新しいキーの、セルに書いて読み直したときの値)
                        var writtenKey = key;
                        //キーを変える更新は、ほかの行と重ならないこと
                        if (values.TryGetValue(definition.KeyColumn, out var newKey))
                        {
                            if (newKey == null || newKey is string { Length: 0 })
                                throw new GoogleWorkspaceException($"The key column '{definition.KeyColumn}' of table '{definition.Name}' cannot be made empty.", GoogleWorkspaceErrorKind.InvalidRequest);
                            if (!SheetsValues.TryConvert(definition.Key.Type, newKey, out var newKeyConverted))
                                throw new GoogleWorkspaceException($"The key '{SheetsValues.Shorten(Convert.ToString(newKey, CultureInfo.InvariantCulture))}' cannot be written to the key column '{definition.KeyColumn}' of table '{definition.Name}'.", GoogleWorkspaceErrorKind.InvalidRequest);
                            writtenKey = SheetsValues.ToStored(definition.Key.Type, newKeyConverted);
                            var other = FindRow(definition, sheet, writtenKey);
                            if (0 <= other && other != index)
                                throw new GoogleWorkspaceException($"Table '{definition.Name}' already has a row with the same key.", GoogleWorkspaceErrorKind.Conflict);
                        }

                        //A 列からの 1 行。書かない列は null (Sheets API は null のセルを書かない)。値を変換できなければ、目印を付ける前に断る
                        var cells = new JsonArray();
                        foreach (var column in definition.SheetColumns)
                            cells.Add(values.TryGetValue(column.Name, out var value) ? SheetsValues.ToCell(definition.Name, column, value) : null);

                        anchor ??= await _connection.CreateRowAnchorAsync(definition.Name, definition.SheetId, sheet.RowNumbers[index]);
                        if (await CheckAnchoredRowAsync(definition, anchor.Value, key, values.Keys, row) == null) return new ConnectorUpdateResult { IsUpdated = false };
                        //戻り値が null なら、429 で断られて待った・トークンが使えなかった (何も書かれていない)
                        if (await _connection.UpdateAnchoredRowAsync(definition.Name, anchor.Value, cells, attempt) is not { } written) continue;
                        //書く前に行が消されていれば、どのセルも書かれない
                        if (written.Updated <= 0) return new ConnectorUpdateResult { IsUpdated = false };
                        //確かめてから書くまでの間に、目印の行のセルが別のレコードのものに替わっていた (上書きの貼り付け・セルを消して上に詰める編集。目印は行に付いたままなので、防げない)。
                        //書いた後の行のキーで気づく。キーを書き換えられただけのときも、ここに来る (見分けられない)
                        if (!IsKey(definition, written.RowNumber, written.Cells, writtenKey))
                        {
                            throw new GoogleWorkspaceException($"Table '{definition.Name}' of {Owner}: the cells of the row asked for were replaced by someone else at the same moment " +
                                $"(pasted over, or shifted by deleting or inserting cells), so the values were written over another record, in row {written.RowNumber.ToString(CultureInfo.InvariantCulture)}. " +
                                "Check the tab (File > Version history of the spreadsheet) and restore the row.", GoogleWorkspaceErrorKind.WriteResultUnknown);
                        }
                        return new ConnectorUpdateResult { IsUpdated = true };
                    }
                }
                catch (GoogleWorkspaceException e) when (e.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    isThrottled = true;
                    throw;
                }
                finally
                {
                    if (anchor is { } id) await DeleteAnchorAsync(id, isThrottled);
                }
            }
            finally
            {
                _connection.WriteLock.Release();
            }
        }

        /// <summary>
        /// 行を消す。タブを読んでキーで行を決め、行に一時の目印を付けて目印の行のキーを確かめ、目印の今の行番号で消す (deleteDimension は行番号でしか行を指せない)。無い行は何もしない。
        /// 目印の行番号を読んでから消すまで (続けて送る 2 つの要求の間) に行が動いたときに別の行を消さないよう、消す要求は、目印がその行にあるときだけ通る形で送る
        /// (<see cref="GoogleSheetsConnection.DeleteAnchoredRowAsync"/>)。行が動いていれば何も消えず、Conflict で伝える。
        /// その間に、ほかの人が同じ行を消したときだけは、詰まって同じ番号に来た別の行を消す (防げない)。応答で気づき、WriteResultUnknown で伝える。
        /// </summary>
        public async Task<ConnectorDeleteResult> DeleteAsync(ConnectorDeleteCommand command)
        {
            var definition = await GetWritableDefinitionAsync(command.TableName);
            var key = GetKey(definition, command.Key);
            await _connection.WriteLock.WaitAsync();
            try
            {
                long? anchor = null;
                var deleted = false;
                var isThrottled = false;
                try
                {
                    //消す要求が 429 で断られたら (何も消えていない)、待った後に、タブの読み直しからやり直す (目印は付けたまま)。
                    //消す要求は行番号で消すので、待っている間に目印の行が消されると、同じ要求は、詰まってその番号に来た別の行を消す。
                    //送る前にトークンが切れていたとき・401 で断られたときも、同じ
                    for (var attempt = 1; ; attempt++)
                    {
                        var sheet = await _connection.ReadTableAsync(definition);
                        var index = FindRow(definition, sheet, key);
                        if (index < 0) return new ConnectorDeleteResult();
                        anchor ??= await _connection.CreateRowAnchorAsync(definition.Name, definition.SheetId, sheet.RowNumbers[index]);
                        var rowNumber = await CheckAnchoredRowAsync(definition, anchor.Value, key, Array.Empty<string>(), null);
                        if (rowNumber == null)
                        {
                            //目印の行が無い。行が消されたのなら、消すものは無い。目印だけが外された (ほかの人が、同じときに目印の掃除をした) のなら、行は残っているので、成功にしない
                            if (FindRow(definition, await _connection.ReadTableAsync(definition), key) < 0) return new ConnectorDeleteResult();
                            throw new GoogleWorkspaceException($"The row marker of table '{definition.Name}' was removed by someone else while deleting. Nothing was deleted. Try again.", GoogleWorkspaceErrorKind.Conflict);
                        }
                        //消す行のほかに、固定していない行が無い (見出しを固定して、下の余った行を消してあるタブの、最後の 1 件)
                        var isLastUnfrozenRow = sheet.FrozenRowCount < rowNumber.Value && sheet.RowCount - sheet.FrozenRowCount <= 1;
                        bool? wasAnchoredRow;
                        try
                        {
                            wasAnchoredRow = await _connection.DeleteAnchoredRowAsync(definition.SheetId, anchor.Value, rowNumber.Value, isLastUnfrozenRow, attempt);
                        }
                        catch (GoogleWorkspaceException e) when (e.Kind == GoogleWorkspaceErrorKind.InvalidRequest)
                        {
                            //行が動いていると、消す要求は断られて何も消えない。ほかの理由の 400 と見分けるのに、Google の文言でなく、目印の今の位置を見る
                            var now = await _connection.ReadAnchoredRowAsync(definition.Name, anchor.Value);
                            if (now is { } current && current.RowNumber == rowNumber.Value) throw;
                            throw new GoogleWorkspaceException($"The rows of table '{definition.Name}' were moved while deleting. Nothing was deleted. Try again.",
                                GoogleWorkspaceErrorKind.Conflict, e.StatusCode, e.ErrorStatus, e);
                        }
                        //429 で断られて待った・トークンが使えなかった (何も消えていない)
                        if (wasAnchoredRow == null) continue;
                        //行を消した (付け直した目印は、行と一緒に消えている)
                        deleted = true;
                        if (!wasAnchoredRow.Value)
                        {
                            throw new GoogleWorkspaceException($"Table '{definition.Name}' of {Owner}: the row asked for was deleted by someone else at the same moment, " +
                                $"so another row (the row that moved up to row {rowNumber.Value.ToString(CultureInfo.InvariantCulture)}) was deleted. " +
                                "Check the tab (File > Version history of the spreadsheet) and restore the row.", GoogleWorkspaceErrorKind.WriteResultUnknown);
                        }
                        return new ConnectorDeleteResult();
                    }
                }
                catch (GoogleWorkspaceException e) when (e.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    isThrottled = true;
                    throw;
                }
                finally
                {
                    //行を消せたら、目印は行と一緒に消えている
                    if (!deleted && anchor is { } id) await DeleteAnchorAsync(id, isThrottled);
                }
            }
            finally
            {
                _connection.WriteLock.Release();
            }
        }

        //目印を消す。消せなくても書き込みの結果は変えない (目印は値ではなく読み書きに影響しない。次の書き込みは新しい目印を使う)。
        //429 で断られ続けて終わるとき (isThrottled) は、1 回だけ送る: 同じ割り当てに掛かって待つと、エラーを返すまでの時間と、錠を持つ時間が倍になる
        async Task DeleteAnchorAsync(long anchor, bool isThrottled)
        {
            try
            {
                await _connection.DeleteRowAnchorAsync(anchor, isThrottled);
            }
            catch (Exception e) when (e is GoogleWorkspaceException or HttpRequestException)
            {
                //残った目印は、次に目印を付ける要求と一緒に外す (溜まると、タブの上限で、更新と削除が止まる)
                _connection.RememberLeftAnchor(anchor);
            }
        }

        /// <summary>
        /// 目印の行を数式のまま読み、キーが読んだときのままか (目印を付けるまでに行がずれていないか)・書くセルに数式が無いかを確かめ、目印の今の行番号を返す。
        /// 目印の行が無ければ (行が消された) null。
        /// </summary>
        /// <remarks>
        /// 数式のまま読むと、文字として入っている「=」で始まる値 (RAW で書いた <c>=====</c> や <c>=1+1</c>) も、数式と同じ形で返る (実測)。
        /// 見分けるのに、タブを読んだときの値 (<paramref name="readRow"/>。計算した後の値) を使う: 同じ文字なら、数式でなく文字。
        /// 数式の結果が、その数式と同じ文字になるセル (<c>=A1</c> で、A1 の文字が <c>=A1</c>) だけは、文字と見分けられない。
        /// </remarks>
        async Task<int?> CheckAnchoredRowAsync(SheetsTableDefinition definition, long anchor, object key, IEnumerable<string> writeColumns, IReadOnlyDictionary<string, object?>? readRow)
        {
            //書くとき (readRow がある) は、同じ要求で見出しの行も読み直す。書く要求は A 列からの位置で書くので、タブを読んだ後に列が挿し込まれて・消されていると、値が別の列に入る
            var read = await _connection.ReadAnchoredRowAsync(definition.Name, anchor, readRow == null ? null : definition.SheetId);
            if (read == null) return null;
            var (rowNumber, cells, header) = read.Value;
            if (header != null && GoogleSheetsConnection.FindChangedHeader(definition, header, out var isFormula) is { } changed)
            {
                //定義では書ける列の位置に、数式の見出しがある (見出しを数式に変えたか、見出しが数式の列が挿し込まれた)
                if (isFormula) throw _connection.HeaderFormulaInWritableColumn(definition, changed);
                throw new GoogleWorkspaceException($"The columns of the tab of table '{definition.Name}' were changed while saving (a column was added, removed, renamed or moved). Nothing was written. Try again.",
                    GoogleWorkspaceErrorKind.Conflict);
            }
            if (!IsKey(definition, rowNumber, cells, key))
                throw new GoogleWorkspaceException($"The rows of table '{definition.Name}' were moved while writing (the key of the row changed). " +
                    "Nothing was written. Try again.", GoogleWorkspaceErrorKind.Conflict);
            foreach (var name in writeColumns)
            {
                var column = definition.FindColumn(name)!;
                if (cells.Count <= column.Index || cells[column.Index].ValueKind != JsonValueKind.String) continue;
                var text = cells[column.Index].GetString()!;
                if (!text.StartsWith('=')) continue;
                //タブを読んだときの値と同じ文字なら、数式でなく、文字として入っている値
                if (readRow != null && readRow.TryGetValue(name, out var readValue) && readValue is string readText && string.Equals(readText, text, StringComparison.Ordinal)) continue;
                throw new GoogleWorkspaceException($"The cell of row {rowNumber.ToString(CultureInfo.InvariantCulture)}, column '{name}' of table '{definition.Name}' has a formula, so it is not overwritten. " +
                    "Update the Google Sheets metadata (the column becomes read-only).", GoogleWorkspaceErrorKind.InvalidRequest);
            }
            return rowNumber;
        }

        //数式のまま読んだ行 (目印の行の確かめ・書く要求の応答) のキーのセルが、そのキーか。読めない値・空は、違う、とする
        static bool IsKey(SheetsTableDefinition definition, int rowNumber, IReadOnlyList<JsonElement> cells, object key)
        {
            var keyColumn = definition.Key;
            object? current;
            try
            {
                current = keyColumn.Index < cells.Count ? SheetsValues.FromValue(definition.Name, keyColumn, rowNumber, cells[keyColumn.Index]) : null;
            }
            catch (GoogleWorkspaceException)
            {
                current = null;
            }
            return current != null && SheetsValues.Compare(current, key) == 0;
        }

        //キーで行を探す (無ければ -1)。キーは読むときに重なりを確かめてある
        static int FindRow(SheetsTableDefinition definition, SheetData sheet, object key)
        {
            var text = SheetsValues.KeyText(SheetsValues.ToComparable(key)!);
            for (var i = 0; i < sheet.Rows.Count; i++)
            {
                if (sheet.Rows[i].GetValueOrDefault(definition.KeyColumn) is { } value && SheetsValues.KeyText(SheetsValues.ToComparable(value)!) == text) return i;
            }
            return -1;
        }

        object GetKey(SheetsTableDefinition definition, List<ConnectorColumnValue> key)
        {
            if (key.Count != 1 || key[0].ColumnName != definition.KeyColumn) throw KeyNotBound(definition);
            var value = key[0].Value;
            if (value != null && value is not DBNull && SheetsValues.TryConvert(definition.Key.Type, value, out var converted)) return converted;
            throw new GoogleWorkspaceException($"The key of the row to write is missing or invalid (table '{definition.Name}').", GoogleWorkspaceErrorKind.InvalidRequest);
        }

        /// <summary>
        /// 書く値 (列名 → 値)。読み取り専用の列 (数式の列) は、作成では値があっても書かず、更新の対象に入っていればエラー。
        /// </summary>
        Dictionary<string, object?> Values(SheetsTableDefinition definition, IEnumerable<ConnectorColumnValue> values, bool isInsert)
        {
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var item in values)
            {
                var name = item.ColumnName;
                var column = definition.FindColumn(name) ?? throw new GoogleWorkspaceException($"Table '{definition.Name}' has no column '{name}'.");
                var value = item.Value is DBNull ? null : item.Value;
                if (column.IsReadOnly)
                {
                    //作成では、数式の列を表示しているフィールドの値 (レコードのコピーで写る) は書かない
                    if (isInsert) continue;
                    throw new GoogleWorkspaceException($"Column '{name}' of table '{definition.Name}' has formulas and cannot be written.");
                }
                result[name] = value;
            }
            return result;
        }
    }
}
