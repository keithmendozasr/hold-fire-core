using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;

namespace HoldFire.Api.Data;

/// <summary>
/// One run of a scenario. Its state is brought up to date from the stored timestamps whenever it is read or
/// written (ADR 0002), so <see cref="LastActivityAt"/> is updated on every request that counts as activity.
/// <see cref="Reasoning"/> and <see cref="NoDecisionOtherText"/> are sensitive and must never be logged.
/// </summary>
public class Attempt
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    /// <summary>
    /// The session the attempt runs on; only that session may act on it. Null once the session row is removed, so
    /// pruning sessions (or removing the dev-only sign-in) never deletes attempt history.
    /// </summary>
    public Guid? SessionId { get; set; }

    public Guid SchedulingId { get; set; }

    public Scheduling Scheduling { get; set; } = null!;

    public Guid ScenarioVersionId { get; set; }

    public ScenarioVersion ScenarioVersion { get; set; } = null!;

    public AttemptKind Kind { get; set; }

    public AttemptState State { get; set; }

    /// <summary>The display time used for this attempt, copied from the scenario version (PRD 0004 2.1).</summary>
    public int DisplayTimeMs { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? ReadyAt { get; set; }

    public DateTimeOffset? ImageServedAt { get; set; }

    public DateTimeOffset? ImageShownAt { get; set; }

    public DateTimeOffset? ImageHiddenAt { get; set; }

    public DateTimeOffset? CallAt { get; set; }

    public Decision? Decision { get; set; }

    public string? Reasoning { get; set; }

    public NoDecisionReason? NoDecisionReason { get; set; }

    public string? NoDecisionOtherText { get; set; }

    /// <summary>True when the server recorded the distraction reason because the trainee left at the reason picker.</summary>
    public bool NoDecisionRecordedBySystem { get; set; }

    public DateTimeOffset LastActivityAt { get; set; }

    public DateTimeOffset? EndedAt { get; set; }

    /// <summary>Null until the attempt is submitted, and always for an abandoned one.</summary>
    public GradingStatus? GradingStatus { get; set; }

    /// <summary>The run allowed to save this attempt's result; an earlier run that finishes late is ignored (ADR 0004).</summary>
    public Guid? GradingRunId { get; set; }

    public GradingTrigger? GradingTrigger { get; set; }

    /// <summary>
    /// Where the grading time is counted from: the submit, or the trainee's own retry. The scheduled job's try does not
    /// move it, so the wait after an interruption is counted (PRD 0005 23.1).
    /// </summary>
    public DateTimeOffset? GradingRequestedAt { get; set; }

    /// <summary>When the current run started, which is what an interruption is worked out from (PRD 0005 10.4).</summary>
    public DateTimeOffset? GradingStartedAt { get; set; }

    public DateTimeOffset? GradingFinishedAt { get; set; }

    public int? GradingTimeMs { get; set; }

    /// <summary>Null for a "no decision", which is never scored.</summary>
    public int? Score { get; set; }

    public string? Feedback { get; set; }

    public List<string>? Questions { get; set; }

    /// <summary>Kept to audit disagreements; never sent to the trainee (PRD 0005 7.4).</summary>
    public List<string>? PointsCovered { get; set; }

    /// <inheritdoc cref="PointsCovered"/>
    public List<string>? PointsMissed { get; set; }

    public Guid? PromptVersionId { get; set; }

    public string? GraderModelId { get; set; }

    /// <summary>PostgreSQL's xmin, used as the concurrency token so racing requests cannot record two end states.</summary>
    public uint Version { get; set; }
}
