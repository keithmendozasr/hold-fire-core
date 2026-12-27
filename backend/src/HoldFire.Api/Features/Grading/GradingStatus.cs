namespace HoldFire.Api.Features.Grading;

public enum GradingStatus
{
    /// <summary>Waiting for the grader.</summary>
    Pending,

    Graded,

    /// <summary>Every try failed. The trainee can retry grading (PRD 0005 10.3).</summary>
    NotGraded,

    /// <summary>A "no decision" whose reason gets no grader call (PRD 0001 No-decision feedback).</summary>
    NotRequired,
}
