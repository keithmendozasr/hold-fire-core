namespace HoldFire.Api.Data;

/// <summary>A pending deletion request is not a status, since the account keeps working (ADR 0005), and a deleted account has no row (ADR 0007).</summary>
public enum AccountStatus
{
    Active,
    Disabled,
}
