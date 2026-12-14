using System.Data.Common;
using System.Security.Cryptography;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness
{
    /// <summary>
    /// テストのサービス アカウント。鍵はテストの実行ごとにここで作る (リポジトリに鍵を置かない)。メールアドレスは作り物。
    /// </summary>
    public static class TestKeys
    {
        public const string Email = "clb-test@mock-project.iam.gserviceaccount.com";

        static readonly RSA _key = RSA.Create(2048);

        /// <summary>秘密鍵 (PKCS#8 の PEM)。</summary>
        public static string PrivateKeyPem { get; } = _key.ExportPkcs8PrivateKeyPem();

        /// <summary>秘密鍵の PEM の改行を \n (2 文字) にしたもの (接続文字列に書く形)。</summary>
        public static string PrivateKeyEscaped => PrivateKeyPem.Replace("\r", "").Replace("\n", "\\n");

        /// <summary>公開鍵 (モックが JWT の署名を確かめる)。</summary>
        public static RSA PublicKey { get; } = CreatePublic();

        static RSA CreatePublic()
        {
            var rsa = RSA.Create();
            rsa.ImportParameters(_key.ExportParameters(false));
            return rsa;
        }

        /// <summary>鍵の本体 (PEM の見出しを除いた base64) の一部。エラーの文言に入っていないことを確かめる。</summary>
        public static string KeyFragment => PrivateKeyPem.Split('\n')[2].Trim();

        /// <summary>接続文字列を組み立てる (値の引用符は DbConnectionStringBuilder に任せる)。null の値は書かない。</summary>
        public static string ConnectionString(params (string Key, string? Value)[] items)
        {
            var builder = new DbConnectionStringBuilder();
            foreach (var (key, value) in items)
            {
                if (value != null) builder[key] = value;
            }
            return builder.ConnectionString;
        }
    }
}
