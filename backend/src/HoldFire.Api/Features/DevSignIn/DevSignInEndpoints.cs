using HoldFire.Api.Data;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HoldFire.Api.Features.DevSignIn;

public sealed record DevSignInRequest(Guid? AccountId);

public sealed record DevSignInResponse(Guid AccountId);

/// <summary>
/// Throwaway sign-in for the run and grading slice (PRD 0004). It creates real account rows, so stored attempts
/// survive its removal when PRD 0002's sign-in lands (0002 13.7). Mapped only in the Development environment.
/// </summary>
public static class DevSignInEndpoints
{
    public static IEndpointRouteBuilder MapDevSignInEndpoints(this IEndpointRouteBuilder endpoints, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            return endpoints;
        }

        endpoints
            .MapPost("/dev/sign-in", SignInAsync)
            .AllowAnonymous();

        return endpoints;
    }

    private static async Task<Results<Ok<DevSignInResponse>, NotFound, ForbidHttpResult>> SignInAsync(
        DevSignInRequest request,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext)
    {
        var now = timeProvider.GetUtcNow();
        var account = request.AccountId is { } accountId
            ? await database.Accounts.FindAsync(accountId)
            : null;

        if (request.AccountId is not null && account is null)
        {
            return TypedResults.NotFound();
        }

        if (account is { Status: not AccountStatus.Active })
        {
            return TypedResults.Forbid();
        }

        account ??= database.Accounts
            .Add(new Account { Id = Guid.CreateVersion7(now), Status = AccountStatus.Active, CreatedAt = now })
            .Entity;

        var session = database.Sessions
            .Add(new Session
            {
                Id = Guid.CreateVersion7(now),
                AccountId = account.Id,
                Mode = SessionMode.Trainee,
                CreatedAt = now,
                LastUsedAt = now,
            })
            .Entity;

        await database.SaveChangesAsync();

        var principal = SessionClaims.CreatePrincipal(account.Id, session.Id, CookieAuthenticationDefaults.AuthenticationScheme);

        await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

        return TypedResults.Ok(new DevSignInResponse(account.Id));
    }
}
