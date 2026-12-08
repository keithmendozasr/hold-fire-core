namespace HoldFire.Api.Data;

/// <summary>
/// The single-use image link Ready issues for an attempt (PRD 0004 3.1). Only a SHA-256 hash of the token is
/// stored, so the database alone cannot be used to fetch the image. One per attempt, since Ready happens once.
/// </summary>
public class ImageGrant
{
    public Guid AttemptId { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public DateTimeOffset IssuedAt { get; set; }

    /// <summary>When the image was served with this token; it is never served with it again.</summary>
    public DateTimeOffset? UsedAt { get; set; }
}
