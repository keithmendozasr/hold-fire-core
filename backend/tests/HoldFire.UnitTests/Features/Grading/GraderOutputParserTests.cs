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

    [Test]
    public void AWellFormedGradeIsRead()
    {
        var output = GraderOutputParser.Parse(GraderTask.Grade, Grade());

        Assert.That(output, Is.Not.Null);
        Assert.That(output!.Score, Is.EqualTo(4));
        Assert.That(output.Feedback, Is.EqualTo("You read his hands."));
        Assert.That(output.PointsCovered, Is.EqualTo(new[] { "the knife" }));
        Assert.That(output.PointsMissed, Is.Empty);
    }

    [TestCase("0")]
    [TestCase("5")]
    public void TheEndsOfTheScaleAreAccepted(string score) =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Grade, Grade(score)), Is.Not.Null);
}
