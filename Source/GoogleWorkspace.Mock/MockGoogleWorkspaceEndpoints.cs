using Microsoft.AspNetCore.Http.Features;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GoogleWorkspace.Mock
{
    /// <summary>モックのエンドポイント。モックのプログラム (Program.cs) とテストの TestServer が同じものを立てる。</summary>
    public static class MockGoogleWorkspaceEndpoints
    {
        /// <summary>モックの状態を見る・変える口。</summary>
        public const string ControlPath = "/mock";

        /// <summary>
        /// トークン (POST /token)・Sheets API (/v4/spreadsheets/...)・Chat API (/v1/spaces...)・制御 (/mock/...) を立てる。
        /// コネクターの設定は TokenUrl = &lt;ホスト&gt;/token・ApiUrl = &lt;ホスト&gt;/。
        /// </summary>
        public static IEndpointRouteBuilder MapMockGoogleWorkspace(this IEndpointRouteBuilder app, MockGoogleWorkspace mock)
        {
            app.MapPost("/token", context => HandleAsync(context, mock));
            app.Map("/v4/{**rest}", context => HandleAsync(context, mock));
            app.Map("/v1/{**rest}", context => HandleAsync(context, mock));

            app.MapPost(ControlPath + "/reset", () =>
            {
                mock.Reset();
                return Results.Ok();
            });
            app.MapPost(ControlPath + "/revoke-tokens", () =>
            {
                mock.RevokeTokens();
                return Results.Ok();
            });
            app.MapGet(ControlPath + "/requests", () => Results.Json(mock.Requests));
            app.MapGet(ControlPath + "/messages", () => Results.Json(mock.Messages.Select(e => e.ToJson()).ToList()));
            app.MapPost(ControlPath + "/faults", async (HttpContext context) =>
            {
                using var reader = new StreamReader(context.Request.Body);
                MockFault? fault;
                try
                {
                    fault = JsonSerializer.Deserialize<MockFault>(await reader.ReadToEndAsync(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                }
                catch (JsonException e)
                {
                    return Results.BadRequest(e.Message);
                }
                if (fault == null) return Results.BadRequest();
                mock.AddFault(fault);
                return Results.Ok();
            });
            app.MapDelete(ControlPath + "/faults", () =>
            {
                mock.ClearFaults();
                return Results.Ok();
            });
            return app;
        }

        static async Task HandleAsync(HttpContext context, MockGoogleWorkspace mock)
        {
            //範囲の区切り (/・:append) を見分けるため、復号する前のパスを使う
            var raw = context.Features.Get<IHttpRequestFeature>()?.RawTarget;
            if (string.IsNullOrEmpty(raw) || !raw.StartsWith('/')) raw = context.Request.PathBase + context.Request.Path.ToUriComponent() + context.Request.QueryString;
            var question = raw.IndexOf('?');
            var rawPath = question < 0 ? raw : raw[..question];
            var path = Uri.UnescapeDataString(rawPath);
            var query = new Dictionary<string, string>(StringComparer.Ordinal);
            var ranges = new List<string>();
            foreach (var (key, values) in context.Request.Query)
            {
                query[key] = values.LastOrDefault() ?? string.Empty;
                if (key == "ranges") ranges.AddRange(values.Select(e => e ?? string.Empty));
            }
            string body;
            using (var reader = new StreamReader(context.Request.Body)) body = await reader.ReadToEndAsync();

            var (response, fault) = mock.Handle(context.Request.Method, rawPath, path, query, ranges, body, context.Request.Headers.Authorization.FirstOrDefault());
            if (fault is { Mode: "DropBefore" or "DropAfter" })
            {
                //応答を返さずに接続を切る (DropAfter は処理した後)
                context.Abort();
                return;
            }
            context.Response.StatusCode = response.Status;
            if (response.RetryAfterSeconds is { } retryAfter) context.Response.Headers.RetryAfter = retryAfter.ToString(CultureInfo.InvariantCulture);
            if (response.Body != null)
            {
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsync(response.Body.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            }
        }
    }
}
