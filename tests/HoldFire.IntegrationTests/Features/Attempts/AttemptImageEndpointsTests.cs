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
}
