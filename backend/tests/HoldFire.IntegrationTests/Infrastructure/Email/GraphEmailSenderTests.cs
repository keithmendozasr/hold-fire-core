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
}
