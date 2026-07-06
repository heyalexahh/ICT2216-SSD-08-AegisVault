using System.Net;

namespace AegisVault.Tests.Fakes;

// Minimal IHttpClientFactory whose clients always return one canned response, so
// BlockExplorerImportControl can be exercised without touching the network.
public sealed class StubHttpClientFactory : IHttpClientFactory
{
    private readonly HttpStatusCode _status;
    private readonly string _body;

    public StubHttpClientFactory(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        _body = body;
        _status = status;
    }

    public HttpClient CreateClient(string name) => new(new StubHandler(_status, _body));

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body;

        public StubHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(_status) { Content = new StringContent(_body) });
    }
}
