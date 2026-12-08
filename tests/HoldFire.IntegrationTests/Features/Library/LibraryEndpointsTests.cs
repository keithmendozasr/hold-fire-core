using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Library;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Library;

/// <summary>
/// PRD 0004 T6, integration layer: the library API reads the right data for the rules, and starting an attempt
/// follows the library. The rules themselves are checked in the unit tests. This fixture's dates are in 2031.
/// </summary>
[TestFixture]
public class LibraryEndpointsTests
{
    private HoldFireApiFactory factory = null!;

    private Scheduling older = null!;

    private Scheduling current = null!;

    private Scheduling upcoming = null!;

    private Scheduling unpublished = null!;

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2031, 6, 15, 16, 0, 0, TimeSpan.Zero));
        older = await TestScenarios.CreateAsync(new DateOnly(2031, 6, 1));
        current = await TestScenarios.CreateAsync(new DateOnly(2031, 6, 10));
        upcoming = await TestScenarios.CreateAsync(new DateOnly(2031, 6, 20));
        unpublished = await TestScenarios.CreateAsync(new DateOnly(2031, 6, 5), published: false);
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

    private static async Task<TraineeLibrary> LibraryAsync(TraineeClient trainee)
    {
        using var response = await trainee.GetAsync("/library");

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<TraineeLibrary>(TraineeClient.Json))!;
    }

    private static LibraryScenario? Listed(
        TraineeLibrary library,
        Scheduling scheduling) =>
        library.Scenarios.SingleOrDefault(scenario => scenario.ScenarioId == scheduling.ScenarioId);
}
