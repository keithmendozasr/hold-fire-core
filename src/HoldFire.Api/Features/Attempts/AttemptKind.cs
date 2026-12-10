namespace HoldFire.Api.Features.Attempts;

/// <summary>A scheduled attempt at the current-cycle scenario, or a replay the trainee chose.</summary>
public enum AttemptKind
{
    Scheduled,
    Replay,
}
