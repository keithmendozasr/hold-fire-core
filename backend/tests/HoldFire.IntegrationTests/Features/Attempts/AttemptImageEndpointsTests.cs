using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Attempts;

/// <summary>PRD 0004 T3: the image cannot be seen again before submit. This fixture's dates are in 2032.</summary>
[TestFixture]
public class AttemptImageEndpointsTests
{
    private const int DisplayTimeMs = 2000;

    private HoldFireApiFactory factory = null!;

    private Scheduling scheduling = null!;

    private DateTimeOffset Now => factory.Clock.GetUtcNow();

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2032, 1, 10, 16, 0, 0, TimeSpan.Zero));
        scheduling = await TestScenarios.CreateAsync(new DateOnly(2032, 1, 5), DisplayTimeMs);
    }

    [OneTimeTearDown]
    public void StopApi() => factory.Dispose();

    private async Task<TraineeClient> AcknowledgedTraineeAsync()
    {
        var trainee = await TraineeClient.SignInAsync(factory);

        using var response = await trainee.PostAsync("/me/disclaimer");

        response.EnsureSuccessStatusCode();

        return trainee;
    }

    private async Task<Guid> StartAsync(TraineeClient trainee)
    {
        using var response = await trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<StartedAttempt>(TraineeClient.Json))!.Id;
    }

    private async Task<(Guid AttemptId, string ImageUrl)> ReadyAsync(TraineeClient trainee)
    {
        var attemptId = await StartAsync(trainee);

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/ready");

        response.EnsureSuccessStatusCode();

        return (attemptId, (await response.Content.ReadFromJsonAsync<ReadyResponse>(TraineeClient.Json))!.ImageUrl);
    }

    private static async Task<Attempt> StoredAsync(Guid attemptId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Attempts.SingleAsync(a => a.Id == attemptId);
    }

    [Test]
    public async Task TheImageIsServedOnceAndStampsItsServedTime()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (attemptId, imageUrl) = await ReadyAsync(trainee);

        factory.Clock.Advance(TimeSpan.FromMilliseconds(400));

        using var response = await trainee.GetAsync(imageUrl);
        var stored = await StoredAsync(attemptId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(await response.Content.ReadAsByteArrayAsync(), Is.EqualTo(FakeMediaStore.Image));
        Assert.That(stored.State, Is.EqualTo(AttemptState.ImageServed));
        Assert.That(stored.ImageServedAt, Is.EqualTo(Now));
        Assert.That(stored.ImageShownAt, Is.Null);
    }

    [Test]
    public async Task TheImageIsRefusedBeforeReady()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee);

        using var withoutToken = await trainee.GetAsync($"/attempts/{attemptId}/image");
        using var withMadeUpToken = await trainee.GetAsync($"/attempts/{attemptId}/image?t=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");

        Assert.That(withoutToken.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(withMadeUpToken.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Reading));
    }

    [Test]
    public async Task TheImageIsRefusedAfterItHides()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (attemptId, imageUrl) = await ReadyAsync(trainee);

        (await trainee.GetAsync(imageUrl)).Dispose();
        factory.Clock.Advance(AttemptRules.RenderGrace + TimeSpan.FromMilliseconds(DisplayTimeMs + 1));

        using var again = await trainee.GetAsync(imageUrl);

        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await StoredAsync(attemptId)).ImageShownAt, Is.EqualTo(Now.AddMilliseconds(-DisplayTimeMs - 1)));
    }

    [Test]
    public async Task ARefusedRequestIsNotFoundEvenWhenTheImageFileIsMissing()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (attemptId, imageUrl) = await ReadyAsync(trainee);

        (await trainee.GetAsync(imageUrl)).Dispose();

        await using (var database = PostgresDatabase.CreateContext())
        {
            await database.ScenarioVersions
                .Where(version => version.Id == scheduling.Scenario.Versions[0].Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.ImageKey, "missing-image"));
        }

        try
        {
            using var again = await trainee.GetAsync(imageUrl);

            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
        finally
        {
            await using var database = PostgresDatabase.CreateContext();

            await database.ScenarioVersions
                .Where(version => version.Id == scheduling.Scenario.Versions[0].Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(version => version.ImageKey, $"test-{Guid.NewGuid()}"));
        }
    }

    [Test]
    public async Task TheImageIsRefusedAfterTheCallAndBeforeSubmit()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (attemptId, imageUrl) = await ReadyAsync(trainee);

        (await trainee.GetAsync(imageUrl)).Dispose();
        factory.Clock.Advance(AttemptRules.RenderGrace + TimeSpan.FromMilliseconds(DisplayTimeMs + 1000));
        (await trainee.PostAsync($"/attempts/{attemptId}/call", new CallRequest(Decision.Shoot))).Dispose();

        using var again = await trainee.GetAsync(imageUrl);

        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Reasoning));
    }

    [Test]
    [Category("Security")]
    public async Task AReplayedLinkIsRefusedWhileTheImageIsStillShown()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (_, imageUrl) = await ReadyAsync(trainee);

        (await trainee.GetAsync(imageUrl)).Dispose();

        using var replayed = await trainee.GetAsync(imageUrl);

        Assert.That(replayed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    [Category("Security")]
    public async Task AnotherAccountCannotUseAValidLink()
    {
        using var owner = await AcknowledgedTraineeAsync();
        using var other = await AcknowledgedTraineeAsync();
        var (attemptId, imageUrl) = await ReadyAsync(owner);

        using var stolen = await other.GetAsync(imageUrl);
        using var ownersFetch = await owner.GetAsync(imageUrl);

        Assert.That(stolen.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(ownersFetch.StatusCode, Is.EqualTo(HttpStatusCode.OK), "The refused fetch must not use up the link.");
        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.ImageServed));
    }

    [Test]
    [Category("Security")]
    public async Task ALinksTokenIsBoundToItsAttempt()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (first, firstUrl) = await ReadyAsync(trainee);

        (await trainee.PostAsync($"/attempts/{first}/left")).Dispose();

        var (second, _) = await ReadyAsync(trainee);
        var token = firstUrl[(firstUrl.IndexOf("?t=", StringComparison.Ordinal) + 3)..];

        using var response = await trainee.GetAsync($"/attempts/{second}/image?t={token}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await StoredAsync(second)).State, Is.EqualTo(AttemptState.ImageIssued));
    }

    [Test]
    [Category("Security")]
    public async Task TheStorageKeyIsNeverSentAndCannotBeUsedToReachTheImage()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee);
        var imageKey = scheduling.Scenario.Versions[0].ImageKey;

        using var ready = await trainee.PostAsync($"/attempts/{attemptId}/ready");
        var readyBody = await ready.Content.ReadAsStringAsync();
        using var keyAsToken = await trainee.GetAsync($"/attempts/{attemptId}/image?t={imageKey}");
        using var mediaPath = await trainee.GetAsync($"/media/{imageKey}");
        using var filePath = await trainee.GetAsync($"/{imageKey}.png");

        Assert.That(readyBody, Does.Not.Contain(imageKey));
        Assert.That(keyAsToken.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(mediaPath.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(filePath.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    [Category("Security")]
    public async Task NoImageResponseCanBeCached()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (_, imageUrl) = await ReadyAsync(trainee);

        using var served = await trainee.GetAsync(imageUrl);
        using var refused = await trainee.GetAsync(imageUrl);

        foreach (var response in new[] { served, refused })
        {
            Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
            Assert.That(response.Headers.CacheControl?.Private, Is.True);
            Assert.That(response.Headers.ETag, Is.Null);
            Assert.That(response.Content.Headers.LastModified, Is.Null);
        }
    }
}
