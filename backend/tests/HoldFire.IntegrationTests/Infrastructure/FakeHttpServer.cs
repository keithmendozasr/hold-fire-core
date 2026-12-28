using System.Net;

namespace HoldFire.IntegrationTests.Infrastructure;

public sealed record ReceivedRequest(
    Uri Uri,
    string? Authorization,
    string Body);

/// <summary>Answers an HTTP client in place of the network, with the replies a test queues.</summary>
public sealed class FakeHttpServer : HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> replies = new();

    public List<ReceivedRequest> Requests { get; } = [];

    public void Enqueue(
        HttpStatusCode status,
        string body = "") =>
        replies.Enqueue(new HttpResponseMessage(status) { Content = new StringContent(body, null, "application/json") });

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);

        Requests.Add(new ReceivedRequest(request.RequestUri!, request.Headers.Authorization?.ToString(), body));

        return replies.Dequeue();
    }
}
