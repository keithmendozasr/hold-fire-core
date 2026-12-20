namespace HoldFire.Api.Data;

/// <summary>A trainee or admin. Attempts refer to a user only by account ID (PRD 0004).</summary>
public class Account
{
    public Guid Id { get; set; }

    public AccountStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the trainee acknowledged the training-aid disclaimer (PRD 0004 UF1.1); null until they have.</summary>
    public DateTimeOffset? DisclaimerAcknowledgedAt { get; set; }
}
