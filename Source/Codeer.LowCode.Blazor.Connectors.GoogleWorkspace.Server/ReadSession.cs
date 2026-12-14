namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server
{
    /// <summary>
    /// 本体の要求 1 つの間に読んだタブ (表名 → 読んだ行)。同じ要求の中で同じタブを何度も読まない (結合・一覧をまたぐ条件・行を選ぶ集計)。
    /// 要求をまたいでは持たない (いつもスプレッドシートの今の内容を読む)。
    /// </summary>
    sealed class ReadSession
    {
        readonly Dictionary<string, Task<SheetData>> _tables = new(StringComparer.Ordinal);

        public GoogleSheetsConnection Connection { get; }

        public ReadSession(GoogleSheetsConnection connection) => Connection = connection;

        public Task<SheetData> ReadAsync(SheetsTableDefinition definition)
        {
            lock (_tables)
            {
                if (!_tables.TryGetValue(definition.Name, out var task))
                {
                    task = Connection.ReadTableAsync(definition);
                    _tables[definition.Name] = task;
                }
                return task;
            }
        }
    }
}
