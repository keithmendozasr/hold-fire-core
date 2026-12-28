using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.Email;
using HoldFire.Api.Infrastructure.Problems;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Accounts;

/// <summary>Null when no deletion is requested.</summary>
public sealed record DeletionRequestView(DateTimeOffset? RequestedAt);

/// <summary>A trainee asks for their account to be deleted, or changes their mind (PRD 0002 14.1, 14.6). An admin account is deleted only by a super-admin.</summary>
public static class DeletionRequestEndpoints
{
    public static IEndpointRouteBuilder MapDeletionRequestEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/me/deletion-request")
            .RequireAuthorization(AccessPolicies.TraineeAccount);

        group.MapGet("", GetAsync);
        group.MapPost("", RequestAsync);
        group.MapDelete("", WithdrawAsync);

        return endpoints;
    }

    private static async Task<Ok<DeletionRequestView>> GetAsync(
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var accountId = httpContext.GetCurrentSession().AccountId;
        var requestedAt = await database.Accounts
            .Where(account => account.Id == accountId)
            .Select(account => account.DeletionRequestedAt)
            .SingleAsync(cancellationToken);

        return TypedResults.Ok(new DeletionRequestView(requestedAt));
    }

    private static async Task<Results<Ok<DeletionRequestView>, ProblemHttpResult>> RequestAsync(
        HoldFireDbContext database,
        AccountEmails emails,
        Mailer mailer,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var account = await database.LockAccountAsync(httpContext.GetCurrentSession().AccountId, cancellationToken);

        if (account is null || !AccountRules.CanRequestDeletion(account))
        {
            return NothingToChange("The deletion was already requested.");
        }

        account.DeletionRequestedAt = timeProvider.GetUtcNow();
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // The request is saved, so the email goes out even if the trainee has closed the page.
        await mailer.TrySendAsync(emails.DeletionRequested(account.Email!), CancellationToken.None);

        return TypedResults.Ok(new DeletionRequestView(account.DeletionRequestedAt));
    }

    private static async Task<Results<Ok<DeletionRequestView>, ProblemHttpResult>> WithdrawAsync(
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var account = await database.LockAccountAsync(httpContext.GetCurrentSession().AccountId, cancellationToken);

        if (account is null || !AccountRules.CanWithdrawDeletion(account))
        {
            return NothingToChange("No deletion is requested.");
        }

        account.DeletionRequestedAt = null;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return TypedResults.Ok(new DeletionRequestView(null));
    }

    private static ProblemHttpResult NothingToChange(string title) =>
        CodedProblem.Create(StatusCodes.Status409Conflict, nameof(AccountRefusal.NothingToChange), title);
}
