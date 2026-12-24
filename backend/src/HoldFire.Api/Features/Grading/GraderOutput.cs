namespace HoldFire.Api.Features.Grading;

/// <summary>A reply that passed <see cref="GraderOutputParser"/>. Which fields are set depends on the <see cref="GraderTask"/>.</summary>
public sealed record GraderOutput(
    int? Score = null,
    string? Feedback = null,
    List<string>? Questions = null,
    List<string>? PointsCovered = null,
    List<string>? PointsMissed = null);
