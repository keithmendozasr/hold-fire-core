using HoldFire.Api.Features.Grading;

namespace HoldFire.UnitTests.Features.Grading;

/// <summary>PRD 0005 T2 and T9: which grader replies are accepted.</summary>
[TestFixture]
public class GraderOutputParserTests
{
    private static string Grade(
        string score = "4",
        string feedback = "\"You read his hands.\"",
        string covered = "[\"the knife\"]") =>
        $$"""{"points_covered":{{covered}},"points_missed":[],"score":{{score}},"feedback":{{feedback}}}""";
}
