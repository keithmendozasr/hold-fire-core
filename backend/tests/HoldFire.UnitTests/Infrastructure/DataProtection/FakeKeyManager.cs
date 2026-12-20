using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption;
using Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel;
using Microsoft.AspNetCore.DataProtection.KeyManagement;

namespace HoldFire.UnitTests.Infrastructure.DataProtection;

/// <summary>A key manager that returns a fixed list of keys. Only reading is supported.</summary>
internal sealed class FakeKeyManager : IKeyManager
{
    public List<IKey> Keys { get; } = [];

    public void Add(DateTimeOffset activation, DateTimeOffset expiration, bool revoked = false) =>
        Keys.Add(new FakeKey(activation, expiration, revoked));

    public IReadOnlyCollection<IKey> GetAllKeys() => Keys;

    public IKey CreateNewKey(DateTimeOffset activationDate, DateTimeOffset expirationDate) => throw new NotSupportedException();

    public CancellationToken GetCacheExpirationToken() => CancellationToken.None;

    public void RevokeKey(Guid keyId, string? reason = null) => throw new NotSupportedException();

    public void RevokeAllKeys(DateTimeOffset revocationDate, string? reason = null) => throw new NotSupportedException();

    private sealed record FakeKey(DateTimeOffset ActivationDate, DateTimeOffset ExpirationDate, bool IsRevoked) : IKey
    {
        public DateTimeOffset CreationDate => ActivationDate;

        public Guid KeyId { get; } = Guid.NewGuid();

        public IAuthenticatedEncryptorDescriptor Descriptor => throw new NotSupportedException();

        public IAuthenticatedEncryptor CreateEncryptor() => throw new NotSupportedException();
    }
}

/// <summary>A meter factory whose meters go nowhere.</summary>
internal sealed class FakeMeterFactory : IMeterFactory
{
    public Meter Create(MeterOptions options) => new(options);

    public void Dispose()
    {
    }
}
