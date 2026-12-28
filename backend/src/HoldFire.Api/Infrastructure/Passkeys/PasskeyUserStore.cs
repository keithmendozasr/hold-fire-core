using HoldFire.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Infrastructure.Passkeys;

/// <summary>
/// The lookups Identity's passkey checks make, over Hold Fire's own tables. Everything else Identity could ask of a
/// store is refused, so no other part of it can come into use unnoticed.
/// </summary>
public sealed class PasskeyUserStore(HoldFireDbContext database) : IUserPasskeyStore<Account>
{
    public Task<string> GetUserIdAsync(
        Account user,
        CancellationToken cancellationToken) =>
        Task.FromResult(user.Id.ToString());

    public async Task<Account?> FindByIdAsync(
        string userId,
        CancellationToken cancellationToken) =>
        Guid.TryParse(userId, out var id)
            ? await database.Accounts
                .AsNoTracking()
                .SingleOrDefaultAsync(account => account.Id == id, cancellationToken)
            : null;

    public async Task<Account?> FindByPasskeyIdAsync(
        byte[] credentialId,
        CancellationToken cancellationToken)
    {
        var accountId = await database.Passkeys
            .Where(passkey => passkey.CredentialId == credentialId)
            .Select(passkey => (Guid?)passkey.AccountId)
            .SingleOrDefaultAsync(cancellationToken);

        return accountId is null ? null : await FindByIdAsync(accountId.Value.ToString(), cancellationToken);
    }

    public async Task<IList<UserPasskeyInfo>> GetPasskeysAsync(
        Account user,
        CancellationToken cancellationToken)
    {
        var passkeys = await database.Passkeys
            .AsNoTracking()
            .Where(passkey => passkey.AccountId == user.Id)
            .ToListAsync(cancellationToken);

        return passkeys
            .Select(ToInfo)
            .ToList();
    }

    public async Task<UserPasskeyInfo?> FindPasskeyAsync(
        Account user,
        byte[] credentialId,
        CancellationToken cancellationToken)
    {
        var passkey = await database.Passkeys
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.AccountId == user.Id && p.CredentialId == credentialId, cancellationToken);

        return passkey is null ? null : ToInfo(passkey);
    }

    public void Dispose()
    {
    }

    public Task AddOrUpdatePasskeyAsync(Account user, UserPasskeyInfo passkey, CancellationToken cancellationToken) => throw NotUsed();

    public Task RemovePasskeyAsync(Account user, byte[] credentialId, CancellationToken cancellationToken) => throw NotUsed();

    public Task<Account?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) => throw NotUsed();

    public Task<string?> GetUserNameAsync(Account user, CancellationToken cancellationToken) => throw NotUsed();

    public Task SetUserNameAsync(Account user, string? userName, CancellationToken cancellationToken) => throw NotUsed();

    public Task<string?> GetNormalizedUserNameAsync(Account user, CancellationToken cancellationToken) => throw NotUsed();

    public Task SetNormalizedUserNameAsync(Account user, string? normalizedName, CancellationToken cancellationToken) => throw NotUsed();

    public Task<IdentityResult> CreateAsync(Account user, CancellationToken cancellationToken) => throw NotUsed();

    public Task<IdentityResult> UpdateAsync(Account user, CancellationToken cancellationToken) => throw NotUsed();

    public Task<IdentityResult> DeleteAsync(Account user, CancellationToken cancellationToken) => throw NotUsed();

    private static NotSupportedException NotUsed() => new("Hold Fire uses only the passkey checks of ASP.NET Core Identity.");

    /// <summary>User verification is required to register, so every stored passkey had it. The attestation is not kept.</summary>
    private static UserPasskeyInfo ToInfo(Passkey passkey) =>
        new(
            passkey.CredentialId,
            passkey.PublicKey,
            passkey.CreatedAt,
            (uint)passkey.SignCount,
            [.. passkey.Transports],
            isUserVerified: true,
            passkey.IsBackupEligible,
            passkey.IsBackedUp,
            attestationObject: [],
            clientDataJson: []);
}
