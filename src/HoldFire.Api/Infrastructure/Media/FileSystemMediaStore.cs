using System.Text.RegularExpressions;

namespace HoldFire.Api.Infrastructure.Media;

/// <summary>
/// Reads images from a folder, for the local stack: the file is the key plus .jpg, .png or .webp. A key that is not
/// letters, digits and hyphens is never looked up, so no key can reach outside the folder.
/// </summary>
public sealed partial class FileSystemMediaStore(string root) : IMediaStore
{
    public const string ConfigurationKey = "Media:Root";

    private static readonly (string Extension, string ContentType)[] Formats =
    [
        (".jpg", "image/jpeg"),
        (".png", "image/png"),
        (".webp", "image/webp"),
    ];

    public Task<MediaFile?> OpenAsync(
        string key,
        CancellationToken cancellationToken)
    {
        if (!SafeKey().IsMatch(key))
        {
            return Task.FromResult<MediaFile?>(null);
        }

        foreach (var (extension, contentType) in Formats)
        {
            var path = Path.Combine(root, key + extension);

            if (File.Exists(path))
            {
                return Task.FromResult<MediaFile?>(new MediaFile(File.OpenRead(path), contentType));
            }
        }

        return Task.FromResult<MediaFile?>(null);
    }

    [GeneratedRegex("^[A-Za-z0-9-]{1,100}$")]
    private static partial Regex SafeKey();
}
