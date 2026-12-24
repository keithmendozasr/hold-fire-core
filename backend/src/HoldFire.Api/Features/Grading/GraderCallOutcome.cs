namespace HoldFire.Api.Features.Grading;

/// <summary>How one grader call ended. Everything but <see cref="Valid"/> uses up a retry (PRD 0005 10.1).</summary>
public enum GraderCallOutcome
{
    Valid,
    InvalidOutput,
    BannedPhrase,
    TimedOut,
    RateLimited,
    Unavailable,
    Refused,
}
