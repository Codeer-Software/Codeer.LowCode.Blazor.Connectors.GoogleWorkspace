using System.Net;
using System.Text;

namespace Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Test.Harness
{
    /// <summary>送った要求 (本文は文字にしたもの)。</summary>
    public sealed record FakeRequest(HttpMethod Method, Uri Uri, string? Authorization, string? ContentType, string Body);

    /// <summary>
    /// 偽物の HTTP。要求を記録し、respond が返す応答を返す (null を返せば例外を投げたことにできるよう、respond の中で例外を投げてよい)。
    /// モックを立てずに、送る要求の形とエラーの扱いを細かく確かめる。
    /// </summary>
    public sealed class FakeHandler(Func<FakeRequest, int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<FakeRequest> Requests { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            var recorded = new FakeRequest(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), request.Content?.Headers.ContentType?.MediaType, body);
            int index;
            lock (Requests)
            {
                Requests.Add(recorded);
                index = Requests.Count - 1;
            }
            return respond(recorded, index);
        }

        public static HttpResponseMessage Json(HttpStatusCode status, string json, int? retryAfterSeconds = null)
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            if (retryAfterSeconds is { } seconds) response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(seconds));
            return response;
        }

        public static HttpResponseMessage Token(string token = "fake-token", int expiresIn = 3600)
            => Json(HttpStatusCode.OK, $"{{\"access_token\":\"{token}\",\"expires_in\":{expiresIn},\"token_type\":\"Bearer\"}}");

        public static HttpResponseMessage Error(HttpStatusCode status, string message = "error", string statusName = "INVALID_ARGUMENT", int? retryAfterSeconds = null)
            => Json(status, $"{{\"error\":{{\"code\":{(int)status},\"message\":\"{message}\",\"status\":\"{statusName}\"}}}}", retryAfterSeconds);
    }
}
