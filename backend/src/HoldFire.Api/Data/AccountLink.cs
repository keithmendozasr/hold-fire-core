using HoldFire.Api.Features.SignIn;

namespace HoldFire.Api.Data;

/// <summary>
/// A link sent to an account's email address (ADR 0005). A new link cancels the account's earlier ones. Rows stay for a
/// while after use, since they are what the hourly limit counts.
/// </summary>
public class AccountLink
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public LinkPurpose Purpose { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? UsedAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }
}
