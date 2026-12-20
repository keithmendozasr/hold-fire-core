namespace HoldFire.Api.Data;

/// <summary>Only a hash of the token is stored, so the database alone cannot be used to fetch the image.</summary>
public class ImageGrant
{
    public Guid AttemptId { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public DateTimeOffset IssuedAt { get; set; }

    /// <summary>When the image was served with this token; it is never served with it again.</summary>
    public DateTimeOffset? UsedAt { get; set; }
}
