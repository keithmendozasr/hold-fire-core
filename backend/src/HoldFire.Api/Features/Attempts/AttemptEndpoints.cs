using HoldFire.Api.Data;
using HoldFire.Api.Data.Configurations;
using HoldFire.Api.Features.Grading;
using HoldFire.Api.Features.Library;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HoldFire.Api.Features.Attempts;

public sealed record StartedAttempt(
    Guid Id,
    AttemptState State,
    string ContextText);

public sealed record ReadyResponse(
    string ImageUrl,
    int DisplayTimeMs);

public sealed record CallRequest(Decision? Decision);

public sealed record ReasoningRequest(string? Reasoning);

public sealed record NoDecisionRequest(
    NoDecisionReason? Reason,
    string? OtherText);

/// <summary>An attempt as the trainee sees it. Reasoning and Other text are never sent back.</summary>
public sealed record AttemptView(
    Guid Id,
    AttemptKind Kind,
    AttemptState State,
    int DisplayTimeMs,
    Decision? Decision,
    NoDecisionReason? NoDecisionReason)
{
    public static AttemptView From(Attempt attempt) =>
        new(
            attempt.Id,
            attempt.Kind,
            attempt.State,
            attempt.DisplayTimeMs,
            attempt.Decision,
            attempt.NoDecisionReason);
}

/// <summary>
/// An attempt is visible only to its account on the session that started it; anyone else gets 404. Problem details
/// name the refusal and the attempt's state but never echo the trainee's text.
/// </summary>
public static class AttemptEndpoints
{
    private const int MaxEvaluateTries = 3;

    public static IEndpointRouteBuilder MapAttemptEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapPost("/schedulings/{schedulingId:guid}/attempts", StartAsync)
            .RequireAuthorization(AccessPolicies.Trainee);

        var attempts = endpoints
            .MapGroup("/attempts/{id:guid}")
            .RequireAuthorization(AccessPolicies.Trainee);

        attempts.MapGet("", GetAsync);
        attempts.MapPost("/ready", ReadyAsync);
        attempts.MapPost("/rendered", RenderedAsync);
        attempts.MapPost("/call", CallAsync);
        attempts.MapPost("/reasoning", SubmitReasoningAsync);
        attempts.MapPost("/no-decision", SubmitNoDecisionAsync);
        attempts.MapPost("/activity", ActivityAsync);
        attempts.MapPost("/left", LeftAsync);

