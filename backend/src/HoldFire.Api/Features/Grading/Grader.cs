namespace HoldFire.Api.Features.Grading;

public sealed record GraderCallRecord(
    GraderCallOutcome Outcome,
    GraderUsage Usage,
    DateTimeOffset StartedAt,
    TimeSpan Duration);

/// <summary>One grading run: a grader call and its automatic retries (PRD 0005 10.1). Knows nothing of attempts or storage.</summary>
public sealed class Grader(
    IGraderClient client,
    TimeProvider timeProvider,
    ILogger<Grader> logger)
{
    public const int MaxCalls = 3;

    public static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Reports each call as it ends, so its usage is stored even if a later one is interrupted. Returns null when every
    /// call failed.
    /// </summary>
    public async Task<GraderOutput?> RunAsync(
        GraderRequest request,
        IReadOnlyCollection<string> bannedPhrases,
        Func<GraderCallRecord, Task> onCallEnded,
        CancellationToken cancellationToken)
    {
        for (var call = 1; call <= MaxCalls; call++)
        {
            var startedAt = timeProvider.GetUtcNow();
            var (outcome, output, usage) = await CallAsync(request, bannedPhrases, cancellationToken);

            await onCallEnded(new GraderCallRecord(outcome, usage, startedAt, timeProvider.GetUtcNow() - startedAt));

            if (outcome == GraderCallOutcome.Valid)
            {
                return output;
            }

            if (call < MaxCalls && outcome is (GraderCallOutcome.RateLimited or GraderCallOutcome.Unavailable))
            {
                await Task.Delay(TimeSpan.FromSeconds(call), timeProvider, cancellationToken);
            }
        }

        return null;
    }

    private async Task<(GraderCallOutcome Outcome, GraderOutput? Output, GraderUsage Usage)> CallAsync(
        GraderRequest request,
        IReadOnlyCollection<string> bannedPhrases,
        CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(CallTimeout, timeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);

        GraderReply reply;

        try
        {
            reply = await client.SendAsync(request, either.Token);
        }
        catch (Exception) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return (GraderCallOutcome.TimedOut, null, GraderUsage.None);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError("The grader client failed unexpectedly: {ExceptionType}.", exception.GetType().Name);

            return (GraderCallOutcome.Unavailable, null, GraderUsage.None);
        }

        var (outcome, output) = Check(request.Task, reply, bannedPhrases);

        return (outcome, output, reply.Usage);
    }

    private static (GraderCallOutcome Outcome, GraderOutput? Output) Check(
        GraderTask task,
        GraderReply reply,
        IReadOnlyCollection<string> bannedPhrases)
    {
        switch (reply.Stop)
        {
            case GraderStop.Refused:
                return (GraderCallOutcome.Refused, null);

            case GraderStop.RateLimited:
                return (GraderCallOutcome.RateLimited, null);

            case GraderStop.Unavailable:
                return (GraderCallOutcome.Unavailable, null);

            case GraderStop.Incomplete:
                return (GraderCallOutcome.InvalidOutput, null);
        }

        if (GraderOutputParser.Parse(task, reply.Text) is not { } output)
        {
            return (GraderCallOutcome.InvalidOutput, null);
        }

        return BannedPhraseCheck.ContainsAny(output, bannedPhrases)
            ? (GraderCallOutcome.BannedPhrase, null)
            : (GraderCallOutcome.Valid, output);
    }
}
