namespace HoldFire.Api.Infrastructure.Media;

public sealed record MediaFile(
    Stream Content,
    string ContentType) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Content.DisposeAsync();
}

/// <summary>The storage key is never sent to the client; a trainee reaches an image only through the run's single-use link.</summary>
public interface IMediaStore
{
    Task<MediaFile?> OpenAsync(
        string key,
        CancellationToken cancellationToken);
}
