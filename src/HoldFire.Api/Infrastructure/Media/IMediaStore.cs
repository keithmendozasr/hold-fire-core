namespace HoldFire.Api.Infrastructure.Media;

/// <summary>An image read from storage. The caller disposes it.</summary>
public sealed record MediaFile(
    Stream Content,
    string ContentType) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Content.DisposeAsync();
}

/// <summary>
/// Hold Fire's image storage (PRD 0003 16.2). Images are read by their random storage key, which is never sent to
/// the client; the only way a trainee reaches one is the run's single-use image link (PRD 0004 3.1).
/// </summary>
public interface IMediaStore
{
    /// <summary>Opens the image with the given key, or returns null if there is none.</summary>
    Task<MediaFile?> OpenAsync(
        string key,
        CancellationToken cancellationToken);
}
