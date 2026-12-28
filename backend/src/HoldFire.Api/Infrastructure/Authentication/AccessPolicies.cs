using Microsoft.AspNetCore.Authorization;

namespace HoldFire.Api.Infrastructure.Authentication;

/// <summary>Who may call an endpoint. One that names no policy needs a live session, and only <c>AllowAnonymous</c> opens one to everyone (PRD 0002 13.2).</summary>
public static class AccessPolicies
{
    public const string Trainee = nameof(Trainee);

    public const string TraineeAccount = nameof(TraineeAccount);

    public const string Admin = nameof(Admin);

    public const string SuperAdmin = nameof(SuperAdmin);

    public const string ReasoningReader = nameof(ReasoningReader);

    public const string OwnPasskeys = nameof(OwnPasskeys);

    public static void Configure(AuthorizationOptions options)
    {
        options.DefaultPolicy = Require(_ => true);
        options.FallbackPolicy = options.DefaultPolicy;
        options.AddPolicy(Trainee, Require(session => session.IsTrainee));
        options.AddPolicy(TraineeAccount, Require(session => session.IsTraineeAccount));
        options.AddPolicy(Admin, Require(session => session.IsAdmin));
        options.AddPolicy(SuperAdmin, Require(session => session.IsSuperAdmin));
        options.AddPolicy(ReasoningReader, Require(session => session.CanReadReasoning));
        options.AddPolicy(OwnPasskeys, Require(session => session.CanManagePasskeys));
    }

    private static AuthorizationPolicy Require(Func<CurrentSession, bool> rule) =>
        new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(context => context.Resource is HttpContext httpContext &&
                httpContext.FindCurrentSession() is { } session &&
                rule(session))
            .Build();
}
