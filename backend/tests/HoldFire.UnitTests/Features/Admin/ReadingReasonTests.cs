using HoldFire.Api.Data;
using HoldFire.Api.Features.Admin;

namespace HoldFire.UnitTests.Features.Admin;

/// <summary>PRD 0002 T5: what counts as a reason for reading a trainee's text. The audit log keeps it for good.</summary>
[TestFixture]
public class ReadingReasonTests
{
    private static readonly Account Trainee = new() { Email = "al.lee@example.com", Name = "Al" };

    [TestCase("Checking a disputed grade", null)]
    [TestCase("Also checking the general tone", null)]
    [TestCase(null, ReadingReasonRefusal.ReasonMissing)]
    [TestCase(" \n ", ReadingReasonRefusal.ReasonMissing)]
    [TestCase("Null \0 inside", ReadingReasonRefusal.ReasonMissing)]
    [TestCase("AL asked me to", ReadingReasonRefusal.ReasonNamesTrainee)]
    [TestCase("Asked by al.lee@example.com.", ReadingReasonRefusal.ReasonNamesTrainee)]
    public void TheReasonMustSaySomethingWithoutNamingTheTrainee(
        string? reason,
        ReadingReasonRefusal? expected) =>
        Assert.That(ReadingReason.Check(reason, Trainee), Is.EqualTo(expected));

    [TestCase("Sam A. Taylor", "Sam disputes this grade", ReadingReasonRefusal.ReasonNamesTrainee)]
    [TestCase("Sam A. Taylor", "Asked by taylor", ReadingReasonRefusal.ReasonNamesTrainee)]
    [TestCase("Sam A. Taylor", "Checking a disputed grade", null)]
    [TestCase("Mary-Jane Smith", "Mary disputes this grade", ReadingReasonRefusal.ReasonNamesTrainee)]
    [TestCase("William “Bob” Smith", "Asked by Bob", ReadingReasonRefusal.ReasonNamesTrainee)]
    [TestCase("J. K.", "J. K. asked", ReadingReasonRefusal.ReasonNamesTrainee)]
    [TestCase("李 明", "Asked by 明", ReadingReasonRefusal.ReasonNamesTrainee)]
    public void OnePartOfTheNameIsEnoughToNameTheTrainee(
        string name,
        string reason,
        ReadingReasonRefusal? expected) =>
        Assert.That(
            ReadingReason.Check(reason, new Account { Email = "someone@example.com", Name = name }),
            Is.EqualTo(expected));

    [TestCase(500, null)]
    [TestCase(501, ReadingReasonRefusal.ReasonTooLong)]
    public void TheReasonHasAMaximumLength(
        int length,
        ReadingReasonRefusal? expected) =>
        Assert.That(ReadingReason.Check(new string('x', length), Trainee), Is.EqualTo(expected));
}
