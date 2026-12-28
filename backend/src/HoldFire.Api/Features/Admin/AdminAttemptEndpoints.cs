using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Audit;
using HoldFire.Api.Features.Grading;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.Problems;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Admin;

/// <summary>Nothing here is text the trainee wrote or text about it, so it needs no permission (PRD 0002 17.5).</summary>
public sealed record AdminAttemptView(
    Guid Id,
    string ScenarioTitle,
    AttemptKind Kind,
    AttemptState State,
    DateTimeOffset StartedAt,
    Decision? Decision,
    NoDecisionReason? NoDecisionReason,
    GradingStatus? GradingStatus,
    int? Score);

public sealed record ReadReasoningRequest(string? Reason);

public sealed record AttemptTextView(
    string? Reasoning,
    string? NoDecisionOtherText,
    string? Feedback,
    IReadOnlyList<string> Questions,
    IReadOnlyList<string> PointsCovered,
    IReadOnlyList<string> PointsMissed);

public static class AdminAttemptEndpoints
{
    public static RouteGroupBuilder MapAttempts(this RouteGroupBuilder admin)
    {
        admin.MapGet("/accounts/{id:guid}/attempts", ListAsync);

        admin
            .MapPost("/attempts/{id:guid}/reasoning", ReadReasoningAsync)
            .RequireAuthorization(AccessPolicies.ReasoningReader);

        return admin;
    }

    private static async Task<Ok<Page<AdminAttemptView>>> ListAsync(
        Guid id,
        int? page,
        HoldFireDbContext database,
        CancellationToken cancellationToken)
    {
        var attempts = database.Attempts
            .Where(attempt => attempt.AccountId == id)
            .OrderByDescending(attempt => attempt.StartedAt)
            .ThenBy(attempt => attempt.Id)
            .Select(attempt => new AdminAttemptView(
                attempt.Id,
                attempt.ScenarioVersion.Scenario.Title,
                attempt.Kind,
                attempt.State,
                attempt.StartedAt,
                attempt.Decision,
                attempt.NoDecisionReason,
                attempt.GradingStatus,
                attempt.Score));

        return TypedResults.Ok(await attempts.ToPageAsync(page, cancellationToken));
    }

    /// <summary>A POST, since every read is recorded with its reason, and the reason stays out of access logs. The entry is saved before the text leaves the server.</summary>
    private static async Task<Results<Ok<AttemptTextView>, NotFound, ProblemHttpResult>> ReadReasoningAsync(
        Guid id,
        ReadReasoningRequest request,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var attempt = await database.Attempts
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (attempt is null)
        {
            return TypedResults.NotFound();
        }

        var trainee = await database.Accounts
            .AsNoTracking()
            .SingleAsync(account => account.Id == attempt.AccountId, cancellationToken);

        if (ReadingReason.Check(request.Reason, trainee) is { } refusal)
        {
            return Refused(refusal);
        }

        AuditLog.RecordReasoningRead(
            database,
            httpContext.GetCurrentSession().AccountId,
            attempt.Id,
            request.Reason!.Trim(),
            timeProvider.GetUtcNow());

        await database.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(new AttemptTextView(
            attempt.Reasoning,
            attempt.NoDecisionOtherText,
            attempt.Feedback,
            attempt.Questions ?? [],
            attempt.PointsCovered ?? [],
            attempt.PointsMissed ?? []));
    }

    private static ProblemHttpResult Refused(ReadingReasonRefusal refusal) =>
        CodedProblem.Create(
            StatusCodes.Status400BadRequest,
            refusal.ToString(),
            refusal switch
            {
                ReadingReasonRefusal.ReasonMissing => "Give a reason for reading this.",
                ReadingReasonRefusal.ReasonTooLong => "The reason is too long.",
                ReadingReasonRefusal.ReasonNamesTrainee => "Leave the trainee's name and email address out of the reason.",
                _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null),
            });
}
