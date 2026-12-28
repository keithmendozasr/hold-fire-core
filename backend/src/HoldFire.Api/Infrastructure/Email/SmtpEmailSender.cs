using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Options;
using MimeKit;

namespace HoldFire.Api.Infrastructure.Email;

/// <summary>For the local stack, and for any mail service that takes SMTP (ADR 0006).</summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(
        EmailMessage message,
        CancellationToken cancellationToken)
    {
        var smtp = options.Value.Smtp;
        using var mail = ToMimeMessage(message);
        using var client = new SmtpClient();

        try
        {
            await client.ConnectAsync(smtp.Host, smtp.Port, smtp.Security, cancellationToken);

            if (smtp.UserName != "")
            {
                await client.AuthenticateAsync(smtp.UserName, smtp.Password, cancellationToken);
            }

            await client.SendAsync(mail, cancellationToken);
        }
        catch (Exception exception) when (exception
            is SocketException
            or IOException
            or CommandException
            or ProtocolException
            or MailKit.Security.AuthenticationException
            or MailKit.Security.SslHandshakeException)
        {
            throw new EmailFailedException(exception is SmtpCommandException refused
                ? $"{nameof(SmtpCommandException)} {(int)refused.StatusCode}"
                : exception.GetType().Name);
        }
    }

    private MimeMessage ToMimeMessage(EmailMessage message)
    {
        var mail = new MimeMessage
        {
            Subject = message.Subject,
            Body = new BodyBuilder { TextBody = message.Text, HtmlBody = message.Html }.ToMessageBody(),
        };

        mail.From.Add(new MailboxAddress("Hold Fire", options.Value.FromAddress));
        mail.To.Add(new MailboxAddress("", message.To));

        return mail;
    }
}
