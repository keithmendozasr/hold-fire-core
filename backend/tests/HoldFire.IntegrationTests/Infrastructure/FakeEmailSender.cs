using System.Collections.Concurrent;
using HoldFire.Api.Infrastructure.Email;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>Keeps every message in place of sending it, or refuses them all while <see cref="Failing"/> is set.</summary>
public sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public bool Failing { get; set; }

    public IReadOnlyList<EmailMessage> To(string address) => Sent
        .Where(message => message.To == address)
        .ToList();

    /// <summary>The token of the newest link sent to the address, read from the plain-text body as a user would open it.</summary>
    public string LastTokenTo(string address) => To(address)
        .SelectMany(message => message.Text.Split('\n'))
        .Last(line => line.StartsWith("http", StringComparison.Ordinal))
        .Split('#')[1];

    public Task SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken)
    {
        if (Failing)
        {
            throw new EmailFailedException("fake");
        }

        Sent.Enqueue(message);

        return Task.CompletedTask;
    }
}
