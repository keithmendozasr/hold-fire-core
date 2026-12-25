using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Grading;

/// <summary>
/// Carries out a grading run that was begun and saved, and stores what comes of it. Nothing here logs an exception
/// message, the request or the reply, since any of them can hold the trainee's text (ADR 0002).
/// </summary>
public sealed partial class GradingService(
    HoldFireDbContext database,
    Grader grader,
    IGraderClient client,
    TimeProvider timeProvider,
    ILogger<GradingService> logger)
{
    /// <summary>Does not save: the caller saves it with the change that led to the run, under the attempt's concurrency token.</summary>
    public static void Begin(
        HoldFireDbContext database,
        Attempt attempt,
        GradingTrigger trigger,
        DateTimeOffset now)
    {
        var run = new GradingRun
        {
            Id = Guid.CreateVersion7(now),
            AttemptId = attempt.Id,
            Trigger = trigger,
            StartedAt = now,
        };

        GradingRules.Begin(attempt, run);
        database.GradingRuns.Add(run);
    }

    /// <summary>
    /// Pass a request's own cancellation token here and a trainee who closes the page cancels their grade; pass
    /// <see cref="CancellationToken.None"/> instead. A failure to store the result is logged, not thrown: the attempt is
    /// still waiting, so the sweep picks it up.
    /// </summary>
    public async Task GradeAsync(
        Guid attemptId,
        Guid runId,
        CancellationToken cancellationToken)
    {
        try
        {
            await RunAsync(attemptId, runId, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                "Grading of attempt {AttemptId} stopped on an unexpected error: {ExceptionType}.",
                attemptId,
                exception.GetType().Name);
        }
        finally
        {
            database.ChangeTracker.Clear();
        }
    }

    private async Task RunAsync(
        Guid attemptId,
        Guid runId,
        CancellationToken cancellationToken)
    {
        // The caller's context still tracks the attempt as it was before the wait for the grader.
        database.ChangeTracker.Clear();

        var attempt = await database.Attempts
            .AsNoTracking()
            .Include(a => a.ScenarioVersion)
            .SingleAsync(a => a.Id == attemptId, cancellationToken);

        if (!GradingRules.IsCurrentRun(attempt, runId) || GradingRules.TaskFor(attempt) is not { } task)
        {
            return;
        }

        var prompt = await database.PromptVersions
            .AsNoTracking()
            .SingleOrDefaultAsync(version => version.Active, cancellationToken);

        if (prompt is null)
        {
            logger.LogError("Attempt {AttemptId} cannot be graded: no prompt version is active.", attemptId);
            await FinishAsync(attempt, runId, null, null, cancellationToken);

            return;
        }

        var bannedPhrases = await database.BannedPhrases
            .Select(banned => banned.Phrase)
            .ToListAsync(cancellationToken);
        var output = await grader.RunAsync(
            GraderPrompt.Build(task, prompt, attempt.ScenarioVersion, attempt),
            bannedPhrases,
            call => RecordAsync(attempt, runId, prompt.Id, call, cancellationToken),
            cancellationToken);

        await FinishAsync(attempt, runId, output, prompt.Id, cancellationToken);
    }

    private async Task RecordAsync(
        Attempt attempt,
        Guid runId,
        Guid promptVersionId,
        GraderCallRecord call,
        CancellationToken cancellationToken)
    {
        if (call.Outcome == GraderCallOutcome.Refused)
        {
            LogRefusal(attempt.Id, attempt.ScenarioVersionId, promptVersionId, client.ModelId);
        }
        else if (call.Outcome != GraderCallOutcome.Valid)
        {
            logger.LogWarning("A grader call for attempt {AttemptId} failed: {Outcome}.", attempt.Id, call.Outcome);
        }

        database.GraderCalls.Add(new GraderCall
        {
            Id = Guid.CreateVersion7(call.StartedAt),
            GradingRunId = runId,
            PromptVersionId = promptVersionId,
            ModelId = client.ModelId,
            Outcome = call.Outcome,
            StartedAt = call.StartedAt,
            DurationMs = (int)call.Duration.TotalMilliseconds,
            InputTokens = call.Usage.InputTokens,
            OutputTokens = call.Usage.OutputTokens,
            CacheReadTokens = call.Usage.CacheReadTokens,
            CacheWriteTokens = call.Usage.CacheWriteTokens,
        });

        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Checks the run again on stored state, because another run can have taken over during the wait.</summary>
    private async Task FinishAsync(
        Attempt graded,
        Guid runId,
        GraderOutput? output,
        Guid? promptVersionId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var superseded = false;

        database.ChangeTracker.Clear();

        var result = await AttemptStepRunner.RunAsync(
            database,
            database.Attempts.Where(a => a.Id == graded.Id),
            async (attempt, token) =>
            {
                superseded = !GradingRules.IsCurrentRun(attempt, runId);

                if (superseded)
                {
                    return null;
                }

                GradingRules.Finish(
                    attempt,
                    output,
                    graded.ScenarioVersion.CorrectDecision,
                    promptVersionId,
                    client.ModelId,
                    now);

                var run = await database.GradingRuns.SingleAsync(r => r.Id == runId, token);

                run.FinishedAt = now;
                run.Result = attempt.GradingStatus;

                return null;
            },
            cancellationToken);

        if (superseded)
        {
            logger.LogInformation("Attempt {AttemptId} was taken over by another grading run; this run's result is dropped.", graded.Id);
        }
        else if (result.Refusal is not null)
        {
            logger.LogWarning("The grade of attempt {AttemptId} could not be stored; the sweep will try again.", graded.Id);
        }
    }

    /// <summary>The host's monitoring alerts the admins on this event ID (PRD 0005 10.6), so do not change it.</summary>
    [LoggerMessage(
        EventId = 5001,
        EventName = "GraderRefused",
        Level = LogLevel.Warning,
        Message = "The model refused to grade attempt {AttemptId} (scenario version {ScenarioVersionId}, prompt version {PromptVersionId}, model {ModelId}).")]
    private partial void LogRefusal(
        Guid attemptId,
        Guid scenarioVersionId,
        Guid promptVersionId,
        string modelId);
}
