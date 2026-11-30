using Fuzn.FluentHttp;
using Fuzn.TestFuzn.Plugins.Http;

namespace Fuzn.TestFuzn.Tests;

/// <summary>
/// An HTTP client that keeps one connection to the server, to test the wait for a connection.
/// </summary>
public class SingleConnectionHttpClient : IHttpClient
{
    public HttpClient HttpClient { get; }

    public SingleConnectionHttpClient(HttpClient httpClient)
    {
        HttpClient = httpClient;
    }

    public FluentHttpRequest CreateHttpRequest()
    {
        return HttpClient.Request();
    }
}
