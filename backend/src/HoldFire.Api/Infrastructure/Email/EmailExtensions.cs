using Microsoft.Extensions.Options;

namespace HoldFire.Api.Infrastructure.Email;

public static class EmailExtensions
{
    /// <summary>
    /// The options are checked when the host starts, not here, because the EF Core tools build the host without any
    /// configuration.
    /// </summary>
    public static WebApplicationBuilder AddHoldFireEmail(this WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();

        builder.Services
            .AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.Section)
            .ValidateDataAnnotations()
            .Validate(options => options.TimeLimit > TimeSpan.Zero, "Email:TimeLimit must be positive.")
            .Validate(
                options => options.Provider != EmailProvider.Graph || options.Graph.IsComplete,
                "Email:Graph needs a TenantId, a ClientId and a ClientSecret.")
            .Validate(
                options => options.Provider != EmailProvider.Smtp || options.Smtp.Host != "",
                "Email:Smtp needs a Host.")
            .Validate(
                options => options.Provider != EmailProvider.Smtp || development || options.Smtp.IsProtected,
                "Outside the Development environment, Email:Smtp needs StartTls or SslOnConnect, a UserName and a Password.")
            .ValidateOnStart();

        builder.Services.AddSingleton(CreateSender);
        builder.Services.AddSingleton<Mailer>();

        return builder;
    }

    private static IEmailSender CreateSender(IServiceProvider services) =>
        services.GetRequiredService<IOptions<EmailOptions>>().Value.Provider switch
        {
            EmailProvider.Graph => ActivatorUtilities.CreateInstance<GraphEmailSender>(services, CreateHttpClient()),
            EmailProvider.Smtp => ActivatorUtilities.CreateInstance<SmtpEmailSender>(services),
            _ => throw new InvalidOperationException("No email provider is configured."),
        };

    /// <summary>The client lives as long as the process, and a pooled connection never looks its host's address up again.</summary>
    private static HttpClient CreateHttpClient() => new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) });
}
