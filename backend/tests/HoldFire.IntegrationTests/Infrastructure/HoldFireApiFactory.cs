using HoldFire.Api.Data;
using HoldFire.Api.Features.Grading;
using HoldFire.Api.Infrastructure.ClientAddress;
using HoldFire.Api.Infrastructure.Email;
using HoldFire.Api.Infrastructure.Media;
using HoldFire.Api.Infrastructure.PublicSite;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the API in-process against the test run's PostgreSQL, in the given environment, on a fake clock the tests
/// move, with test images, a fake grader and a fake email sender. Cookies are protected with ephemeral keys, since the deployed key ring is not present in tests.
/// <paramref name="configureServices"/> lets a test replace or add services, for example to make the database fail.
/// </summary>
public sealed class HoldFireApiFactory(
    string environment = "Development",
    Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<Program>
{
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero));

    public FakeGraderClient Grader { get; } = new();

    public FakeEmailSender Email { get; } = new();

    public CapturedLogs Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting($"ConnectionStrings:{DataExtensions.ConnectionStringName}", PostgresDatabase.ConnectionString);
        builder.UseSetting($"{GraderOptions.Section}:{nameof(GraderOptions.Provider)}", nameof(GraderProvider.Anthropic));
        builder.UseSetting($"{GraderOptions.Section}:{nameof(GraderOptions.ApiKey)}", "not-a-key");
        builder.UseSetting($"{EmailOptions.Section}:{nameof(EmailOptions.Provider)}", nameof(EmailProvider.Smtp));
        builder.UseSetting($"{EmailOptions.Section}:{nameof(EmailOptions.FromAddress)}", "no-reply@holdfire.app");
        builder.UseSetting($"{EmailOptions.Section}:{nameof(EmailOptions.SupportAddress)}", "support@holdfire.app");
        builder.UseSetting($"{EmailOptions.Section}:{nameof(EmailOptions.TimeLimit)}", "00:00:01");
        builder.UseSetting($"{EmailOptions.Section}:{nameof(EmailOptions.Smtp)}:{nameof(SmtpEmailOptions.Host)}", "mail.invalid");
        builder.UseSetting($"{EmailOptions.Section}:{nameof(EmailOptions.Smtp)}:{nameof(SmtpEmailOptions.UserName)}", "not-a-user");
        builder.UseSetting($"{EmailOptions.Section}:{nameof(EmailOptions.Smtp)}:{nameof(SmtpEmailOptions.Password)}", "not-a-password");
        builder.UseSetting($"{PublicSiteOptions.Section}:{nameof(PublicSiteOptions.Address)}", "https://app.holdfire.app");
        builder.UseSetting($"{PublicSiteOptions.Section}:{nameof(PublicSiteOptions.PasskeyDomain)}", "holdfire.app");
        builder.UseSetting($"{ClientAddressOptions.Section}:{nameof(ClientAddressOptions.TrustedProxies)}:0", "10.0.0.0/8");
        builder.UseSetting($"{ClientAddressOptions.Section}:{nameof(ClientAddressOptions.SignInRequestsPerHour)}", "100000");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IMediaStore, FakeMediaStore>();
            services.AddSingleton<IGraderClient>(Grader);
            services.AddSingleton<IEmailSender>(Email);
            services.AddSingleton<ILoggerProvider>(Logs);
            services
                .AddDataProtection()
                .UseEphemeralDataProtectionProvider();
            configureServices?.Invoke(services);
        });
    }
}
