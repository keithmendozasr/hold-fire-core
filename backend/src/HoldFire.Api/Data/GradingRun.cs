using HoldFire.Api.Features.Grading;

namespace HoldFire.Api.Data;

/// <summary>One grader call and its automatic retries. A run left without an end was interrupted or superseded.</summary>
public class GradingRun
{
    public Guid Id { get; set; }

    public Guid AttemptId { get; set; }

    public GradingTrigger Trigger { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public GradingStatus? Result { get; set; }

    public List<GraderCall> Calls { get; set; } = [];
}
