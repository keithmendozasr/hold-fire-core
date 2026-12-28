namespace HoldFire.Api.Data;

/// <summary>A trainee, admin or super-admin. Attempts refer to a user only by account ID (PRD 0004).</summary>
public class Account
{
    public Guid Id { get; set; }

    /// <summary>In lower case. Null only for accounts the dev-only sign-in made, which nobody can sign in to (ADR 0005).</summary>
    public string? Email { get; set; }

    /// <summary>Null until the user gives it from their invitation.</summary>
    public string? Name { get; set; }

    public AccountRole Role { get; set; }

    /// <summary>Granted by a super-admin (PRD 0002 17.4). A super-admin can always read reasoning, whatever this says.</summary>
    public bool CanReadReasoning { get; set; }

    public AccountStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>When the invitation was used; null while the account is only invited.</summary>
    public DateTimeOffset? SetUpAt { get; set; }

    /// <summary>When someone last asked for a sign-in link for this admin and was sent to their passkey instead (ADR 0005).</summary>
    public DateTimeOffset? PasskeyReminderSentAt { get; set; }

    /// <summary>When the trainee asked for the account to be deleted; null if they have not or withdrew it (PRD 0002 14.6).</summary>
    public DateTimeOffset? DeletionRequestedAt { get; set; }

    /// <summary>When the trainee acknowledged the training-aid disclaimer (PRD 0004 UF1.1); null until they have.</summary>
    public DateTimeOffset? DisclaimerAcknowledgedAt { get; set; }
}
