namespace HoldFire.Api.Features.Attempts;

/// <summary>A scheduled attempt at the current-cycle scenario, or a replay the trainee chose (PRD 0004 UF3.4).</summary>
public enum AttemptKind
{
    Scheduled,
    Replay,
}
