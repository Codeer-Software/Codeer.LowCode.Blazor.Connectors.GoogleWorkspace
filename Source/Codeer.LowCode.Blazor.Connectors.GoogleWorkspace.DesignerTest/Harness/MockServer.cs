using GoogleWorkspace.Mock;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Sockets;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.DesignerTest.Harness
{
    /// <summary>Google Workspace のモックを Kestrel で 127.0.0.1 の空きポートに立てる (デザイナは別プロセスなので実ポートで待ち受ける)。</summary>
    public sealed class MockServer : IAsyncDisposable
    {
        readonly WebApplication _app;

        public MockGoogleWorkspace Mock { get; }
        public string Url { get; }

        MockServer(WebApplication app, MockGoogleWorkspace mock, string url)
        {
            _app = app;
            Mock = mock;
            Url = url;
        }

        public static async Task<MockServer> StartAsync()
        {
            var mock = MockGoogleWorkspace.FromFile(Path.Combine(AppContext.BaseDirectory, "mock-data.json"));
            var url = $"http://127.0.0.1:{FreePort()}";
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
            builder.WebHost.UseUrls(url);
            builder.Logging.ClearProviders();
            var app = builder.Build();
            app.MapMockGoogleWorkspace(mock);
            await app.StartAsync();
            return new MockServer(app, mock, url);
        }

        static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                return ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            finally
            {
                listener.Stop();
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }
}
