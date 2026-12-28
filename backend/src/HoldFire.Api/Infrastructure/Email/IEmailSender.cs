namespace HoldFire.Api.Infrastructure.Email;

/// <summary>Hands one message to the mail service, or throws <see cref="EmailFailedException"/>. Features send through <see cref="Mailer"/>.</summary>
public interface IEmailSender
{
    Task SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken);
}

/// <summary>The code is logged, so it must not hold the address, the body or a link. A provider's own message can quote them.</summary>
public sealed class EmailFailedException(string code) : Exception($"The mail service did not take the message: {code}.")
{
    public string Code => code;
}
