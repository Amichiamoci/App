namespace Amichiamoci.Tests.Support;

/// <summary>Answers HTTP requests with a function.</summary>
public sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> reply) : HttpMessageHandler
{
    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> reply) : this(request => Task.FromResult(reply(request)))
    {
    }

    public HttpClient Client(string address = "https://service.invalid/") => new(this) { BaseAddress = new(address) };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => reply(request);
}
