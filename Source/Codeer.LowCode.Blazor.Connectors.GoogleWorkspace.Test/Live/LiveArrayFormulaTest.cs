using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.DataIO.Connectors;
using Codeer.LowCode.Blazor.SystemSettings;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Live
{
    /// <summary>
    /// 実物の Google スプレッドシートの、配列数式の列があるタブに行を足す。2026-12-18 に実物 (検証用のブックのコピー) で流して成功した。
    /// 環境変数: ConnectionStrings__GoogleSheetsLiveArray (コネクターの接続文字列の全体。AllowWrite=true で、Sheets に ArrayLab:&lt;タブの ID&gt;:&lt;キーの列の見出し&gt; を書く)・
    /// GoogleWorkspaceTest__AllowWrite=1。どちらかが無ければ Ignore。
    /// タブには、キーの列 (文字) と、ARRAYFORMULA が行の最後まで値を流し込む列を 1 つ以上用意する (例: 見出し Key・Num・Twice で、C2 に =ARRAYFORMULA(IF(A2:A="",,B2:B*2)))。
    /// 値のある行が 1 行以上要る。足す行のキーは clb-live- で始め、最後に消す。
    /// </summary>
    public class LiveArrayFormulaTest
    {
        public const string ConnectionStringVariable = "ConnectionStrings__GoogleSheetsLiveArray";
        const string Table = "ArrayLab";

        [Test]
        public async Task 配列数式の列がある表に行を足しても配列数式は壊れない()
        {
            var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable);
            if (string.IsNullOrWhiteSpace(connectionString)) Assert.Ignore($"{ConnectionStringVariable} is not set. The test with the real Google Sheets is skipped.");
            if (Environment.GetEnvironmentVariable(LiveHarness.AllowWriteVariable) != "1") Assert.Ignore($"{LiveHarness.AllowWriteVariable} is not 1. The test that writes to the real Google Sheets is skipped.");
            var dataSource = new DataSource { Name = MockHarness.DataSourceName, DataSourceType = DataSourceType.Connector, ConnectionString = connectionString };
            var connection = new GoogleSheetsConnection(GoogleSheetsConnectionSettings.FromDataSource(dataSource)!);
            var connector = new GoogleSheetsConnector(connection);

            //配列数式が流し込んだ列は、起点のセルにしか数式の印が無くても、読み取り専用と推定する
            var definition = await connector.GetDefinitionAsync(Table);
            var before = await connection.ReadTableAsync(definition);
            Assert.That(before.Rows, Is.Not.Empty, "The tab needs at least one row.");
            var filled = definition.SheetColumns.Where(e => e.IsReadOnly && before.Rows[0][e.Name] != null).Select(e => e.Name).ToList();
            Assert.That(filled, Is.Not.Empty, "The tab needs a column filled by ARRAYFORMULA.");

            var key = LiveHarness.KeyPrefix + Guid.NewGuid().ToString("N")[..12];
            var keyValue = new List<ConnectorColumnValue> { new() { ColumnName = definition.KeyColumn!, Value = key } };
            await connector.InsertAsync(new ConnectorInsertCommand { TableName = Table, KeyColumnNames = [definition.KeyColumn!], Values = keyValue });
            try
            {
                //配列数式が壊れていれば、起点のセルが #REF! になり、この読み出しが例外になる (流し込み先に "" を書くと壊れる。書かない列は null で送る)
                var after = await connection.ReadTableAsync(definition);
                Assert.That(after.Rows, Has.Count.EqualTo(before.Rows.Count + 1));
                foreach (var column in filled) Assert.That(after.Rows[0][column], Is.EqualTo(before.Rows[0][column]), column);
            }
            finally
            {
                await connector.DeleteAsync(new ConnectorDeleteCommand { TableName = Table, Key = keyValue });
            }
            Assert.That((await connection.ReadTableAsync(definition)).Rows, Has.Count.EqualTo(before.Rows.Count));
        }
    }
}
