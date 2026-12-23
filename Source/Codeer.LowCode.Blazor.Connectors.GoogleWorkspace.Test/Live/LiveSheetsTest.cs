using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.Repository.Data;
using Codeer.LowCode.Blazor.Repository.Match;
using static Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness.TestUtil;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Live
{
    /// <summary>
    /// 実物の Google Sheets で、表の定義・読み出し・書き込み (目印 = Developer Metadata で行を指す更新と削除) を確かめる。
    /// このクラスの 3 件は、2026-12-17 に実物 (会社の組織の検証用のブック) で流して成功した。準備と環境変数は <see cref="LiveHarness"/> と Docs/TestEnvironment.md。
    /// </summary>
    [NonParallelizable]
    public class LiveSheetsTest
    {
        [Test]
        public async Task タブの見出しとセルから表の定義を作れる()
        {
            var h = LiveHarness.Create();

            var tables = await h.Connector.GetTableDefinitionsAsync();

            Assert.That(tables.Select(e => e.Name), Is.SupersetOf(new[] { "Projects", "Requests" }));
            var projects = tables.Single(e => e.Name == "Projects");
            Assert.That(projects.Columns.Select(e => e.Name), Is.SupersetOf(new[] { "ProjectId", "Name", "Owner", "Status", "Amount", "DueDate" }));
        }

        [Test]
        public async Task 一覧を読める()
        {
            var h = LiveHarness.Create();

            var items = await h.ListAsync("Project", null, Sort("Id.Value"));

            Assert.That(items.Select(Id), Has.All.Not.Empty);
            Assert.That(items.Select(Id), Is.Unique);
        }

        [Test]
        public async Task 追加_更新_削除ができて目印で指した行だけが変わる()
        {
            var h = LiveHarness.CreateWritable();
            var id = LiveHarness.KeyPrefix + Guid.NewGuid().ToString("N")[..8];
            try
            {
                var before = (await h.ListAsync("Project", null, Sort("Id.Value"))).Select(e => (Id(e), Text(e, "Name"))).ToList();

                var add = new ModuleData { Name = "Project" };
                add.Fields["Id"] = new IdFieldData { Value = id };
                add.Fields["Name"] = new TextFieldData { Value = "実物の確認" };
                add.Fields["Amount"] = new NumberFieldData { Value = 0m };
                add.Fields["DueDate"] = new DateFieldData { Value = new DateOnly(2026, 12, 31) };
                AssertSucceeded(await h.IO.SubmitWithTransactionAsync(new() { new ModuleSubmitData { ModuleName = "Project", Id = id, Add = new() { add } } }));

                var added = (await h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, id))).Single();
                Assert.That(Text(added, "Name"), Is.EqualTo("実物の確認"));
                Assert.That(Field<NumberFieldData>(added, "Amount")?.Value, Is.EqualTo(0m));
                Assert.That(Field<DateFieldData>(added, "DueDate")?.Value, Is.EqualTo(new DateOnly(2026, 12, 31)));

                var update = new ModuleData { Name = "Project" };
                update.Fields["Id"] = new IdFieldData { Value = id };
                update.Fields["Status"] = new TextFieldData { Value = "完了" };
                AssertSucceeded(await h.IO.SubmitWithTransactionAsync(new() { new ModuleSubmitData { ModuleName = "Project", Id = id, Update = new() { update } } }));

                var after = await h.ListAsync("Project", null, Sort("Id.Value"));
                Assert.That(Text(after.Single(e => Id(e) == id), "Status"), Is.EqualTo("完了"));
                Assert.That(after.Where(e => Id(e) != id).Select(e => (Id(e), Text(e, "Name"))), Is.EqualTo(before), "ほかの行は変わらない");

                //「=」で始まる文字は、文字のまま入り (数式にならない)、その項目をもう一度更新できる (数式のまま読む確かめが、数式と取り違えない)
                foreach (var name in new[] { "=1+1", "=====", "実物の確認 2" })
                {
                    var rename = new ModuleData { Name = "Project" };
                    rename.Fields["Id"] = new IdFieldData { Value = id };
                    rename.Fields["Name"] = new TextFieldData { Value = name };
                    AssertSucceeded(await h.IO.SubmitWithTransactionAsync(new() { new ModuleSubmitData { ModuleName = "Project", Id = id, Update = new() { rename } } }));
                    Assert.That(Text((await h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, id))).Single(), "Name"), Is.EqualTo(name));
                }

                var delete = new ModuleSubmitData { ModuleName = "Project", Id = id, Delete = new() { new ModuleDeleteInfo { ModuleName = "Project", Id = id } } };
                AssertSucceeded(await h.IO.SubmitWithTransactionAsync(new() { delete }));
                Assert.That((await h.ListAsync("Project", Value("Id.Value", MatchComparison.Equal, id))), Is.Empty);
            }
            finally
            {
                await h.CleanUpAsync();
            }
        }

        static SortCondition Sort(string variable) => new() { Variable = variable };

        static void AssertSucceeded(List<ModuleSubmitResult> results)
            => Assert.That(results.Select(e => e.ExceptionMessage), Has.All.Null.Or.Empty);
    }
}
