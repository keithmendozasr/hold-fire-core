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

    [TestCase("-1")]
    [TestCase("6")]
    [TestCase("2.5")]
    [TestCase("\"4\"")]
    [TestCase("null")]
    public void AScoreThatIsNotAWholeNumberFromZeroToFiveIsRefused(string score) =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Grade, Grade(score)), Is.Null);

    [Test]
    public void MalformedJsonIsRefused() =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Grade, Grade()[..^5]), Is.Null);

    [Test]
    public void DoubleEncodedJsonIsRefused() =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Grade, System.Text.Json.JsonSerializer.Serialize(Grade())), Is.Null);

    [Test]
    public void ADoubleEncodedListIsRefused() =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Grade, Grade(covered: "\"[]\"")), Is.Null);

    [TestCase("""{"score":4,"feedback":"Text."}""")]
    [TestCase("""{"points_covered":[],"points_missed":[],"score":4,"feedback":"Text.","verdict":"pass"}""")]
    public void AMissingOrUnexpectedFieldIsRefused(string text) =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Grade, text), Is.Null);

    [TestCase("\"  \"")]
    [TestCase("\"a\\u0000b\"")]
    [TestCase("\"a\\ud800b\"")]
    public void FeedbackThatIsBlankOrCannotBeStoredIsRefused(string feedback) =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Grade, Grade(feedback: feedback)), Is.Null);

    [Test]
    public void AFieldNameThatIsNotValidTextIsRefused() =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Feedback, """{"\ud800":"Look at the hands first."}"""), Is.Null);

    [Test]
    public void NoDecisionFeedbackIsRead() =>
        Assert.That(
            GraderOutputParser.Parse(GraderTask.Feedback, """{"feedback":"Look at the hands first."}"""),
            Is.EqualTo(new GraderOutput(Feedback: "Look at the hands first.")));

    [TestCase("""{"feedback":"Look at the hands first.","score":3}""")]
    [TestCase("""{"questions":["What was in his hand?"]}""")]
    public void NoDecisionFeedbackWithAScoreOrQuestionsIsRefused(string text) =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Feedback, text), Is.Null);

    [TestCase(0, false)]
    [TestCase(1, true)]
    [TestCase(3, true)]
    [TestCase(4, false)]
    public void OneToThreeQuestionsAreAccepted(
        int count,
        bool accepted)
    {
        var questions = string.Join(',', Enumerable.Repeat("\"What was in his hand?\"", count));
        var output = GraderOutputParser.Parse(GraderTask.Questions, $$"""{"questions":[{{questions}}]}""");

        Assert.That(output is not null, Is.EqualTo(accepted));
    }

    [Test]
    public void QuestionsWithAScoreAreRefused() =>
        Assert.That(GraderOutputParser.Parse(GraderTask.Questions, """{"questions":["Why?"],"score":3}"""), Is.Null);
}
