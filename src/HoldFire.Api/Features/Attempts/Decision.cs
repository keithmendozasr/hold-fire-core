namespace HoldFire.Api.Features.Attempts;

/// <summary>The trainee's call. A "no decision" has no call and is recorded through <see cref="NoDecisionReason"/>.</summary>
public enum Decision
{
    Shoot,
    NoShoot,
}
