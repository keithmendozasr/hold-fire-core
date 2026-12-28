using System.Net;
using System.Text.Json;
using HoldFire.Api.Infrastructure.Email;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace HoldFire.IntegrationTests.Infrastructure.Email;

/// <summary>ADR 0006: the calls the app makes to Microsoft 365, checked against a fake HTTP server.</summary>
[TestFixture]
public class GraphEmailSenderTests
{
    private const string TokenReply = """{"token_type":"Bearer","expires_in":3599,"access_token":"token-1"}""";

    private static readonly EmailMessage Message = new(
        EmailKind.SignInLink,
        "trainee@example.com",
        "A subject",
        "Plain text",
        "<p>HTML</p>");

    private FakeTimeProvider clock = null!;

    private FakeHttpServer server = null!;

    private GraphEmailSender sender = null!;

    [SetUp]
    public void CreateSender()
    {
        var options = new EmailOptions
        {
            Provider = EmailProvider.Graph,
            FromAddress = "no-reply@holdfire.app",
            Graph = new GraphEmailOptions { TenantId = "tenant-1", ClientId = "client-1", ClientSecret = "secret-1" },
        };

        clock = new FakeTimeProvider();
        server = new FakeHttpServer();
        sender = new GraphEmailSender(new HttpClient(server), Options.Create(options), clock);
    }

    [TearDown]
    public void DisposeSender()
    {
        sender.Dispose();
        server.Dispose();
    }

    private Task SendAsync() => sender.SendAsync(Message, CancellationToken.None);

    [Test]
    public async Task AMessageIsSentAsTheNoReplyMailboxAndNotKeptInSentItems()
    {
        server.Enqueue(HttpStatusCode.OK, TokenReply);
        server.Enqueue(HttpStatusCode.Accepted);

        await SendAsync();

        var (uri, authorization, body) = server.Requests[1];
        using var sent = JsonDocument.Parse(body);
        var message = sent.RootElement.GetProperty("message");

        Assert.That(uri.AbsoluteUri, Is.EqualTo("https://graph.microsoft.com/v1.0/users/no-reply%40holdfire.app/sendMail"));
        Assert.That(authorization, Is.EqualTo("Bearer token-1"));
        Assert.That(sent.RootElement.GetProperty("saveToSentItems").GetBoolean(), Is.False);
        Assert.That(message.GetProperty("subject").GetString(), Is.EqualTo(Message.Subject));
        Assert.That(message.GetProperty("body").GetProperty("content").GetString(), Is.EqualTo(Message.Html));
        Assert.That(
            message.GetProperty("toRecipients")[0].GetProperty("emailAddress").GetProperty("address").GetString(),
            Is.EqualTo(Message.To));
    }

    [Test]
    public async Task TheAppSignsInAsItselfAndReusesTheTokenUntilItNearsItsExpiry()
    {
        server.Enqueue(HttpStatusCode.OK, TokenReply);
        server.Enqueue(HttpStatusCode.Accepted);
        server.Enqueue(HttpStatusCode.Accepted);
        server.Enqueue(HttpStatusCode.OK, TokenReply);
        server.Enqueue(HttpStatusCode.Accepted);

        await SendAsync();
        await SendAsync();
        clock.Advance(TimeSpan.FromMinutes(55));
        await SendAsync();

        var tokenRequests = server.Requests
            .Where(request => request.Uri.AbsoluteUri == "https://login.microsoftonline.com/tenant-1/oauth2/v2.0/token")
            .ToList();

        Assert.That(server.Requests, Has.Count.EqualTo(5));
        Assert.That(tokenRequests, Has.Count.EqualTo(2));
        Assert.That(tokenRequests[0].Body, Does.Contain("grant_type=client_credentials").And.Contain("client_secret=secret-1"));
    }

    [Test]
    public void ARefusalGivesTheErrorCodeAndNothingElse()
    {
        server.Enqueue(HttpStatusCode.OK, TokenReply);
        server.Enqueue(HttpStatusCode.Forbidden, """{"error":{"code":"ErrorAccessDenied","message":"trainee@example.com was refused"}}""");

        var failure = Assert.ThrowsAsync<EmailFailedException>(SendAsync);

        Assert.That(failure!.Code, Is.EqualTo("sendMail 403 ErrorAccessDenied"));
    }

    [Test]
    public void AnExpiredClientSecretIsReportedByItsCode()
    {
        server.Enqueue(HttpStatusCode.Unauthorized, """{"error":"invalid_client","error_description":"AADSTS7000222: The secret is expired."}""");

        var failure = Assert.ThrowsAsync<EmailFailedException>(SendAsync);

        Assert.That(failure!.Code, Is.EqualTo("token 401 invalid_client"));
    }
}
