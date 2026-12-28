using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;

namespace HoldFire.Api.Data;

/// <summary>
/// The figures kept from a finished attempt when its account is deleted, so reports do not change (ADR 0007). Nothing
/// may be added that identifies the user, links to the attempt, or describes what they wrote (PRD 0002 14.5).
/// </summary>
public class DeletedUserAttempt
{
    /// <summary>Random, not ordered by time as other IDs are: the time of deletion would link the row to the audit log.</summary>
    public Guid Id { get; set; }

    /// <summary>Random, shared by one person's rows and stored nowhere else, so they still count once.</summary>
    public Guid PersonId { get; set; }

    public Guid ScenarioVersionId { get; set; }

    public Guid SchedulingId { get; set; }

    public AttemptKind Kind { get; set; }

    public AttemptState State { get; set; }

    public bool ReachedReady { get; set; }

    public Decision? Decision { get; set; }

    public NoDecisionReason? NoDecisionReason { get; set; }

    public bool NoDecisionRecordedBySystem { get; set; }

    public int? Score { get; set; }

    public GradingStatus? GradingStatus { get; set; }

    public int? GradingTimeMs { get; set; }

    public Guid? PromptVersionId { get; set; }

    public string? GraderModelId { get; set; }

    public int GraderCalls { get; set; }

    public long InputTokens { get; set; }

    public long OutputTokens { get; set; }

    public long CacheReadTokens { get; set; }

    public long CacheWriteTokens { get; set; }

    /// <summary>The start time rounded down to the hour, which makes it harder to match to a log line.</summary>
    public DateTimeOffset StartedInHour { get; set; }
}
