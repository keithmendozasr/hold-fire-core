using HoldFire.Api.Data;

namespace HoldFire.Api.Features.Passkeys;

public static class PasskeyRules
{
    public const int MaxPerAccount = 10;

    public static bool CanAdd(int registered) => registered < MaxPerAccount;

    /// <summary>An admin has no other way to sign in, so their last passkey stays (ADR 0005).</summary>
    public static bool CanRemove(
        AccountRole role,
        int registered) =>
        role == AccountRole.Trainee || registered > 1;
}
