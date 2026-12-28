using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.PublicSite;
using Microsoft.Extensions.Options;

namespace HoldFire.Api.Features.SignIn;

/// <summary>
/// The page each link opens (web/src/links.ts). The token goes in the fragment, which browsers do not send to servers,
/// so it stays out of access logs.
/// </summary>
public sealed class LinkAddresses(IOptions<PublicSiteOptions> options)
{
    public Uri For(
        LinkPurpose purpose,
        AccountRole role,
        string token) =>
        new(options.Value.Origin!, $"{PathOf(purpose, role)}#{token}");

    private static string PathOf(
        LinkPurpose purpose,
        AccountRole role) =>
        purpose switch
        {
            LinkPurpose.Invitation when role == AccountRole.Trainee => "/invitation",
            LinkPurpose.Invitation => "/admin-invitation",
            LinkPurpose.SignIn => "/sign-in",
            LinkPurpose.PasskeySetup => "/passkey-setup",
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, null),
        };
}
