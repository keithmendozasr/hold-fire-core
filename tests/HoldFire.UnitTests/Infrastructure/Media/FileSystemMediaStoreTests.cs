using HoldFire.Api.Infrastructure.Media;

namespace HoldFire.UnitTests.Infrastructure.Media;

/// <summary>PRD 0004 T3, security layer: a guessed storage path never reaches outside the media folder.</summary>
[TestFixture]
[Category("Security")]
public class FileSystemMediaStoreTests
{
    private string root = null!;

    private FileSystemMediaStore store = null!;

    [SetUp]
    public void CreateMediaFolder()
    {
        root = Directory.CreateTempSubdirectory("holdfire-media-").FullName;
        store = new FileSystemMediaStore(Path.Combine(root, "media"));
        Directory.CreateDirectory(Path.Combine(root, "media"));
    }

    [TearDown]
    public void RemoveMediaFolder() => Directory.Delete(root, recursive: true);
}
