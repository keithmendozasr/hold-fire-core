namespace HoldFire.Api.Data;

/// <summary>One registration or sign-in that a browser has started. The row is deleted when it is answered, so it works once.</summary>
public class PasskeyChallenge
{
    public Guid Id { get; set; }

    /// <summary>The account a registration was made for. Null for a sign-in, where the passkey says whose it is.</summary>
    public Guid? AccountId { get; set; }

    public string State { get; set; } = "";

    public DateTimeOffset ExpiresAt { get; set; }
}
