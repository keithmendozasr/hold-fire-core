using HoldFire.Api.Features.Sessions;

namespace HoldFire.Api.Data;

/// <summary>A signed-in session, kept on the server so sign-out ends it for every copy of the cookie (PRD 0004 6.1).</summary>
public class Session
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public Account Account { get; set; } = null!;

    public SignInMethod Method { get; set; }

    /// <summary>Null while an admin has yet to choose. Set once and never changed (PRD 0002 15.6).</summary>
    public SessionMode? Mode { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastUsedAt { get; set; }

    public DateTimeOffset? EndedAt { get; set; }
}
