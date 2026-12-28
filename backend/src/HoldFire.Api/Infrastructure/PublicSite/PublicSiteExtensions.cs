namespace HoldFire.Api.Infrastructure.PublicSite;

public static class PublicSiteExtensions
{
    public static WebApplicationBuilder AddHoldFirePublicSite(this WebApplicationBuilder builder)
    {
        var development = builder.Environment.IsDevelopment();

        builder.Services
            .AddOptions<PublicSiteOptions>()
            .BindConfiguration(PublicSiteOptions.Section)
            .Validate(
                options => options.Origin is { } origin && (development || origin.Scheme == Uri.UriSchemeHttps),
                "PublicSite:Address must be the web app's origin, with https outside the Development environment.")
            .Validate(
                options => options.PasskeyDomainFits,
                "PublicSite:PasskeyDomain must be the host of PublicSite:Address or a parent of it.")
            .ValidateOnStart();

        return builder;
    }
}
