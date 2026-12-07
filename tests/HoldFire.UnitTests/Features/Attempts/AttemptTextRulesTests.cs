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
}
