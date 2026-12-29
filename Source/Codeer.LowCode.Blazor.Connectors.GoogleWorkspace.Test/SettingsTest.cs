using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness;
using Codeer.LowCode.Blazor.SystemSettings;
using System.Text.Json.Nodes;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test
{
    /// <summary>接続文字列の読み取りと、書き方の誤りを黙って既定値にしないこと・文言に鍵を出さないこと。</summary>
    public class SettingsTest
    {
        static (string Key, string? Value)[] Base(params (string Key, string? Value)[] overrides)
        {
            var items = new List<(string Key, string? Value)>
            {
                ("Provider", "GoogleSheets"),
                ("SpreadsheetId", "abcDEF_123-xyz"),
                ("Sheets", "Projects:101:ProjectId,Requests:0"),
                ("ServiceAccountEmail", TestKeys.Email),
                ("PrivateKey", TestKeys.PrivateKeyEscaped),
            };
            foreach (var (key, value) in overrides)
            {
                items.RemoveAll(e => e.Key == key);
                items.Add((key, value));
            }
            return items.ToArray();
        }

        static GoogleSheetsConnectionSettings? Read(params (string Key, string? Value)[] items)
            => GoogleSheetsConnectionSettings.FromDataSource(new DataSource { Name = "GS", ConnectionString = TestKeys.ConnectionString(items) });

        static GoogleWorkspaceException Invalid(params (string Key, string? Value)[] items)
            => Assert.Throws<GoogleWorkspaceException>(() =>
            {
                var settings = Read(items)!;
                settings.Validate();
            })!;

        [Test]
        public void 読み取りと既定値()
        {
            var settings = Read(Base())!;
            settings.Validate();

            Assert.That(settings.SpreadsheetId, Is.EqualTo("abcDEF_123-xyz"));
            Assert.That(settings.Sheets["Projects"].SheetId, Is.EqualTo(101));
            Assert.That(settings.Sheets["Projects"].KeyColumn, Is.EqualTo("ProjectId"));
            //タブの ID の 0 も有効。キーを書かない表は null
            Assert.That(settings.Sheets["Requests"].SheetId, Is.EqualTo(0));
            Assert.That(settings.Sheets["Requests"].KeyColumn, Is.Null);
            Assert.That(settings.AllowWrite, Is.False);
            Assert.That(settings.HeaderRow, Is.EqualTo(1));
            Assert.That(settings.MaxRows, Is.EqualTo(5000));
            Assert.That(settings.TimeoutSeconds, Is.EqualTo(100));
            Assert.That(settings.ApiUrl, Is.EqualTo("https://sheets.googleapis.com/"));
            Assert.That(settings.TokenUrl, Is.EqualTo("https://oauth2.googleapis.com/token"));
            Assert.That(settings.Scope, Is.EqualTo("https://www.googleapis.com/auth/spreadsheets.readonly"));

            var writable = Read(Base(("AllowWrite", "TRUE"), ("HeaderRow", "3"), ("MaxRows", "10"), ("TimeoutSeconds", "5")))!;
            Assert.That(writable.AllowWrite, Is.True);
            Assert.That(writable.Scope, Is.EqualTo("https://www.googleapis.com/auth/spreadsheets"));
            Assert.That((writable.HeaderRow, writable.MaxRows, writable.TimeoutSeconds), Is.EqualTo((3, 10, 5)));
        }

        [Test]
        public void ほかのProviderは読まない()
        {
            Assert.That(Read(Base(("Provider", "SharePoint"))), Is.Null);
            Assert.That(GoogleSheetsConnectionSettings.FromDataSource(new DataSource { Name = "DB", ConnectionString = "Data Source=test.db" }), Is.Null);
        }

        [Test]
        public void 知らないキーはエラー()
        {
            Assert.That(Invalid(Base(("TimeZone", "Asia/Tokyo"))).Message, Does.Contain("'timezone'").IgnoreCase);
        }

        [TestCase("Projects")]
        [TestCase("Projects:abc")]
        [TestCase("Projects:-1")]
        [TestCase("プロジェクト:101")]
        [TestCase("Projects:101:Key:Extra")]
        [TestCase("Projects:101: ")]
        [TestCase("Projects:101:A/B")]
        public void Sheetsの誤りは何番目かだけを言う(string sheets)
        {
            var e = Invalid(Base(("Sheets", "Requests:102," + sheets)));
            Assert.That(e.Message, Does.Contain("entry 2 of Sheets"));
            Assert.That(e.Message, Does.Not.Contain(sheets));
        }

        [Test]
        public void Sheetsの重複はエラー()
        {
            Assert.That(Invalid(Base(("Sheets", "A:1,A:2"))).Message, Does.Contain("'A' appears more than once"));
            Assert.That(Invalid(Base(("Sheets", "A:1,B:1"))).Message, Does.Contain("sheet id 1 appears more than once"));
        }

        [Test]
        public void 値の誤りはエラー()
        {
            Assert.That(Invalid(Base(("SpreadsheetId", "abc/def"))).Message, Does.Contain("SpreadsheetId"));
            Assert.That(Invalid(Base(("SpreadsheetId", null))).Message, Does.Contain("SpreadsheetId"));
            Assert.That(Invalid(Base(("AllowWrite", "yes"))).Message, Does.Contain("AllowWrite"));
            Assert.That(Invalid(Base(("HeaderRow", "0"))).Message, Does.Contain("HeaderRow"));
            Assert.That(Invalid(Base(("MaxRows", "1.5"))).Message, Does.Contain("MaxRows"));
            Assert.That(Invalid(Base(("TimeoutSeconds", "-1"))).Message, Does.Contain("TimeoutSeconds"));
        }

        [TestCase("http://sheets.example.com/")]
        [TestCase("ftp://localhost/")]
        [TestCase("https://user@sheets.example.com/")]
        [TestCase("https://sheets.example.com/?a=1")]
        [TestCase("sheets.example.com")]
        public void URLはhttpsだけでhttpはlocalhostだけ(string url)
        {
            var e = Invalid(Base(("ApiUrl", url)));
            Assert.That(e.Message, Does.Contain("ApiUrl"));
            Assert.That(e.Message, Does.Not.Contain("sheets.example.com"));
        }

        [Test]
        public void localhostのhttpは使える()
        {
            var settings = Read(Base(("ApiUrl", "http://localhost:5091"), ("TokenUrl", "http://127.0.0.1:5091/token")))!;
            settings.Validate();
            Assert.That(settings.GetIdentityKey(), Does.Contain("http://localhost:5091/"));
        }

        [Test]
        public void 鍵はメールと鍵かファイルのどちらか1つ()
        {
            Assert.That(Invalid(Base(("ServiceAccountKeyFile", "key.json"))).Message, Does.Contain("either"));
            Assert.That(Invalid(Base(("ServiceAccountEmail", null), ("PrivateKey", null))).Message, Does.Contain("either"));
            Assert.That(Invalid(Base(("PrivateKey", null))).Message, Does.Contain("PrivateKey is required"));
            Assert.That(Invalid(Base(("ServiceAccountEmail", "not-an-email"))).Message, Does.Contain("e-mail address"));
        }

        [Test]
        public void 鍵の誤りの文言に鍵を出さない()
        {
            var broken = TestKeys.PrivateKeyEscaped.Replace(TestKeys.KeyFragment, TestKeys.KeyFragment[..20] + "!!");
            var e = Invalid(Base(("PrivateKey", broken)));

            Assert.That(e.Message, Does.Contain("not an RSA private key"));
            Assert.That(e.Message, Does.Not.Contain(TestKeys.KeyFragment[..20]));
            Assert.That(e.InnerException, Is.Null);
        }

        //パスを書く項目に、鍵の中身を書いた取り違え (JSON の鍵を環境変数で渡す所で起きる)。
        //ファイルの API に渡すと、.NET の例外の文言に「パス」として鍵が丸ごと入るので、読みに行かずに断る
        [Test]
        public void 鍵のファイルの項目に鍵の中身を書いても例外に鍵が入らない()
        {
            var json = "{\"type\":\"service_account\",\"client_email\":\"" + TestKeys.Email + "\",\"private_key\":\"" + TestKeys.PrivateKeyEscaped + "\"}";
            //PEM の見出しを除いた本体だけ (1 行の base64)
            var body = string.Concat(TestKeys.PrivateKeyPem.Split('\n').Select(e => e.Trim()).Where(e => e.Length != 0 && !e.StartsWith('-')));
            foreach (var value in new[] { TestKeys.PrivateKeyPem, TestKeys.PrivateKeyEscaped, json, body })
            {
                var e = Invalid(Base(("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", value)));
                Assert.That(e.Message, Does.Contain("must be the path of the JSON key file"));
                Assert.That(e.InnerException, Is.Null);
                Assert.That(e.ToString(), Does.Not.Contain(TestKeys.KeyFragment[..16]));

                //データソースから接続を作る口 (ホストとデザイナが呼ぶ) でも同じ
                var dataSource = new DataSource { Name = "GS", ConnectionString = TestKeys.ConnectionString(Base(("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", value))) };
                var e2 = Assert.Throws<GoogleWorkspaceException>(() => GoogleSheetsConnection.FromDataSources([dataSource]))!;
                Assert.That(e2.ToString(), Does.Not.Contain(TestKeys.KeyFragment[..16]));
            }

            //パスを書いていても、ここに来る形がある (設定の JSON に、パスの \\ をエスケープせずに書いて、\\t が制御文字になった)。文言は、その直し方も言う
            var escaped = Invalid(Base(("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", "C:\\keys\temp\\key.json")));
            Assert.That(escaped.Message, Does.Contain("must be the path of the JSON key file").And.Contain("control character").And.Contain("write a backslash of a path as \\\\"));

            //ふつうのパスの失敗は、原因を調べる手がかりに、内側の例外を残す
            var missing = Path.Combine(Path.GetTempPath(), "clb-google-test-" + Guid.NewGuid().ToString("N") + ".json");
            var e3 = Invalid(Base(("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", missing)));
            Assert.That(e3.Message, Does.Contain("could not be read").And.Not.Contain(missing));
            Assert.That(e3.InnerException, Is.Not.Null);
        }

        //鍵の中身らしい値の見分けが、正しいパスを断らない。項目の名前 (private_key) は、ファイルの名前にも使われる (/run/secrets/private_key)
        [Test]
        public void 名前にprivate_keyのある鍵のファイルを読める()
        {
            var directory = Path.Combine(Path.GetTempPath(), "clb-gs-key-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                foreach (var fileName in new[] { "private_key", "google_Private_Key.json", "{key}.json" })
                {
                    var path = Path.Combine(directory, fileName);
                    File.WriteAllText(path, KeyFileJson(TestKeys.PrivateKeyPem));

                    var settings = Read(Base(("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", path)))!;
                    settings.Validate();
                    Assert.That(settings.CreateServiceAccount().Email, Is.EqualTo(TestKeys.Email));
                    Assert.That(GoogleSheetsConnection.FromDataSources([KeyFileDataSource("GS-" + Guid.NewGuid().ToString("N"), path)]), Has.Count.EqualTo(1));
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void JSONの鍵のファイルから読む()
        {
            var path = Path.Combine(Path.GetTempPath(), "clb-gs-key-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, new JsonObject { ["type"] = "service_account", ["client_email"] = TestKeys.Email, ["private_key"] = TestKeys.PrivateKeyPem }.ToJsonString());
                var settings = Read(Base(("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", path)))!;
                settings.Validate();
                Assert.That(settings.CreateServiceAccount().Email, Is.EqualTo(TestKeys.Email));

                File.WriteAllText(path, "{\"client_email\": \"" + TestKeys.Email + "\", \"private_key\": " + TestKeys.KeyFragment);
                var e = Invalid(Base(("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", path)));
                Assert.That(e.Message, Does.Contain("not a JSON key"));
                Assert.That(e.Message, Does.Not.Contain(TestKeys.KeyFragment));
                Assert.That(e.InnerException, Is.Null);
            }
            finally
            {
                File.Delete(path);
            }
            Assert.That(Invalid(Base(("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", path))).Message, Does.Contain("could not be read"));
        }

        [Test]
        public void 同じ設定には同じ接続を返し鍵を変えれば別の接続()
        {
            var a = new DataSource { Name = "GS", ConnectionString = TestKeys.ConnectionString(Base()) };
            var b = new DataSource { Name = "GS", ConnectionString = TestKeys.ConnectionString(Base()) };
            var other = System.Security.Cryptography.RSA.Create(2048).ExportPkcs8PrivateKeyPem().Replace("\n", "\\n");
            var c = new DataSource { Name = "GS", ConnectionString = TestKeys.ConnectionString(Base(("PrivateKey", other))) };

            var connections = GoogleSheetsConnection.FromDataSources([a, b, c, new DataSource { Name = "DB", ConnectionString = "Data Source=x" }]);

            Assert.That(connections, Has.Count.EqualTo(3));
            Assert.That(connections[0], Is.SameAs(connections[1]));
            Assert.That(connections[2], Is.Not.SameAs(connections[0]));
            Assert.That(connections[0].Settings.GetIdentityKey(), Does.Not.Contain(TestKeys.KeyFragment));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(",,")]
        [TestCase(" , ")]
        public void 表が1つも無いSheetsは誤り(string? sheets)
        {
            //通すと、メタ情報の更新が、前の定義を空の一覧で置き換える
            var e = Invalid(Base(("Sheets", sheets)));
            Assert.That(e.Message, Does.Contain("Sheets is required").And.Contain("at least one table"));
            Assert.Throws<GoogleWorkspaceException>(() => GoogleSheetsConnection.FromDataSources([new DataSource { Name = "GS", ConnectionString = TestKeys.ConnectionString(Base(("Sheets", sheets))) }]));
        }

        static string KeyFileJson(string privateKeyPem)
            => new JsonObject { ["type"] = "service_account", ["client_email"] = TestKeys.Email, ["private_key"] = privateKeyPem }.ToJsonString();

        //鍵のファイルを使うデータソース (名前は、ほかのテストの持ち回りと重ならないように、テストごとに変える)
        static DataSource KeyFileDataSource(string name, string path, params (string Key, string? Value)[] overrides)
            => new() { Name = name, ConnectionString = TestKeys.ConnectionString(Base([("ServiceAccountEmail", null), ("PrivateKey", null), ("ServiceAccountKeyFile", path), .. overrides])) };

        [Test]
        public void 同じ設定で2回呼んでも鍵のファイルを読み直さない()
        {
            //ホストはリクエストごとに FromDataSources を呼ぶ。そのたびに鍵のファイルを読んで RSA に取り込まないこと
            var path = Path.Combine(Path.GetTempPath(), "clb-gs-key-" + Guid.NewGuid().ToString("N") + ".json");
            var name = "GS-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(path, KeyFileJson(TestKeys.PrivateKeyPem));
                var first = GoogleSheetsConnection.FromDataSources([KeyFileDataSource(name, path)]).Single();

                //ほかから開けないようにファイルを開いておく (読もうとすれば、読めないという例外になる。更新日時と大きさは見られる)
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    Assert.That(GoogleSheetsConnection.FromDataSources([KeyFileDataSource(name, path)]).Single(), Is.SameAs(first));

                    //接続文字列が違えば、検証からやり直す (前の接続に相乗りしない)。鍵も読み直すので、ここでは読めない
                    var e = Assert.Throws<GoogleWorkspaceException>(() => GoogleSheetsConnection.FromDataSources([KeyFileDataSource(name, path, ("MaxRows", "10"))]))!;
                    Assert.That(e.Message, Does.Contain("could not be read"));
                    Assert.That(Assert.Throws<GoogleWorkspaceException>(() => GoogleSheetsConnection.FromDataSources([KeyFileDataSource(name, path, ("HeaderRow", "0"))]))!.Message, Does.Contain("HeaderRow must be a positive integer"));
                }
                Assert.That(GoogleSheetsConnection.FromDataSources([KeyFileDataSource(name, path, ("MaxRows", "10"))]).Single(), Is.Not.SameAs(first));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void 鍵のファイルを差し替えると別の接続になる()
        {
            var path = Path.Combine(Path.GetTempPath(), "clb-gs-key-" + Guid.NewGuid().ToString("N") + ".json");
            var name = "GS-" + Guid.NewGuid().ToString("N");
            var time = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            GoogleSheetsConnection Connect() => GoogleSheetsConnection.FromDataSources([KeyFileDataSource(name, path)]).Single();
            try
            {
                File.WriteAllText(path, KeyFileJson(TestKeys.PrivateKeyPem));
                File.SetLastWriteTimeUtc(path, time);
                var first = Connect();

                //中身が同じで日時だけが変わったファイルは、読み直して、同じ鍵なので同じ接続 (トークンを持ち回る)
                File.SetLastWriteTimeUtc(path, time.AddMinutes(1));
                Assert.That(Connect(), Is.SameAs(first));

                //別の鍵に差し替える
                using (var other = System.Security.Cryptography.RSA.Create(2048)) File.WriteAllText(path, KeyFileJson(other.ExportPkcs8PrivateKeyPem()));
                File.SetLastWriteTimeUtc(path, time.AddMinutes(2));
                var second = Connect();
                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(Connect(), Is.SameAs(second));

                //読めない中身に差し替えたら、前の接続を返さずに例外
                File.WriteAllText(path, "{}");
                File.SetLastWriteTimeUtc(path, time.AddMinutes(3));
                Assert.That(Assert.Throws<GoogleWorkspaceException>(() => Connect())!.Message, Does.Contain("not a JSON key"));

                //元の鍵に戻すと、元の接続
                File.WriteAllText(path, KeyFileJson(TestKeys.PrivateKeyPem));
                File.SetLastWriteTimeUtc(path, time.AddMinutes(4));
                Assert.That(Connect(), Is.SameAs(first));
            }
            finally
            {
                File.Delete(path);
            }
            //ファイルを消したら、前の接続を返さずに例外
            Assert.That(Assert.Throws<GoogleWorkspaceException>(() => Connect())!.Message, Does.Contain("could not be read"));
        }

        //Kubernetes の Secret のボリュームは、鍵のファイルがシンボリック リンク。リンク自身の日時と大きさは、先を差し替えても変わらない
        [Test]
        public void 鍵のファイルがリンクでも先の差し替えに気づく()
        {
            var directory = Path.Combine(Path.GetTempPath(), "clb-gs-key-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var target = Path.Combine(directory, "target.json");
            var link = Path.Combine(directory, "key.json");
            var name = "GS-" + Guid.NewGuid().ToString("N");
            var time = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            GoogleSheetsConnection Connect() => GoogleSheetsConnection.FromDataSources([KeyFileDataSource(name, link)]).Single();
            try
            {
                File.WriteAllText(target, KeyFileJson(TestKeys.PrivateKeyPem));
                File.SetLastWriteTimeUtc(target, time);
                try
                {
                    File.CreateSymbolicLink(link, target);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Assert.Ignore("この環境では、シンボリック リンクを作れません。");
                }
                var first = Connect();
                Assert.That(Connect(), Is.SameAs(first));

                //リンクは変えずに、先だけを別の鍵に差し替える
                using (var other = System.Security.Cryptography.RSA.Create(2048)) File.WriteAllText(target, KeyFileJson(other.ExportPkcs8PrivateKeyPem()));
                File.SetLastWriteTimeUtc(target, time.AddMinutes(1));
                var second = Connect();
                Assert.That(second, Is.Not.SameAs(first));
                Assert.That(Connect(), Is.SameAs(second));

                //リンクを、日時と大きさが同じ別のファイル (別の鍵) へ付け替える
                var target2 = Path.Combine(directory, "target2.json");
                using (var other = System.Security.Cryptography.RSA.Create(2048))
                {
                    var content = KeyFileJson(other.ExportPkcs8PrivateKeyPem());
                    var length = Math.Max(content.Length, File.ReadAllText(target).Length);
                    File.WriteAllText(target, File.ReadAllText(target).PadRight(length));
                    File.WriteAllText(target2, content.PadRight(length));
                }
                File.SetLastWriteTimeUtc(target, time.AddMinutes(2));
                File.SetLastWriteTimeUtc(target2, time.AddMinutes(2));
                var third = Connect();
                Assert.That(new FileInfo(target2).Length, Is.EqualTo(new FileInfo(target).Length));
                File.Delete(link);
                File.CreateSymbolicLink(link, target2);
                var fourth = Connect();
                Assert.That(fourth, Is.Not.SameAs(third));
                Assert.That(Connect(), Is.SameAs(fourth));
                File.Delete(link);
                File.CreateSymbolicLink(link, target);

                //先が無くなったら、前の接続を返さずに例外
                File.Delete(target);
                Assert.That(Assert.Throws<GoogleWorkspaceException>(() => Connect())!.Message, Does.Contain("could not be read"));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        //RSA.ImportFromPem は公開鍵の PEM も読む。通すと、最初のトークンの取得で、署名が .NET の例外になる
        [Test]
        public void 公開鍵のPEMは鍵の誤り()
        {
            var publicKey = TestKeys.PublicKey.ExportSubjectPublicKeyInfoPem().Replace("\r", "").Replace("\n", "\\n");

            var e = Invalid(Base(("PrivateKey", publicKey)));

            Assert.That(e.Message, Does.Contain("not an RSA private key"));
            Assert.That(e.InnerException, Is.Null);
        }
    }
}
