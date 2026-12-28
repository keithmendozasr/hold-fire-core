namespace HoldFire.Api.Infrastructure.PublicSite;

/// <summary>Where users reach the web app. Links are built from this and never from a request's Host header, which the sender controls (ADR 0005).</summary>
public sealed class PublicSiteOptions
{
    public const string Section = "PublicSite";

    /// <summary>The origin alone, such as https://app.holdfire.app.</summary>
    public string Address { get; set; } = "";

    public Uri? Origin =>
        Uri.TryCreate(Address, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
        uri.GetLeftPart(UriPartial.Authority) == Address.TrimEnd('/')
            ? uri
            : null;
}
