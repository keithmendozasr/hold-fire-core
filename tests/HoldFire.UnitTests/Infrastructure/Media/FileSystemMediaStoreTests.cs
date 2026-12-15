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

    [TestCase("scene-1.jpg", "image/jpeg")]
    [TestCase("scene-1.png", "image/png")]
    [TestCase("scene-1.webp", "image/webp")]
    public async Task AnImageIsFoundByItsKey(
        string file,
        string contentType)
    {
        await File.WriteAllBytesAsync(Path.Combine(root, "media", file), [1, 2, 3]);

        await using var image = await store.OpenAsync("scene-1", CancellationToken.None);

        Assert.That(image?.ContentType, Is.EqualTo(contentType));
    }

    [Test]
    public async Task AMissingKeyIsNotFound() =>
        Assert.That(await store.OpenAsync("scene-404", CancellationToken.None), Is.Null);

    [TestCase("../outside")]
    [TestCase("..%2Foutside")]
    [TestCase("/etc/passwd")]
    [TestCase("sub/scene")]
    [TestCase("scene.png")]
    [TestCase("")]
    public async Task AKeyThatCouldReachAnotherPathIsNeverLookedUp(string key)
    {
        await File.WriteAllBytesAsync(Path.Combine(root, "outside.png"), [1, 2, 3]);
        Directory.CreateDirectory(Path.Combine(root, "media", "sub"));
        await File.WriteAllBytesAsync(Path.Combine(root, "media", "sub", "scene.png"), [1, 2, 3]);
        await File.WriteAllBytesAsync(Path.Combine(root, "media", "scene.png.png"), [1, 2, 3]);

        Assert.That(await store.OpenAsync(key, CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task AKeyEndingInANewlineIsNeverLookedUp()
    {
        await File.WriteAllBytesAsync(Path.Combine(root, "media", "scene-1\n.png"), [1, 2, 3]);

        Assert.That(await store.OpenAsync("scene-1\n", CancellationToken.None), Is.Null);
    }
}
