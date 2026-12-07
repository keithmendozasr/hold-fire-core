using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using Microsoft.Extensions.Time.Testing;

namespace HoldFire.UnitTests.Features.Attempts;

[TestFixture]
public class AttemptRulesTests
{
    private const int DisplayTimeMs = 1500;

    private const string ValidReasoning = "He raised the object toward me.";

    private static readonly DateTimeOffset Start = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    private FakeTimeProvider clock = null!;

    private DateTimeOffset Now => clock.GetUtcNow();

    [SetUp]
    public void CreateClock() => clock = new FakeTimeProvider(Start);

    private Attempt Reading() =>
        new()
        {
            State = AttemptState.Reading,
            DisplayTimeMs = DisplayTimeMs,
            StartedAt = Now,
            LastActivityAt = Now,
        };

    private Attempt ImageIssued()
    {
        var attempt = Reading();

        AttemptRules.Ready(attempt, Now);

        return attempt;
    }

    private Attempt ImageShown()
    {
        var attempt = ImageIssued();

        AttemptRules.ImageServed(attempt, Now);

        return attempt;
    }

    /// <summary>An attempt whose image has just hidden; the call clock starts now.</summary>
    private Attempt ImageHidden()
    {
        var attempt = ImageShown();

        clock.Advance(TimeSpan.FromMilliseconds(DisplayTimeMs));

        return attempt;
    }

    private Attempt Reasoning()
    {
        var attempt = ImageHidden();

        AttemptRules.Call(attempt, Decision.Shoot, Now);

        return attempt;
    }

    /// <summary>An attempt whose call window has just closed with no call.</summary>
    private Attempt AwaitingReason()
    {
        var attempt = ImageHidden();

        clock.Advance(AttemptRules.CallTime + AttemptRules.CallTolerance + TimeSpan.FromMilliseconds(1));
        AttemptRules.Evaluate(attempt, Now);

        return attempt;
    }
}
