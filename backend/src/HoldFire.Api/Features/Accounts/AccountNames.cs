using HoldFire.Api.Data.Configurations;
using HoldFire.Api.Features.Attempts;

namespace HoldFire.Api.Features.Accounts;

public static class AccountNames
{
    /// <summary>Null when the name is blank, too long, or has characters that cannot be stored or shown on one line.</summary>
    public static string? Normalize(string? name)
    {
        if (!AttemptTextRules.IsStorable(name) || AttemptTextRules.Normalize(name) is not { } trimmed)
        {
            return null;
        }

        return trimmed.EnumerateRunes().Count() <= AccountConfiguration.NameMaxLength && !trimmed.Any(char.IsControl)
            ? trimmed
            : null;
    }
}
