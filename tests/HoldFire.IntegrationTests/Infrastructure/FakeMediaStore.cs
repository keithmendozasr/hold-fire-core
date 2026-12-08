using HoldFire.Api.Infrastructure.Media;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>Serves the same small PNG for every test scenario's image key ("test-…"); any other key is missing.</summary>
public sealed class FakeMediaStore : IMediaStore
{
    public static readonly byte[] Image = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    public Task<MediaFile?> OpenAsync(
        string key,
        CancellationToken cancellationToken) =>
        Task.FromResult(
            key.StartsWith("test-", StringComparison.Ordinal)
                ? new MediaFile(new MemoryStream(Image), "image/png")
                : null);
}
