using System.ComponentModel.DataAnnotations;
using MailKit.Security;

namespace HoldFire.Api.Infrastructure.Email;

public enum EmailProvider
{
    Graph,
    Smtp,
}

public sealed class EmailOptions
{
    public const string Section = "Email";

    /// <summary>No default: without email nobody can be invited or sign in with a link, so the app must not start.</summary>
    [Required]
    public EmailProvider? Provider { get; set; }

    [Required]
    [EmailAddress]
    public string FromAddress { get; set; } = "";

    /// <summary>The address each message gives for help, since nobody reads replies to <see cref="FromAddress"/>.</summary>
    [Required]
    [EmailAddress]
    public string SupportAddress { get; set; } = "";

    /// <summary>Also how long a request for a sign-in link always takes to answer (ADR 0005).</summary>
    public TimeSpan TimeLimit { get; set; } = TimeSpan.FromSeconds(5);

    public GraphEmailOptions Graph { get; set; } = new();

    public SmtpEmailOptions Smtp { get; set; } = new();
}

public sealed class GraphEmailOptions
{
    public string TenantId { get; set; } = "";

    public string ClientId { get; set; } = "";

    /// <summary>Injected by the host from its secret store (ADR 0002).</summary>
    public string ClientSecret { get; set; } = "";

    public bool IsComplete => TenantId != "" && ClientId != "" && ClientSecret != "";
}

public sealed class SmtpEmailOptions
{
    public string Host { get; set; } = "";

    public int Port { get; set; } = 587;

    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    public string UserName { get; set; } = "";

    /// <inheritdoc cref="GraphEmailOptions.ClientSecret"/>
    public string Password { get; set; } = "";

    /// <summary>StartTlsWhenAvailable and Auto fall back to plain text when the server offers no TLS.</summary>
    public bool IsProtected =>
        Security is SecureSocketOptions.StartTls or SecureSocketOptions.SslOnConnect &&
        UserName != "" &&
        Password != "";
}
