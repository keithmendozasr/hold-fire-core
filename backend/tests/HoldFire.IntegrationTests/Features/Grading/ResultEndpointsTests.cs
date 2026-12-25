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

    [Test]
    public async Task AGradedResultHasOnlyWhatTheTraineeMaySee()
    {
        using var trainee = await run.SignInAsync();
        var attemptId = await run.SubmitAsync(trainee);
        using var response = await trainee.GetAsync($"/attempts/{attemptId}/result");
        var body = await response.Content.ReadAsStringAsync();
        var result = await ReadAsync(response);

        Assert.That(result.GradingStatus, Is.EqualTo(GradingStatus.Graded));
        Assert.That(result.Decision, Is.EqualTo(Decision.NoShoot));
        Assert.That(result.Score, Is.EqualTo(FakeGraderClient.Score));
        Assert.That(result.Feedback, Is.EqualTo(FakeGraderClient.Feedback));
        Assert.That(result.CanRetryGrading, Is.False);
        Assert.That(body, Does.Not.Contain("the hands").And.Not.Contain("the exit"));
        Assert.That(body, Does.Not.Contain(factory.Grader.ModelId).And.Not.Contain(TestPrompts.Active.Id.ToString()));
    }

    [Test]
    public async Task TheOwnerReachesTheResultAndItsImageFromANewSession()
    {
        using var trainee = await run.SignInAsync();
        var attemptId = await run.SubmitAsync(trainee);
        using var laterSession = await TraineeClient.SignInAsync(factory, trainee.AccountId);
        var result = await ResultAsync(laterSession, attemptId);
        using var image = await laterSession.GetAsync(result.ImageUrl);

        Assert.That(await image.Content.ReadAsByteArrayAsync(), Is.EqualTo(FakeMediaStore.Image));
        Assert.That(image.Headers.CacheControl?.NoStore, Is.True);
    }

    [Test]
    public async Task ANotGradedAttemptCanBeGradedAgainWithoutRedoingTheScenario()
    {
        using var trainee = await run.SignInAsync();
        var attemptId = await NotGradedAsync(trainee);
        var before = await ResultAsync(trainee, attemptId);

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/grading");
        var after = await ReadAsync(response);

        Assert.That(before.GradingStatus, Is.EqualTo(GradingStatus.NotGraded));
        Assert.That(before.CanRetryGrading, Is.True);
        Assert.That(after.GradingStatus, Is.EqualTo(GradingStatus.Graded));
        Assert.That(after.Score, Is.EqualTo(FakeGraderClient.Score));
    }

    [Test]
    public async Task AGradedAttemptCannotBeGradedAgain()
    {
        using var trainee = await run.SignInAsync();
        var attemptId = await run.SubmitAsync(trainee);
        using var response = await trainee.PostAsync($"/attempts/{attemptId}/grading");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await RefusalAsync(response), Is.EqualTo("GradingNotRetryable"));
        Assert.That(factory.Grader.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task AFourthRetryInADayIsRefused()
    {
        using var trainee = await run.SignInAsync();
        var attemptId = await NotGradedAsync(trainee);

        for (var retry = 1; retry <= GradingRules.TraineeRetriesPerDay; retry++)
        {
            factory.Grader.EnqueueFailedRun();

            using var allowed = await trainee.PostAsync($"/attempts/{attemptId}/grading");

            Assert.That((await ReadAsync(allowed)).CanRetryGrading, Is.EqualTo(retry < GradingRules.TraineeRetriesPerDay));
        }

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/grading");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That(await RefusalAsync(response), Is.EqualTo("GradingRetryLimitReached"));
    }

    [Test]
    public async Task TwoRetriesAtTheSameTimeStartOneRun()
    {
        using var trainee = await run.SignInAsync();
        var attemptId = await NotGradedAsync(trainee);
        var answer = new TaskCompletionSource<GraderReply>();

        factory.Grader.Enqueue(token => answer.Task.WaitAsync(token));

        var retries = Enumerable
            .Range(0, 4)
            .Select(_ => trainee.PostAsync($"/attempts/{attemptId}/grading"))
            .ToList();

        // The one that got through waits for the answer, so the others are the first to come back.
        var refused = new List<HttpResponseMessage>();

        while (refused.Count < 3)
        {
            var done = await Task.WhenAny(retries);

            retries.Remove(done);
            refused.Add(await done);
        }

        answer.SetResult(FakeGraderClient.Valid(GraderTask.Grade));

        using var response = await retries.Single();
        await using var database = PostgresDatabase.CreateContext();
        var runs = await database.GradingRuns.CountAsync(r => r.AttemptId == attemptId && r.Trigger == GradingTrigger.TraineeRetry);

        Assert.That(refused.Select(r => r.StatusCode), Is.All.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await ReadAsync(response)).GradingStatus, Is.EqualTo(GradingStatus.Graded));
        Assert.That(runs, Is.EqualTo(1));

        refused.ForEach(r => r.Dispose());
    }

    [Test]
    public async Task AnotherTraineeCannotReadOrRetryTheResult()
    {
        using var owner = await run.SignInAsync();
        using var other = await run.SignInAsync();
        var attemptId = await NotGradedAsync(owner);

        factory.Grader.Reset();

        using var result = await other.GetAsync($"/attempts/{attemptId}/result");
        using var image = await other.GetAsync($"/attempts/{attemptId}/result/image");
        using var retry = await other.PostAsync($"/attempts/{attemptId}/grading");

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(image.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(factory.Grader.Requests, Is.Empty);
    }

    [Test]
    public async Task ThereIsNoResultOrImageBeforeSubmitOrOnceAbandoned()
    {
        using var trainee = await run.SignInAsync();
        var attemptId = await run.CallAsync(trainee, Decision.NoShoot);

        Assert.That(await StatusesAsync(trainee, attemptId), Is.All.EqualTo(HttpStatusCode.NotFound));

        factory.Clock.Advance(AttemptRules.InactivityLimit);

        using var idle = await trainee.GetAsync($"/attempts/{attemptId}");

        Assert.That((await ScenarioRun.StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That(await StatusesAsync(trainee, attemptId), Is.All.EqualTo(HttpStatusCode.NotFound));
    }

    private static async Task<HttpStatusCode[]> StatusesAsync(
        TraineeClient trainee,
        Guid attemptId)
    {
        using var result = await trainee.GetAsync($"/attempts/{attemptId}/result");
        using var image = await trainee.GetAsync($"/attempts/{attemptId}/result/image");

        return [result.StatusCode, image.StatusCode];
    }
}
