namespace HoldFire.Api.Infrastructure.PublicSite;

/// <summary>Where users reach the web app. Links are built from this and never from a request's Host header, which the sender controls (ADR 0005).</summary>
public sealed class PublicSiteOptions
{
    public const string Section = "PublicSite";

    /// <summary>The origin alone, such as https://app.holdfire.app.</summary>
    public string Address { get; set; } = "";

    /// <summary>
    /// The domain passkeys belong to: the address's host or a parent of it. Passkeys stop working if it changes, so it is
    /// set on its own and the app can move to another subdomain.
    /// </summary>
    public string PasskeyDomain { get; set; } = "";

    public bool PasskeyDomainFits =>
        Origin is { } origin &&
        PasskeyDomain != "" &&
        (origin.Host == PasskeyDomain || origin.Host.EndsWith($".{PasskeyDomain}", StringComparison.Ordinal));

    public Uri? Origin =>
        Uri.TryCreate(Address, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
        uri.UserInfo == "" &&
        uri.GetLeftPart(UriPartial.Authority) == Address.TrimEnd('/')
            ? uri
            : null;
}
