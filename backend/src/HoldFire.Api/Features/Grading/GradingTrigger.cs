namespace HoldFire.Api.Features.Grading;

/// <summary>What started a grading run.</summary>
public enum GradingTrigger
{
    Submit,

    /// <summary>The sweep's single extra try after an interruption (PRD 0005 10.4).</summary>
    Scheduled,

    TraineeRetry,
}
