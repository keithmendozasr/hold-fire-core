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

    [Test]
    public async Task AValidReplyIsUsedWithoutARetry()
    {
        var output = await RunAsync(Reply(ValidGrade));

        Assert.That(output?.Score, Is.EqualTo(4));
        Assert.That(calls.Select(call => call.Outcome), Is.EqualTo(new[] { GraderCallOutcome.Valid }));
    }

    [Test]
    public async Task EachKindOfFailureIsRetried(
        [Values(
            GraderCallOutcome.InvalidOutput,
            GraderCallOutcome.BannedPhrase,
            GraderCallOutcome.TimedOut,
            GraderCallOutcome.RateLimited,
            GraderCallOutcome.Unavailable,
            GraderCallOutcome.Refused)] GraderCallOutcome failure)
    {
        var output = await RunAsync(Failure(failure), Reply(ValidGrade));

        Assert.That(output?.Score, Is.EqualTo(4));
        Assert.That(calls.Select(call => call.Outcome), Is.EqualTo(new[] { failure, GraderCallOutcome.Valid }));
    }

    [Test]
    public async Task AReplyCutShortIsRetriedEvenIfItsTextWouldParse()
    {
        await RunAsync(Reply(ValidGrade, GraderStop.Incomplete), Reply(ValidGrade));

        Assert.That(calls[0].Outcome, Is.EqualTo(GraderCallOutcome.InvalidOutput));
    }

    [Test]
    public async Task AnUnexpectedClientErrorIsRetriedAsAnOutage()
    {
        await RunAsync(_ => throw new InvalidOperationException("Boom."), Reply(ValidGrade));

        Assert.That(calls[0].Outcome, Is.EqualTo(GraderCallOutcome.Unavailable));
    }

    [Test]
    public async Task TwoRetriesInTotalAreAllowedWhateverTheMix()
    {
        var output = await RunAsync(
            Failure(GraderCallOutcome.TimedOut),
            Failure(GraderCallOutcome.BannedPhrase),
            Failure(GraderCallOutcome.Refused));

        Assert.That(output, Is.Null);
        Assert.That(
            calls.Select(call => call.Outcome),
            Is.EqualTo(new[] { GraderCallOutcome.TimedOut, GraderCallOutcome.BannedPhrase, GraderCallOutcome.Refused }));
    }

    [Test]
    public async Task AFailedCallsUsageIsReported()
    {
        await RunAsync(Failure(GraderCallOutcome.BannedPhrase), Reply(ValidGrade));

        Assert.That(calls.Select(call => call.Usage), Is.EqualTo(new[] { Usage, Usage }));
    }

    [Test]
    public async Task TheSlowestPossibleRunEndsBeforeItCountsAsInterrupted()
    {
        var start = clock.GetUtcNow();

        await RunAsync(NeverAnswer, NeverAnswer, NeverAnswer);

        Assert.That(calls[0].Duration, Is.GreaterThanOrEqualTo(Grader.CallTimeout));
        Assert.That(clock.GetUtcNow() - start, Is.LessThan(GradingRules.InterruptedAfter));
    }
}
