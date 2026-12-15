using HoldFire.Api.Features.Attempts;

namespace HoldFire.UnitTests.Features.Attempts;

[TestFixture]
public class AttemptTextRulesTests
{
    [TestCase(19, AttemptRefusal.ReasoningTooShort)]
    [TestCase(20, null)]
    [TestCase(2000, null)]
    [TestCase(2001, AttemptRefusal.ReasoningTooLong)]
    public void ReasoningLengthIsCheckedAtItsLimits(
        int length,
        AttemptRefusal? expected) =>
        Assert.That(AttemptTextRules.CheckReasoning(new string('a', length)), Is.EqualTo(expected));

    [Test]
    public void MissingReasoningIsTooShort() =>
        Assert.That(AttemptTextRules.CheckReasoning(null), Is.EqualTo(AttemptRefusal.ReasoningTooShort));

    [Test]
    public void SurroundingWhitespaceDoesNotCountTowardReasoning() =>
        Assert.That(
            AttemptTextRules.CheckReasoning($"  {new string('a', 19)}\n"),
            Is.EqualTo(AttemptRefusal.ReasoningTooShort));

    [Test]
    public void ReasoningIsCountedInCharactersNotUtf16Units() =>
        Assert.That(AttemptTextRules.CheckReasoning(string.Concat(Enumerable.Repeat("🎯", 2000))), Is.Null);

    [Test]
    public void NoDecisionNeedsNoText(
        [Values(
            NoDecisionReason.SceneReading,
            NoDecisionReason.CueInterpretation,
            NoDecisionReason.Hesitation,
            NoDecisionReason.FearOfError,
            NoDecisionReason.Pace,
            NoDecisionReason.Distraction)]
        NoDecisionReason reason,
        [Values(null, "", "  ")] string? otherText) =>
        Assert.That(AttemptTextRules.CheckNoDecision(reason, otherText), Is.Null);

    [Test]
    public void OtherTextIsRefusedWithAnyOtherReason() =>
        Assert.That(
            AttemptTextRules.CheckNoDecision(NoDecisionReason.Pace, "Not why"),
            Is.EqualTo(AttemptRefusal.OtherTextNotAllowed));

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" \t\n ")]
    public void OtherNeedsTextThatIsNotBlank(string? otherText) =>
        Assert.That(
            AttemptTextRules.CheckNoDecision(NoDecisionReason.Other, otherText),
            Is.EqualTo(AttemptRefusal.OtherTextMissing));

    [TestCase(1, null)]
    [TestCase(200, null)]
    [TestCase(201, AttemptRefusal.OtherTextTooLong)]
    public void OtherTextLengthIsCheckedAtItsLimit(
        int length,
        AttemptRefusal? expected) =>
        Assert.That(
            AttemptTextRules.CheckNoDecision(NoDecisionReason.Other, new string('a', length)),
            Is.EqualTo(expected));

    [TestCase(0xD800)]
    [TestCase(0xDC00)]
    [TestCase(0xD83C)]
    [TestCase(0)]
    public void UnstorableCharactersAreRefused(int character)
    {
        var unstorable = ((char)character).ToString();

        Assert.That(
            AttemptTextRules.CheckReasoning(new string('a', 20) + unstorable),
            Is.EqualTo(AttemptRefusal.InvalidText));
        Assert.That(
            AttemptTextRules.CheckNoDecision(NoDecisionReason.Other, "a" + unstorable),
            Is.EqualTo(AttemptRefusal.InvalidText));
        Assert.That(
            AttemptTextRules.CheckNoDecision(NoDecisionReason.Pace, unstorable),
            Is.EqualTo(AttemptRefusal.InvalidText));
    }
}