        return endpoints;
    }

    /// <summary>
    /// A scheduling not in the trainee's library is not found, and one the library does not let them start yet is
    /// refused. The library, not the client, decides whether the start is scheduled or a replay.
    /// </summary>
    private static async Task<Results<Created<StartedAttempt>, NotFound, UnauthorizedHttpResult, ProblemHttpResult>> StartAsync(
        Guid schedulingId,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var accountId = httpContext.User.GetAccountId()!.Value;
        var acknowledged = await database.Accounts
            .Where(account => account.Id == accountId)
            .Select(account => account.DisclaimerAcknowledgedAt != null)
            .SingleAsync(cancellationToken);

        if (!acknowledged)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "The training-aid disclaimer must be acknowledged before the first scenario.",
                extensions: new Dictionary<string, object?> { ["code"] = "DisclaimerNotAcknowledged" });
        }

        var now = timeProvider.GetUtcNow();
        var running = await EvaluateRunningAsync(database, accountId, schedulingId, now, cancellationToken);

        if (running is null)
        {
            return Refused(AttemptRefusal.ConcurrentUpdate, null);
        }

        if (running.Any(earlier => !AttemptRules.IsTerminal(earlier.State)))
        {
            return AlreadyRunning();
        }

        var library = await LibraryLoader.LoadAsync(database, accountId, now, cancellationToken);
        var listed = library.Scenarios.Any(scenario => scenario.Schedulings.Any(s => s.SchedulingId == schedulingId));

        if (!listed)
        {
            return TypedResults.NotFound();
        }

        if (library.KindToStart(schedulingId) is not { } kind)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Replays open once the current scenario is done.",
                extensions: new Dictionary<string, object?> { ["code"] = "CurrentCycleNotDone" });
        }

        var version = await database.Schedulings
            .Where(scheduling => scheduling.Id == schedulingId)
            .SelectMany(scheduling => scheduling.Scenario.Versions)
            .OrderByDescending(scenarioVersion => scenarioVersion.Number)
            .FirstOrDefaultAsync(cancellationToken);

        if (version is null)
        {
            return TypedResults.NotFound();
        }

        var sessionId = httpContext.User.GetSessionId();

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        if (!await database.TryHoldSessionAsync(sessionId, cancellationToken))
        {
            return TypedResults.Unauthorized();
        }

        var attempt = new Attempt
        {
            Id = Guid.CreateVersion7(now),
            AccountId = accountId,
            SessionId = sessionId,
            SchedulingId = schedulingId,
            ScenarioVersionId = version.Id,
            Kind = kind,
            State = AttemptState.Reading,
            DisplayTimeMs = version.DisplayTimeMs,
            StartedAt = now,
            LastActivityAt = now,
        };

        database.Attempts.Add(attempt);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: AttemptConfiguration.RunningAttemptIndex,
            })
        {
            return AlreadyRunning();
        }

        return TypedResults.Created(
            $"/attempts/{attempt.Id}",
            new StartedAttempt(attempt.Id, attempt.State, version.ContextText));
    }

    /// <summary>
    /// Saves what bringing the earlier attempts up to date changed before the new attempt is inserted: the insert would
    /// otherwise race the update that frees the one-running-attempt index. Returns null when the saves keep losing a race.
    /// </summary>
    private static async Task<List<Attempt>?> EvaluateRunningAsync(
        HoldFireDbContext database,
        Guid accountId,
        Guid schedulingId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        for (var tries = 1; tries <= MaxEvaluateTries; tries++)
        {
            var running = await database.Attempts
                .Where(earlier => earlier.AccountId == accountId &&
                    earlier.SchedulingId == schedulingId &&
                    !AttemptRules.TerminalStates.Contains(earlier.State))
                .ToListAsync(cancellationToken);

            foreach (var earlier in running)
            {
                AttemptRules.Evaluate(earlier, now);
            }

            try
            {
                await database.SaveChangesAsync(cancellationToken);

                return running;
            }
            catch (DbUpdateConcurrencyException)
            {
                database.ChangeTracker.Clear();
            }
        }

        return null;
    }

    /// <summary>Reading an attempt is not activity, so it cannot keep an idle attempt alive.</summary>
    private static Task<Results<Ok<AttemptView>, NotFound, ProblemHttpResult>> GetAsync(
        Guid id,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        RunAsync(
            id,
            database,
            httpContext,
            attempt =>
            {
                AttemptRules.Evaluate(attempt, timeProvider.GetUtcNow());

                return null;
            },
            cancellationToken);

    private static async Task<Results<Ok<ReadyResponse>, NotFound, ProblemHttpResult>> ReadyAsync(
        Guid id,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var token = "";
        var result = await AttemptStepRunner.RunOwnedAsync(
            database,
            httpContext.User,
            id,
            attempt =>
            {
                var refusal = AttemptRules.Ready(attempt, now);

                if (refusal is null)
                {
                    (token, var hash) = SecretTokens.Create();
                    database.ImageGrants.Add(new ImageGrant { AttemptId = attempt.Id, TokenHash = hash, IssuedAt = now });
                }

                return refusal;
            },
            cancellationToken);

        return result switch
        {
            { Attempt: null } => TypedResults.NotFound(),
            { Refusal: { } refusal } => Refused(refusal, result.Attempt),
            _ => TypedResults.Ok(new ReadyResponse(
                AttemptImageEndpoints.ImageUrl(id, token),
                result.Attempt.DisplayTimeMs)),
        };
    }

    private static Task<Results<Ok<AttemptView>, NotFound, ProblemHttpResult>> RenderedAsync(
        Guid id,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        return RunAsync(
            id,
            database,
            httpContext,
            attempt => AttemptRules.ImageRendered(attempt, now),
            cancellationToken);
    }

    private static async Task<Results<Ok<AttemptView>, NotFound, ProblemHttpResult>> CallAsync(
        Guid id,
        CallRequest request,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (request.Decision is not { } decision)
        {
            return MissingField("decision");
        }

        var now = timeProvider.GetUtcNow();

        return await RunAsync(
            id,
            database,
            httpContext,
            attempt => AttemptRules.Call(attempt, decision, now),
            cancellationToken);
    }

    private static Task<Results<Ok<AttemptView>, NotFound, ProblemHttpResult>> SubmitReasoningAsync(
        Guid id,
        ReasoningRequest request,
        HoldFireDbContext database,
        GradingService grading,
        TimeProvider timeProvider,
        HttpContext httpContext)
    {
        var now = timeProvider.GetUtcNow();

        return SubmitAsync(
            id,
            database,
            grading,
            httpContext,
            attempt => AttemptRules.SubmitReasoning(attempt, request.Reasoning, now),
            now);
    }

    private static async Task<Results<Ok<AttemptView>, NotFound, ProblemHttpResult>> SubmitNoDecisionAsync(
        Guid id,
        NoDecisionRequest request,
        HoldFireDbContext database,
        GradingService grading,
        TimeProvider timeProvider,
        HttpContext httpContext)
    {
        if (request.Reason is not { } reason)
        {
            return MissingField("reason");
        }

        var now = timeProvider.GetUtcNow();

        return await SubmitAsync(
            id,
            database,
            grading,
            httpContext,
            attempt => AttemptRules.SubmitNoDecision(attempt, reason, request.OtherText, now),
            now);
    }

    /// <summary>
    /// Stores the submission together with its grading run, then answers once grading has ended (ADR 0004). It takes no
    /// cancellation token on purpose: a trainee who closes the page still gets their grade.
    /// </summary>
    private static async Task<Results<Ok<AttemptView>, NotFound, ProblemHttpResult>> SubmitAsync(
        Guid id,
        HoldFireDbContext database,
        GradingService grading,
        HttpContext httpContext,
        Func<Attempt, AttemptRefusal?> submit,
        DateTimeOffset now)
    {
        var result = await AttemptStepRunner.RunOwnedAsync(
            database,
            httpContext.User,
            id,
            attempt =>
            {
                var refusal = submit(attempt);

                if (refusal is null && attempt.GradingStatus == GradingStatus.Pending)
                {
                    GradingService.Begin(database, attempt, GradingTrigger.Submit, now);
                }

                return refusal;
            },
            CancellationToken.None);

        if (result is { Refusal: null, Attempt: { GradingStatus: GradingStatus.Pending, GradingRunId: { } runId } })
        {
            await grading.GradeAsync(id, runId, CancellationToken.None);
        }

        return ToResult(result);
    }

    private static Task<Results<Ok<AttemptView>, NotFound, ProblemHttpResult>> ActivityAsync(
        Guid id,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        return RunAsync(
            id,
            database,
            httpContext,
            attempt => AttemptRules.Activity(attempt, now),
            cancellationToken);
    }

    /// <summary>
    /// Takes no body, so the browser can send it with <c>navigator.sendBeacon</c> as the page goes away (PRD 0004 6.1).
    /// </summary>
    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> LeftAsync(
        Guid id,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var result = await AttemptStepRunner.RunOwnedAsync(
            database,
            httpContext.User,
            id,
            attempt => AttemptRules.Leave(attempt, now),
            cancellationToken);

        return result switch
        {
            { Attempt: null } => TypedResults.NotFound(),
            { Refusal: { } refusal } => Refused(refusal, result.Attempt),
            _ => TypedResults.NoContent(),
        };
    }

    private static async Task<Results<Ok<AttemptView>, NotFound, ProblemHttpResult>> RunAsync(
        Guid id,
        HoldFireDbContext database,
        HttpContext httpContext,
        Func<Attempt, AttemptRefusal?> step,
        CancellationToken cancellationToken) =>
        ToResult(await AttemptStepRunner.RunOwnedAsync(database, httpContext.User, id, step, cancellationToken));

    private static Results<Ok<AttemptView>, NotFound, ProblemHttpResult> ToResult(AttemptStepResult result) =>
        result switch
        {
            { Attempt: null } => TypedResults.NotFound(),
            { Refusal: { } refusal } => Refused(refusal, result.Attempt),
            _ => TypedResults.Ok(AttemptView.From(result.Attempt)),
        };

    private static ProblemHttpResult Refused(
        AttemptRefusal refusal,
        Attempt? attempt)
    {
        var (status, title) = refusal switch
        {
            AttemptRefusal.AttemptEnded => (StatusCodes.Status409Conflict, "The attempt has ended."),
            AttemptRefusal.ConcurrentUpdate => (StatusCodes.Status409Conflict, "The attempt changed while this request ran. Try again."),
            AttemptRefusal.OutOfOrder => (StatusCodes.Status409Conflict, "That step does not come next in this attempt."),
            AttemptRefusal.ImageNotHidden => (StatusCodes.Status409Conflict, "The image is still shown."),
            AttemptRefusal.CallWindowClosed => (StatusCodes.Status409Conflict, "The time to make a call has run out."),
            AttemptRefusal.ReasoningTooShort => (StatusCodes.Status400BadRequest, "The reasoning is too short."),
            AttemptRefusal.ReasoningTooLong => (StatusCodes.Status400BadRequest, "The reasoning is too long."),
            AttemptRefusal.OtherTextMissing => (StatusCodes.Status400BadRequest, "Say why when picking Other."),
            AttemptRefusal.OtherTextTooLong => (StatusCodes.Status400BadRequest, "The Other text is too long."),
            AttemptRefusal.OtherTextNotAllowed => (StatusCodes.Status400BadRequest, "Text is taken only with Other."),
            AttemptRefusal.InvalidText => (StatusCodes.Status400BadRequest, "The text has characters that are not allowed."),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null),
        };

        return TypedResults.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?>
            {
                ["code"] = refusal.ToString(),
                ["state"] = attempt?.State.ToString(),
            });
    }

    private static ProblemHttpResult AlreadyRunning() =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "An attempt at this scenario is already running.",
            extensions: new Dictionary<string, object?> { ["code"] = "AttemptAlreadyRunning" });

    private static ProblemHttpResult MissingField(string field) =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: $"The {field} is required.",
            extensions: new Dictionary<string, object?> { ["code"] = "MissingField", ["field"] = field });
}
