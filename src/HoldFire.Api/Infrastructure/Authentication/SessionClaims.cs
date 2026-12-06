using System.Security.Claims;

namespace HoldFire.Api.Infrastructure.Authentication;

public static class SessionClaims
{
    public const string SessionId = "sid";

    public const string AccountId = ClaimTypes.NameIdentifier;

    public static ClaimsPrincipal CreatePrincipal(Guid accountId, Guid sessionId, string authenticationType)
    {
        Claim[] claims =
        [
            new(AccountId, accountId.ToString()),
            new(SessionId, sessionId.ToString()),
        ];

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType));
    }

    public static Guid? GetAccountId(this ClaimsPrincipal principal) => ParseGuid(principal.FindFirstValue(AccountId));

    public static Guid? GetSessionId(this ClaimsPrincipal principal) => ParseGuid(principal.FindFirstValue(SessionId));

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var id) ? id : null;
}
