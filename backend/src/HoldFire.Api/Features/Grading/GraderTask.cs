namespace HoldFire.Api.Features.Grading;

/// <summary>What a grader call is asked for. Each has its own instructions and output schema.</summary>
public enum GraderTask
{
    /// <summary>A score and feedback for an attempt with a call.</summary>
    Grade,

    /// <summary>Feedback for a "no decision".</summary>
    Feedback,

    /// <summary>Questions to think about, for a "no decision" made from fear of error.</summary>
    Questions,
}
