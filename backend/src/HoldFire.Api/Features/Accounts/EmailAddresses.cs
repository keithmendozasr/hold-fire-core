using System.Text.RegularExpressions;

namespace HoldFire.Api.Features.Accounts;

public static partial class EmailAddresses
{
    public const int MaxLength = 254;

    /// <summary>Hold Fire controls these mailboxes, which receive the links that set up an admin (PRD 0002 15.7).</summary>
    public const string AdminDomain = "@holdfire.app";

    /// <summary>
    /// The form an address is stored and looked up in; null when it is not an address. Only plain ASCII addresses are
    /// taken, so two that look alike cannot be different accounts.
    /// </summary>
    public static string? Normalize(string? address)
    {
        var trimmed = address?.Trim().ToLowerInvariant();

        return trimmed is { Length: <= MaxLength } && Address().IsMatch(trimmed) ? trimmed : null;
    }

    public static bool IsAdminAddress(string? normalized) => normalized is not null && normalized.EndsWith(AdminDomain, StringComparison.Ordinal);

    [GeneratedRegex(@"^[a-z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+\z")]
    private static partial Regex Address();
}
