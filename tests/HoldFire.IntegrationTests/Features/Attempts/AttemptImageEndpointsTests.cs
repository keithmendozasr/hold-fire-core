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

    /// <summary>Starts an attempt and taps Ready; returns the attempt and its image link.</summary>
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
    public async Task TheImageIsServedOnceAndStampsItsShownAndHiddenTimes()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (attemptId, imageUrl) = await ReadyAsync(trainee);

        factory.Clock.Advance(TimeSpan.FromMilliseconds(400));

        using var response = await trainee.GetAsync(imageUrl);
        var stored = await StoredAsync(attemptId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/png"));
        Assert.That(await response.Content.ReadAsByteArrayAsync(), Is.EqualTo(FakeMediaStore.Image));
        Assert.That(stored.State, Is.EqualTo(AttemptState.ImageShown));
        Assert.That(stored.ImageShownAt, Is.EqualTo(Now));
        Assert.That(stored.ImageHiddenAt, Is.EqualTo(Now.AddMilliseconds(DisplayTimeMs)));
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
        factory.Clock.Advance(TimeSpan.FromMilliseconds(DisplayTimeMs + 1));

        using var again = await trainee.GetAsync(imageUrl);

        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await StoredAsync(attemptId)).ImageShownAt, Is.EqualTo(Now.AddMilliseconds(-DisplayTimeMs - 1)));
    }

    [Test]
    public async Task TheImageIsRefusedAfterTheCallAndBeforeSubmit()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var (attemptId, imageUrl) = await ReadyAsync(trainee);

        (await trainee.GetAsync(imageUrl)).Dispose();
        factory.Clock.Advance(TimeSpan.FromMilliseconds(DisplayTimeMs + 1000));
        (await trainee.PostAsync($"/attempts/{attemptId}/call", new CallRequest(Decision.Shoot))).Dispose();

        using var again = await trainee.GetAsync(imageUrl);

        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Reasoning));
    }
}
