using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.Problems;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Admin;

public sealed record AdminAccountView(
    Guid Id,
    string? Email,
    string? Name,
    AccountRole Role,
    AccountStatus Status,
    bool IsSetUp,
    bool CanReadReasoning,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DeletionRequestedAt,
    int AttemptCount);

public sealed record SearchAccountsRequest(
    string? Search,
    int? Page);

public sealed record CreateAccountRequest(
    string? Email,
    AccountRole? Role);

public sealed record ChangeRoleRequest(AccountRole? Role);

public sealed record ReasoningPermissionRequest(bool? Granted);

/// <inheritdoc cref="AccountChange"/>
public sealed record AccountChangeView(
    AdminAccountView Account,
    bool? EmailSent);

/// <inheritdoc cref="AccountChange"/>
public sealed record AccountDeletedView(bool? EmailSent);

/// <summary>User management (PRD 0002 14.2, 14.3, 15.4, 17.1, 17.2). What may be done to whom is in <see cref="AccountRules"/>.</summary>
public static class AdminAccountEndpoints
{
    public static RouteGroupBuilder MapAccounts(this RouteGroupBuilder admin)
    {
        var accounts = admin.MapGroup("/accounts");
        var account = accounts.MapGroup("/{id:guid}");

        admin.MapGet("/deletion-requests", ListDeletionRequestsAsync);
        accounts.MapPost("/search", SearchAsync);
        accounts.MapPost("", CreateAsync);
        account.MapGet("", GetAsync);
        account.MapDelete("", DeleteAsync);
        account.MapPost("/invitation", ResendInvitationAsync);
        account.MapPost("/disable", DisableAsync);
        account.MapPost("/enable", EnableAsync);

        account
            .MapPost("/passkey-setup", IssuePasskeySetupLinkAsync)
            .RequireAuthorization(AccessPolicies.SuperAdmin);

        account
            .MapPost("/role", ChangeRoleAsync)
            .RequireAuthorization(AccessPolicies.SuperAdmin);

        account
            .MapPost("/reasoning-permission", SetReasoningPermissionAsync)
            .RequireAuthorization(AccessPolicies.SuperAdmin);

        return admin;
    }

