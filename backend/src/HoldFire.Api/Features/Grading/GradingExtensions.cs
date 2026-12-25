using Microsoft.Extensions.Options;

namespace HoldFire.Api.Features.Grading;

public static class GradingExtensions
{
    private static readonly string[] Efforts = ["low", "medium", "high", "xhigh", "max"];

    /// <summary>
    /// Shared by the API and the sweep, which grades interrupted attempts. The options are checked when the host starts,
    /// not here, because the EF Core tools build the host without any configuration.
    /// </summary>
    public static IHostApplicationBuilder AddHoldFireGrading(this IHostApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();

        builder.Services
            .AddOptions<GraderOptions>()
            .BindConfiguration(GraderOptions.Section)
            .ValidateDataAnnotations()
            .Validate(
                options => options.Provider != GraderProvider.Stub || development,
                "The stub grader is allowed only in the Development environment.")
            .Validate(
                options => options.Provider != GraderProvider.Anthropic || !string.IsNullOrWhiteSpace(options.ApiKey),
                "Grader:ApiKey is required for the Anthropic grader.")
            .Validate(options => Efforts.Contains(options.Effort), $"Grader:Effort must be one of: {string.Join(", ", Efforts)}.")
            .Validate(options => options.MaxTokens > 0, "Grader:MaxTokens must be positive.")
            .ValidateOnStart();

        builder.Services.AddSingleton(CreateClient);
        builder.Services.AddSingleton<Grader>();
        builder.Services.AddScoped<GradingService>();

        return builder;
    }

    private static IGraderClient CreateClient(IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<GraderOptions>>();

        return options.Value.Provider switch
        {
            GraderProvider.Stub => ActivatorUtilities.CreateInstance<StubGraderClient>(services),
            GraderProvider.Anthropic => ActivatorUtilities.CreateInstance<AnthropicGraderClient>(
                services,
                AnthropicGraderClient.CreateSdkClient(options.Value.ApiKey!, CreateHttpClient())),
            _ => throw new InvalidOperationException("No grader provider is configured."),
        };
    }

    /// <summary>The client lives as long as the process, and a pooled connection never looks its host's address up again.</summary>
    private static HttpClient CreateHttpClient() => new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) });
}
