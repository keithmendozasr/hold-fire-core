namespace HoldFire.Api.Data;

/// <summary>A signed-in session, kept on the server so sign-out ends it for every copy of the cookie (PRD 0004 6.1).</summary>
public class Session
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public Account Account { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? EndedAt { get; set; }
}
