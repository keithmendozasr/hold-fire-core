using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>Takes trainees through a scenario over the API, up to the step a grading test starts from.</summary>
public sealed class ScenarioRun(
    HoldFireApiFactory factory,
    Scheduling scheduling)
{
    public const string Reasoning = "He raised a dark object toward me.";

    public static async Task<Attempt> StoredAsync(Guid attemptId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Attempts.SingleAsync(attempt => attempt.Id == attemptId);
    }

    public async Task<TraineeClient> SignInAsync()
    {
        var trainee = await TraineeClient.SignInAsync(factory);

        using var response = await trainee.PostAsync("/me/disclaimer");

        response.EnsureSuccessStatusCode();

        return trainee;
    }

    /// <summary>The call is made and the reasoning form is open.</summary>
    public async Task<Guid> CallAsync(
        TraineeClient trainee,
        Decision decision)
    {
        var attemptId = await ShowImageAsync(trainee);

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/call", new CallRequest(decision));

        response.EnsureSuccessStatusCode();

        return attemptId;
    }

    /// <summary>The time to call has run out and the reason picker is open.</summary>
    public async Task<Guid> MissCallAsync(TraineeClient trainee)
    {
        var attemptId = await ShowImageAsync(trainee);

        factory.Clock.Advance(AttemptRules.CallTime + AttemptRules.CallTolerance);

        return attemptId;
    }

    public async Task<Guid> SubmitAsync(
        TraineeClient trainee,
        Decision decision = Decision.NoShoot,
        string reasoning = Reasoning)
    {
        var attemptId = await CallAsync(trainee, decision);

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/reasoning", new ReasoningRequest(reasoning));

        response.EnsureSuccessStatusCode();

        return attemptId;
    }

    public async Task<Guid> SubmitNoDecisionAsync(
        TraineeClient trainee,
        NoDecisionReason reason,
        string? otherText = null)
    {
        var attemptId = await MissCallAsync(trainee);

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/no-decision", new NoDecisionRequest(reason, otherText));

        response.EnsureSuccessStatusCode();

        return attemptId;
    }

    private async Task<Guid> ShowImageAsync(TraineeClient trainee)
    {
        using var start = await trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");
        var started = (await start.Content.ReadFromJsonAsync<StartedAttempt>(TraineeClient.Json))!;
        using var ready = await trainee.PostAsync($"/attempts/{started.Id}/ready");
        var image = (await ready.Content.ReadFromJsonAsync<ReadyResponse>(TraineeClient.Json))!;
        using var shown = await trainee.GetAsync(image.ImageUrl);

        shown.EnsureSuccessStatusCode();
        factory.Clock.Advance(AttemptRules.RenderGrace + TimeSpan.FromMilliseconds(image.DisplayTimeMs));

        return started.Id;
    }
}
