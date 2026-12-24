using HoldFire.Api.Features.Grading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace HoldFire.UnitTests.Features.Grading;

/// <summary>PRD 0005 T2 and T7: the retry budget, with a fake client and clock.</summary>
[TestFixture]
public class GraderTests
{
    private const string ValidGrade = """{"points_covered":[],"points_missed":[],"score":4,"feedback":"You read his hands."}""";

    private static readonly GraderUsage Usage = new(100, 20, 0, 0);

    private static readonly GraderRequest Request = new(GraderTask.Grade, "Instructions", "Scenario", "Answer", "{}");

    private FakeTimeProvider clock = null!;

    private List<GraderCallRecord> calls = null!;

    [SetUp]
    public void Reset()
    {
        clock = new FakeTimeProvider();
        calls = [];
    }

    /// <summary>Moves the clock on in steps until the run ends, so its time limits and waits pass without real time.</summary>
    private async Task<GraderOutput?> RunAsync(params Func<CancellationToken, Task<GraderReply>>[] replies)
    {
        var grader = new Grader(new ScriptedClient(replies), clock, NullLogger<Grader>.Instance);
        var run = grader.RunAsync(
            Request,
            ["legally justified"],
            call =>
            {
                calls.Add(call);

                return Task.CompletedTask;
            },
            CancellationToken.None);

        while (!run.IsCompleted)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(1);
        }

        return await run;
    }

    private static Func<CancellationToken, Task<GraderReply>> Reply(
        string text,
        GraderStop stop = GraderStop.Completed) =>
        _ => Task.FromResult(new GraderReply(stop, text, Usage));

    private static async Task<GraderReply> NeverAnswer(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);

        throw new InvalidOperationException("Not reached.");
    }

    private static Func<CancellationToken, Task<GraderReply>> Failure(GraderCallOutcome outcome) =>
        outcome switch
        {
            GraderCallOutcome.InvalidOutput => Reply("""{"score":2.5}"""),
            GraderCallOutcome.BannedPhrase => Reply(ValidGrade.Replace("You read his hands.", "That was legally justified.")),
            GraderCallOutcome.TimedOut => NeverAnswer,
            GraderCallOutcome.RateLimited => Reply("", GraderStop.RateLimited),
            GraderCallOutcome.Unavailable => Reply("", GraderStop.Unavailable),
            GraderCallOutcome.Refused => Reply("", GraderStop.Refused),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
        };

    private sealed class ScriptedClient(IEnumerable<Func<CancellationToken, Task<GraderReply>>> replies) : IGraderClient
    {
        private readonly Queue<Func<CancellationToken, Task<GraderReply>>> remaining = new(replies);

        public string ModelId => "scripted";

        public Task<GraderReply> SendAsync(
            GraderRequest request,
            CancellationToken cancellationToken) =>
            remaining.Dequeue()(cancellationToken);
    }
}
