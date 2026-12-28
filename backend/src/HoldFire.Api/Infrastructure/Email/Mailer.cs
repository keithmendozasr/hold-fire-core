using Microsoft.Extensions.Options;

namespace HoldFire.Api.Infrastructure.Email;

/// <summary>
/// Sends within the time limit and reports whether the mail service took the message. A failure is logged with the kind
/// of email and the error code only (ADR 0006), and is never retried: a link could arrive after it has expired.
/// </summary>
public sealed class Mailer(
    IEmailSender sender,
    IOptions<EmailOptions> options,
    ILogger<Mailer> logger)
{
    public async Task<bool> TrySendAsync(
        EmailMessage message,
        CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        limit.CancelAfter(options.Value.TimeLimit);

        try
        {
            await sender.SendAsync(message, limit.Token);

            return true;
        }
        catch (EmailFailedException exception)
        {
            LogFailure(message.Kind, exception.Code);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogFailure(message.Kind, "timeout");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailure(message.Kind, exception.GetType().Name);
        }

        return false;
    }

    private void LogFailure(
        EmailKind kind,
        string code) =>
        logger.LogError("An email of kind {EmailKind} was not sent: {ErrorCode}.", kind, code);
}
