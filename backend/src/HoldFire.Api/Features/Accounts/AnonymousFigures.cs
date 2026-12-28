using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Accounts;

public static class AnonymousFigures
{
    /// <summary>
    /// Copies what reports need from the account's finished attempts. The caller has ended its sessions, saves, and
    /// deletes the account in the same transaction. The attempts are locked, so a grade being stored meanwhile is
    /// either copied or lost with the account.
    /// </summary>
    public static async Task KeepAsync(
        HoldFireDbContext database,
        Guid accountId,
        CancellationToken cancellationToken)
    {
        var attempts = await database.Attempts
            .FromSql($"SELECT *, xmin FROM attempts WHERE account_id = {accountId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var usage = await database.GradingRuns
            .Where(run => database.Attempts.Any(attempt => attempt.Id == run.AttemptId && attempt.AccountId == accountId))
            .SelectMany(run => run.Calls, (run, call) => new { run.AttemptId, Call = call })
            .GroupBy(row => row.AttemptId)
            .Select(calls => new Usage(
                calls.Key,
                calls.Count(),
                calls.Sum(row => row.Call.InputTokens),
                calls.Sum(row => row.Call.OutputTokens),
                calls.Sum(row => row.Call.CacheReadTokens),
                calls.Sum(row => row.Call.CacheWriteTokens)))
            .ToDictionaryAsync(row => row.AttemptId, cancellationToken);
        var personId = Guid.NewGuid();

        database.DeletedUserAttempts.AddRange(attempts
            .Where(attempt => AttemptRules.IsTerminal(attempt.State))
            .Select(attempt => ToFigures(attempt, usage.GetValueOrDefault(attempt.Id), personId)));
    }

    private static DeletedUserAttempt ToFigures(
        Attempt attempt,
        Usage? usage,
        Guid personId) =>
        new()
        {
            Id = Guid.NewGuid(),
            PersonId = personId,
            ScenarioVersionId = attempt.ScenarioVersionId,
            SchedulingId = attempt.SchedulingId,
            Kind = attempt.Kind,
            State = attempt.State,
            ReachedReady = attempt.ReadyAt is not null,
            Decision = attempt.Decision,
            NoDecisionReason = attempt.NoDecisionReason,
            NoDecisionRecordedBySystem = attempt.NoDecisionRecordedBySystem,
            Score = attempt.Score,

            // The text to grade goes with the account, so a grade still waited for never comes.
            GradingStatus = attempt.GradingStatus == GradingStatus.Pending ? GradingStatus.NotGraded : attempt.GradingStatus,
            GradingTimeMs = attempt.GradingTimeMs,
            PromptVersionId = attempt.PromptVersionId,
            GraderModelId = attempt.GraderModelId,
            GraderCalls = usage?.Calls ?? 0,
            InputTokens = usage?.InputTokens ?? 0,
            OutputTokens = usage?.OutputTokens ?? 0,
            CacheReadTokens = usage?.CacheReadTokens ?? 0,
            CacheWriteTokens = usage?.CacheWriteTokens ?? 0,
            StartedInHour = RoundDownToHour(attempt.StartedAt),
        };

    private static DateTimeOffset RoundDownToHour(DateTimeOffset time) => time.AddTicks(-(time.Ticks % TimeSpan.TicksPerHour));

    private sealed record Usage(
        Guid AttemptId,
        int Calls,
        long InputTokens,
        long OutputTokens,
        long CacheReadTokens,
        long CacheWriteTokens);
}
