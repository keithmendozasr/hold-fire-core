using HoldFire.Api.Data;
using HoldFire.Api.Features.Sessions;

namespace HoldFire.Api.Infrastructure.Authentication;

/// <summary>
/// The session behind this request, as the database has it now. The access rules read it from here and never from the
/// cookie, which holds only the two IDs, so a change takes effect at once and a forged claim does nothing (ADR 0005).
/// </summary>
public sealed record CurrentSession(
    Guid SessionId,
    Guid AccountId,
    AccountRole Role,
    bool ReasoningGranted,
    SignInMethod Method,
    SessionMode? Mode)
{
    public bool IsTrainee => Mode == SessionMode.Trainee;

    public bool IsAdmin =>
        Mode == SessionMode.Admin &&
        Method == SignInMethod.Passkey &&
        Role is AccountRole.Admin or AccountRole.SuperAdmin;

    public bool IsSuperAdmin => IsAdmin && Role == AccountRole.SuperAdmin;

    public bool CanReadReasoning => IsSuperAdmin || (IsAdmin && ReasoningGranted);

    /// <summary>A trainee, and not an admin who chose to train.</summary>
    public bool IsTraineeAccount => IsTrainee && Role == AccountRole.Trainee;

    /// <summary>An admin account's passkeys open admin access, so a trainee session on one cannot touch them.</summary>
    public bool CanManagePasskeys => IsAdmin || IsTraineeAccount;

    public static CurrentSession From(Session session) =>
        new(
            session.Id,
            session.AccountId,
            session.Account.Role,
            session.Account.CanReadReasoning,
            session.Method,
            session.Mode);
}

public static class CurrentSessionExtensions
{
    /// <summary>Null when the request has no live session.</summary>
    public static CurrentSession? FindCurrentSession(this HttpContext httpContext) => httpContext.Features.Get<CurrentSession>();

    public static CurrentSession GetCurrentSession(this HttpContext httpContext) =>
        httpContext.FindCurrentSession() ?? throw new InvalidOperationException("The endpoint lets requests in without a session.");
}
