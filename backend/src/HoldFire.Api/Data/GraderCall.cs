using HoldFire.Api.Features.Grading;

namespace HoldFire.Api.Data;

/// <summary>
/// One request to the model, failed ones included, so retries count toward cost per grade (PRD 0005 25.1). Token counts
/// are zero when the provider never answered.
/// </summary>
public class GraderCall
{
    public Guid Id { get; set; }

    public Guid GradingRunId { get; set; }

    public Guid PromptVersionId { get; set; }

    public string ModelId { get; set; } = "";

    public GraderCallOutcome Outcome { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public int DurationMs { get; set; }

    public long InputTokens { get; set; }

    public long OutputTokens { get; set; }

    public long CacheReadTokens { get; set; }

    public long CacheWriteTokens { get; set; }
}