    /// <summary>A POST, so that names and email addresses stay out of access logs, which outlive a deleted account.</summary>
    private static async Task<Ok<Page<AdminAccountView>>> SearchAsync(
        SearchAccountsRequest request,
        HoldFireDbContext database,
        CancellationToken cancellationToken)
    {
        var accounts = database.Accounts.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = $"%{EscapeLike(request.Search.Trim())}%";

            accounts = accounts.Where(account => EF.Functions.ILike(account.Email!, pattern, @"\") ||
                EF.Functions.ILike(account.Name!, pattern, @"\"));
        }

        var sorted = accounts
            .OrderBy(account => account.Email)
            .ThenBy(account => account.Id);

        return TypedResults.Ok(await ToViews(sorted, database).ToPageAsync(request.Page, cancellationToken));
    }

    /// <summary>The longest wait first, since each has 10 business days (14.4).</summary>
    private static async Task<Ok<Page<AdminAccountView>>> ListDeletionRequestsAsync(
        int? page,
        HoldFireDbContext database,
        CancellationToken cancellationToken)
    {
        var sorted = database.Accounts
            .Where(account => account.DeletionRequestedAt != null)
            .OrderBy(account => account.DeletionRequestedAt)
            .ThenBy(account => account.Id);

        return TypedResults.Ok(await ToViews(sorted, database).ToPageAsync(page, cancellationToken));
    }

    private static async Task<Results<Ok<AdminAccountView>, NotFound>> GetAsync(
        Guid id,
        HoldFireDbContext database,
        CancellationToken cancellationToken) =>
        await FindAsync(id, database, cancellationToken) is { } account
            ? TypedResults.Ok(account)
            : TypedResults.NotFound();

    private static async Task<Results<Ok<AccountChangeView>, NotFound, ProblemHttpResult>> CreateAsync(
        CreateAccountRequest request,
        AccountAdministration administration,
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        request.Role is { } role
            ? await AnswerAsync(
                administration.CreateAsync(ActorOf(httpContext), request.Email, role, cancellationToken),
                database,
                cancellationToken)
            : MissingField("role");

    private static Task<Results<Ok<AccountChangeView>, NotFound, ProblemHttpResult>> ResendInvitationAsync(
        Guid id,
        AccountAdministration administration,
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        AnswerAsync(
            administration.ResendInvitationAsync(ActorOf(httpContext), id, cancellationToken),
            database,
            cancellationToken);

    private static Task<Results<Ok<AccountChangeView>, NotFound, ProblemHttpResult>> IssuePasskeySetupLinkAsync(
        Guid id,
        AccountAdministration administration,
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        AnswerAsync(
            administration.IssuePasskeySetupLinkAsync(ActorOf(httpContext), id, cancellationToken),
            database,
            cancellationToken);

    private static Task<Results<Ok<AccountChangeView>, NotFound, ProblemHttpResult>> DisableAsync(
        Guid id,
        AccountAdministration administration,
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        AnswerAsync(
            administration.DisableAsync(ActorOf(httpContext), id, cancellationToken),
            database,
            cancellationToken);

    private static Task<Results<Ok<AccountChangeView>, NotFound, ProblemHttpResult>> EnableAsync(
        Guid id,
        AccountAdministration administration,
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        AnswerAsync(
            administration.EnableAsync(ActorOf(httpContext), id, cancellationToken),
            database,
            cancellationToken);

    private static async Task<Results<Ok<AccountChangeView>, NotFound, ProblemHttpResult>> ChangeRoleAsync(
        Guid id,
        ChangeRoleRequest request,
        AccountAdministration administration,
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        request.Role is { } role
            ? await AnswerAsync(
                administration.ChangeRoleAsync(ActorOf(httpContext), id, role, cancellationToken),
                database,
                cancellationToken)
            : MissingField("role");

    private static async Task<Results<Ok<AccountChangeView>, NotFound, ProblemHttpResult>> SetReasoningPermissionAsync(
        Guid id,
        ReasoningPermissionRequest request,
        AccountAdministration administration,
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        request.Granted is { } granted
            ? await AnswerAsync(
                administration.SetReasoningPermissionAsync(ActorOf(httpContext), id, granted, cancellationToken),
                database,
                cancellationToken)
            : MissingField("granted");

    private static async Task<Results<Ok<AccountDeletedView>, NotFound, ProblemHttpResult>> DeleteAsync(
        Guid id,
        AccountAdministration administration,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var change = await administration.DeleteAsync(ActorOf(httpContext), id, cancellationToken);

        return change.Refusal switch
        {
            null => TypedResults.Ok(new AccountDeletedView(change.EmailSent)),
            AccountRefusal.NotFound => TypedResults.NotFound(),
            { } refusal => Refused(refusal),
        };
    }

    private static async Task<Results<Ok<AccountChangeView>, NotFound, ProblemHttpResult>> AnswerAsync(
        Task<AccountChange> changing,
        HoldFireDbContext database,
        CancellationToken cancellationToken)
    {
        var change = await changing;

        if (change.Refusal is { } refusal)
        {
            return refusal == AccountRefusal.NotFound ? TypedResults.NotFound() : Refused(refusal);
        }

        return await FindAsync(change.AccountId, database, cancellationToken) is { } account
            ? TypedResults.Ok(new AccountChangeView(account, change.EmailSent))
            : TypedResults.NotFound();
    }

    private static ProblemHttpResult Refused(AccountRefusal refusal)
    {
        var (status, title) = refusal switch
        {
            AccountRefusal.NotAllowed => (StatusCodes.Status403Forbidden, "Only a super-admin can change an admin account."),
            AccountRefusal.OwnAccount => (StatusCodes.Status403Forbidden, "You cannot change your own account."),
            AccountRefusal.LastSuperAdmin => (StatusCodes.Status409Conflict, "The last active super-admin must keep the role and stay active."),
            AccountRefusal.EmailNotValid => (StatusCodes.Status400BadRequest, "That is not an email address."),
            AccountRefusal.EmailInUse => (StatusCodes.Status409Conflict, "An account already has that email address."),
            AccountRefusal.AdminAddressRequired => (StatusCodes.Status400BadRequest, $"An admin account needs an {EmailAddresses.AdminDomain} email address."),
            AccountRefusal.NothingToChange => (StatusCodes.Status409Conflict, "The account is already like that."),
            AccountRefusal.AccountDisabled => (StatusCodes.Status409Conflict, "The account is disabled."),
            AccountRefusal.AlreadySetUp => (StatusCodes.Status409Conflict, "The user has already set up the account."),
            AccountRefusal.NotSetUp => (StatusCodes.Status409Conflict, "The user has not set up the account. Send the invitation again instead."),
            AccountRefusal.NotAnAdmin => (StatusCodes.Status409Conflict, "The account's role does not allow this."),
            AccountRefusal.TooManyLinks => (StatusCodes.Status429TooManyRequests, "The account was sent several links in the last hour. Try again later."),
            AccountRefusal.DeletionNotRequested => (StatusCodes.Status409Conflict, "The user has not asked for deletion, or has withdrawn it."),
            AccountRefusal.DeletionPending => (StatusCodes.Status409Conflict, "The user has asked for deletion. Settle that first."),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null),
        };

        return CodedProblem.Create(status, refusal.ToString(), title);
    }

    private static Guid ActorOf(HttpContext httpContext) => httpContext.GetCurrentSession().SessionId;

    private static ProblemHttpResult MissingField(string field) =>
        CodedProblem.Create(StatusCodes.Status400BadRequest, "MissingField", $"The {field} is required.");

    private static Task<AdminAccountView?> FindAsync(
        Guid id,
        HoldFireDbContext database,
        CancellationToken cancellationToken) =>
        ToViews(database.Accounts.Where(account => account.Id == id), database).SingleOrDefaultAsync(cancellationToken);

    private static IQueryable<AdminAccountView> ToViews(
        IQueryable<Account> accounts,
        HoldFireDbContext database) =>
        accounts.Select(account => new AdminAccountView(
            account.Id,
            account.Email,
            account.Name,
            account.Role,
            account.Status,
            account.SetUpAt != null,
            account.CanReadReasoning || account.Role == AccountRole.SuperAdmin,
            account.CreatedAt,
            account.DeletionRequestedAt,
            database.Attempts.Count(attempt => attempt.AccountId == account.Id)));

    private static string EscapeLike(string text) =>
        text
            .Replace(@"\", @"\\")
            .Replace("%", @"\%")
            .Replace("_", @"\_");
}
