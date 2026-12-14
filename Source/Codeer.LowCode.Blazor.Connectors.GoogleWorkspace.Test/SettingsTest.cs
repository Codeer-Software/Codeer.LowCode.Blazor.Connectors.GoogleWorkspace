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
    }
}
