namespace HoldFire.Api.Data;

/// <summary>A registered passkey. It holds only the public key, so a copy of the database signs nobody in.</summary>
public class Passkey
{
    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    /// <summary>The ID the device gave it.</summary>
    public byte[] CredentialId { get; set; } = [];

    public byte[] PublicKey { get; set; } = [];

    /// <summary>Counts uses on devices that keep count; one that does not rise points to a copied passkey.</summary>
    public long SignCount { get; set; }

    public List<string> Transports { get; set; } = [];

    public bool IsBackupEligible { get; set; }

    public bool IsBackedUp { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastUsedAt { get; set; }
}
