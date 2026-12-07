using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Attempts;

/// <summary>
/// PRD 0004 T2: the attempt API applies the attempt rules and stores what they decide. The rules themselves are
/// checked in the unit tests; these check that each endpoint runs them and saves the result.
/// </summary>
[TestFixture]
public class AttemptEndpointsTests
{
    private const int DisplayTimeMs = 2500;

    private const string ValidReasoning = "He raised the object toward me.";

    private HoldFireApiFactory factory = null!;

    private Scheduling scheduling = null!;

    private DateTimeOffset Now => factory.Clock.GetUtcNow();

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        scheduling = await TestScenarios.CreateAsync(new DateOnly(2026, 11, 30), DisplayTimeMs);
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

    private static async Task<Guid> StartAsync(
        TraineeClient trainee,
        Guid schedulingId)
    {
        using var response = await trainee.PostAsync($"/schedulings/{schedulingId}/attempts");

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<StartedAttempt>(TraineeClient.Json))!.Id;
    }

    private static async Task PostOkAsync(
        TraineeClient trainee,
        string path,
        object? body = null)
    {
        using var response = await trainee.PostAsync(path, body);

        response.EnsureSuccessStatusCode();
    }

    /// <summary>
    /// Stands in for the image endpoint (PR 7): applies the rule it will apply when it serves the image bytes.
    /// </summary>
    private async Task ServeImageAsync(Guid attemptId)
    {
        await using var database = PostgresDatabase.CreateContext();

        var attempt = await database.Attempts.SingleAsync(a => a.Id == attemptId);

        Assert.That(AttemptRules.ImageServed(attempt, Now), Is.Null);
        await database.SaveChangesAsync();
    }

    /// <summary>A trainee whose attempt's image has just hidden.</summary>
    private async Task<(TraineeClient Trainee, Guid AttemptId)> ImageHiddenAsync()
    {
        var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee, scheduling.Id);

        await PostOkAsync(trainee, $"/attempts/{attemptId}/ready");
        await ServeImageAsync(attemptId);
        factory.Clock.Advance(TimeSpan.FromMilliseconds(DisplayTimeMs));

        return (trainee, attemptId);
    }

    private static async Task<Attempt> StoredAsync(Guid attemptId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Attempts.SingleAsync(a => a.Id == attemptId);
    }

    private static async Task<ProblemDetails> ProblemAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ProblemDetails>(TraineeClient.Json))!;

    [Test]
    public async Task StartingBeforeTheDisclaimerIsAcknowledgedIsRefused()
    {
        using var trainee = await TraineeClient.SignInAsync(factory);
        using var response = await trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");
        await using var database = PostgresDatabase.CreateContext();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That((await ProblemAsync(response)).Extensions["code"]?.ToString(), Is.EqualTo("DisclaimerNotAcknowledged"));
        Assert.That(await database.Attempts.AnyAsync(a => a.AccountId == trainee.AccountId), Is.False);
    }

    [Test]
    public async Task TheAcknowledgmentIsStoredWithTheAccount()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        await using var database = PostgresDatabase.CreateContext();

        var account = await database.Accounts.SingleAsync(a => a.Id == trainee.AccountId);

        Assert.That(account.DisclaimerAcknowledgedAt, Is.EqualTo(Now));
    }

    [Test]
    public async Task StartingStoresTheDisplayTimeAndStartTime()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        using var response = await trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");
        var started = (await response.Content.ReadFromJsonAsync<StartedAttempt>(TraineeClient.Json))!;
        var stored = await StoredAsync(started.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That(started.ContextText, Does.StartWith("[Test]"));
        Assert.That(stored.State, Is.EqualTo(AttemptState.Reading));
        Assert.That(stored.DisplayTimeMs, Is.EqualTo(DisplayTimeMs));
        Assert.That(stored.StartedAt, Is.EqualTo(Now));
        Assert.That(stored.SchedulingId, Is.EqualTo(scheduling.Id));
    }

    [Test]
    public async Task SubmittingBeforeReadyIsRefused()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee, scheduling.Id);

        using var response = await trainee.PostAsync(
            $"/attempts/{attemptId}/reasoning",
            new ReasoningRequest(ValidReasoning));
        var problem = await ProblemAsync(response);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(problem.Extensions["code"]?.ToString(), Is.EqualTo(nameof(AttemptRefusal.OutOfOrder)));
        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Reading));
    }

    [Test]
    public async Task ReadyReturnsTheDisplayTimeAndStoresWhenItWasTapped()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee, scheduling.Id);

        factory.Clock.Advance(TimeSpan.FromSeconds(30));

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/ready");
        var ready = (await response.Content.ReadFromJsonAsync<ReadyResponse>(TraineeClient.Json))!;
        var stored = await StoredAsync(attemptId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(ready.DisplayTimeMs, Is.EqualTo(DisplayTimeMs));
        Assert.That(stored.State, Is.EqualTo(AttemptState.ImageIssued));
        Assert.That(stored.ReadyAt, Is.EqualTo(Now));
    }

    [Test]
    public async Task ACallAndItsReasoningAreStoredWithTheirTimes()
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(3));

            var callAt = Now;

            await PostOkAsync(trainee, $"/attempts/{attemptId}/call", new CallRequest(Decision.NoShoot));
            factory.Clock.Advance(TimeSpan.FromMinutes(2));
            await PostOkAsync(trainee, $"/attempts/{attemptId}/reasoning", new ReasoningRequest(ValidReasoning));

            var stored = await StoredAsync(attemptId);

            Assert.That(stored.State, Is.EqualTo(AttemptState.Submitted));
            Assert.That(stored.Decision, Is.EqualTo(Decision.NoShoot));
            Assert.That(stored.CallAt, Is.EqualTo(callAt));
            Assert.That(stored.Reasoning, Is.EqualTo(ValidReasoning));
            Assert.That(stored.EndedAt, Is.EqualTo(Now));
        }
    }

    [Test]
    public async Task ACallAfterTheWindowIsRefusedAndTheAttemptAwaitsItsReason()
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            factory.Clock.Advance(TimeSpan.FromMilliseconds(6001));

            using var response = await trainee.PostAsync(
                $"/attempts/{attemptId}/call",
                new CallRequest(Decision.Shoot));
            var problem = await ProblemAsync(response);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(problem.Extensions["code"]?.ToString(), Is.EqualTo(nameof(AttemptRefusal.CallWindowClosed)));
            Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.AwaitingReason));
        }
    }

    [Test]
    public async Task ACallWithoutReasoningIsRefusedWithoutEchoingTheText()
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            const string shortReasoning = "Gut feeling only";

            await PostOkAsync(trainee, $"/attempts/{attemptId}/call", new CallRequest(Decision.Shoot));

            using var response = await trainee.PostAsync(
                $"/attempts/{attemptId}/reasoning",
                new ReasoningRequest(shortReasoning));
            var body = await response.Content.ReadAsStringAsync();
            var stored = await StoredAsync(attemptId);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body, Does.Contain(nameof(AttemptRefusal.ReasoningTooShort)));
            Assert.That(body, Does.Not.Contain(shortReasoning));
            Assert.That(stored.State, Is.EqualTo(AttemptState.Reasoning));
            Assert.That(stored.Reasoning, Is.Null);
        }
    }

    [Test]
    public async Task ANoDecisionWithoutItsReasonIsRefused()
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(7));

            using var response = await trainee.PostAsync($"/attempts/{attemptId}/no-decision", new { });
            var problem = await ProblemAsync(response);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(problem.Extensions["field"]?.ToString(), Is.EqualTo("reason"));
            Assert.That((await StoredAsync(attemptId)).NoDecisionReason, Is.Null);
        }
    }

    [Test]
    public async Task ANoDecisionIsStoredWithItsReasonAndOtherText()
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(7));
            await PostOkAsync(
                trainee,
                $"/attempts/{attemptId}/no-decision",
                new NoDecisionRequest(NoDecisionReason.Other, "The screen glared."));

            var stored = await StoredAsync(attemptId);

            Assert.That(stored.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
            Assert.That(stored.NoDecisionReason, Is.EqualTo(NoDecisionReason.Other));
            Assert.That(stored.NoDecisionOtherText, Is.EqualTo("The screen glared."));
            Assert.That(stored.NoDecisionRecordedBySystem, Is.False);
            Assert.That(stored.Reasoning, Is.Null);
        }
    }
}
