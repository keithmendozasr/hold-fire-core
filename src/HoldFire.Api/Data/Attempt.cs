using HoldFire.Api.Features.Attempts;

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

    /// <summary>PostgreSQL's xmin, used as the concurrency token so racing requests cannot record two end states.</summary>
    public uint Version { get; set; }
}
