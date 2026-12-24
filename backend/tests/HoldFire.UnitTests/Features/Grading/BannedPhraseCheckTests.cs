using HoldFire.Api.Features.Grading;

namespace HoldFire.UnitTests.Features.Grading;

/// <summary>PRD 0005 T2: the banned phrase check (9.2).</summary>
[TestFixture]
public class BannedPhraseCheckTests
{
    private static bool Hits(
        string feedback,
        params string[] phrases) =>
        BannedPhraseCheck.ContainsAny(new GraderOutput(Feedback: feedback), phrases);

    [TestCase("That would be legally justified.")]
    [TestCase("That would be LEGALLY   justified.")]
    [TestCase("That would be legally-justified.")]
    [TestCase("That would be **legally** justified.")]
    [TestCase("Legally\njustified, then.")]
    public void APhraseIsFoundWhateverItsCaseSpacingOrMarkup(string feedback) =>
        Assert.That(Hits(feedback, "legally justified"), Is.True);

    [Test]
    public void CurlyAndStraightApostrophesMatch() =>
        Assert.That(Hits("You wouldn\u2019t be charged.", "wouldn't be charged"), Is.True);
}
