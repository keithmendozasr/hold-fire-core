using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Grading;

/// <summary>
/// PRD 0005 T2 and T8: reading a result, retrying a grade, and who may do either. The scenario's correct decision is
/// No Shoot, and this fixture's dates are in 2028.
/// </summary>
[TestFixture]
public class ResultEndpointsTests
{
    private HoldFireApiFactory factory = null!;

    private ScenarioRun run = null!;

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2028, 3, 10, 16, 0, 0, TimeSpan.Zero));
        run = new ScenarioRun(factory, await TestScenarios.CreateAsync(new DateOnly(2028, 3, 1)));
    }

    [OneTimeTearDown]
    public void StopApi() => factory.Dispose();

    [SetUp]
    public void ResetGrader() => factory.Grader.Reset();

    private async Task<Guid> NotGradedAsync(TraineeClient trainee)
    {
        factory.Grader.EnqueueFailedRun();

        return await run.SubmitAsync(trainee);
    }

    private static async Task<AttemptResult> ResultAsync(
        TraineeClient trainee,
        Guid attemptId)
    {
        using var response = await trainee.GetAsync($"/attempts/{attemptId}/result");

        return await ReadAsync(response);
    }

    private static async Task<AttemptResult> ReadAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<AttemptResult>(TraineeClient.Json))!;
    }

    private static async Task<string?> RefusalAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>(TraineeClient.Json))!.Extensions["code"]?.ToString();
}
