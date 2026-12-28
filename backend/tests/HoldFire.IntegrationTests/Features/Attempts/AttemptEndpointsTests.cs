using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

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

    private async Task<(TraineeClient Trainee, Guid AttemptId)> ImageHiddenAsync()
    {
        var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee, scheduling.Id);

        using var ready = await trainee.PostAsync($"/attempts/{attemptId}/ready");
        var imageUrl = (await ready.Content.ReadFromJsonAsync<ReadyResponse>(TraineeClient.Json))!.ImageUrl;
        using var image = await trainee.GetAsync(imageUrl);

        image.EnsureSuccessStatusCode();
        factory.Clock.Advance(AttemptRules.RenderGrace + TimeSpan.FromMilliseconds(DisplayTimeMs));

        return (trainee, attemptId);
    }

    private static async Task<Attempt> StoredAsync(Guid attemptId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Attempts.SingleAsync(a => a.Id == attemptId);
    }

    private static async Task<int> CountAttemptsAsync(Guid accountId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Attempts.CountAsync(a => a.AccountId == accountId);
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
    public async Task StartingWhileAnAttemptAtTheSchedulingIsRunningIsRefused()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var runningId = await StartAsync(trainee, scheduling.Id);

        using var response = await trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");
        var problem = await ProblemAsync(response);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(problem.Extensions["code"]?.ToString(), Is.EqualTo("AttemptAlreadyRunning"));
        Assert.That((await StoredAsync(runningId)).State, Is.EqualTo(AttemptState.Reading));
        Assert.That(await CountAttemptsAsync(trainee.AccountId), Is.EqualTo(1));
    }

    [Test]
    public async Task TwoStartsAtTheSameTimeRecordOnlyOneAttempt()
    {
        using var trainee = await AcknowledgedTraineeAsync();

        var responses = await Task.WhenAll(
            Enumerable
                .Range(0, 8)
                .Select(_ => trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts")));

        try
        {
            Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.Created), Is.EqualTo(1));
            Assert.That(responses.Count(r => r.StatusCode == HttpStatusCode.Conflict), Is.EqualTo(7));
            Assert.That(await CountAttemptsAsync(trainee.AccountId), Is.EqualTo(1));
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Test]
    public async Task AnIdleAttemptIsAbandonedSoTheTraineeCanStartOver()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var idleId = await StartAsync(trainee, scheduling.Id);

        factory.Clock.Advance(AttemptRules.InactivityLimit + TimeSpan.FromSeconds(1));

        using var response = await trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        Assert.That((await StoredAsync(idleId)).State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That(await CountAttemptsAsync(trainee.AccountId), Is.EqualTo(2));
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
    public async Task ReasoningWithAnInvalidCharacterIsRefusedAsABadRequest()
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            await PostOkAsync(trainee, $"/attempts/{attemptId}/call", new CallRequest(Decision.Shoot));

            using var response = await trainee.PostAsync(
                $"/attempts/{attemptId}/reasoning",
                new ReasoningRequest(ValidReasoning + "\0"));
            var problem = await ProblemAsync(response);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(problem.Extensions["code"]?.ToString(), Is.EqualTo(nameof(AttemptRefusal.InvalidText)));
            Assert.That((await StoredAsync(attemptId)).Reasoning, Is.Null);
        }
    }

    [Test]
    public async Task ANoDecisionWithInvalidOtherTextIsRefusedAsABadRequest()
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(7));

            using var response = await trainee.PostAsync(
                $"/attempts/{attemptId}/no-decision",
                new NoDecisionRequest(NoDecisionReason.Other, "Glare \0"));
            var problem = await ProblemAsync(response);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(problem.Extensions["code"]?.ToString(), Is.EqualTo(nameof(AttemptRefusal.InvalidText)));
            Assert.That((await StoredAsync(attemptId)).NoDecisionReason, Is.Null);
        }
    }

    [Test]
    public async Task ACallWithANumericDecisionIsRefused(
        [Values(99, 1, "99", "1")] object decision)
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            using var response = await trainee.PostAsync($"/attempts/{attemptId}/call", new { decision });

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That((await StoredAsync(attemptId)).Decision, Is.Null);
        }
    }

    [Test]
    public async Task ANoDecisionWithANumericReasonIsRefused(
        [Values(42, 1, "42", "1")] object reason)
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            factory.Clock.Advance(TimeSpan.FromSeconds(7));

            using var response = await trainee.PostAsync($"/attempts/{attemptId}/no-decision", new { reason });

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That((await StoredAsync(attemptId)).NoDecisionReason, Is.Null);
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

    private async Task<(TraineeClient Trainee, Guid AttemptId)> ImageServedAsync()
    {
        var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee, scheduling.Id);

        using var ready = await trainee.PostAsync($"/attempts/{attemptId}/ready");
        var imageUrl = (await ready.Content.ReadFromJsonAsync<ReadyResponse>(TraineeClient.Json))!.ImageUrl;
        using var image = await trainee.GetAsync(imageUrl);

        image.EnsureSuccessStatusCode();

        return (trainee, attemptId);
    }

    [Test]
    public async Task ARenderReportStartsTheDisplayTimeWhenItArrives()
    {
        var (trainee, attemptId) = await ImageServedAsync();

        using (trainee)
        {
            factory.Clock.Advance(TimeSpan.FromMilliseconds(300));

            using var response = await trainee.PostAsync($"/attempts/{attemptId}/rendered");
            var stored = await StoredAsync(attemptId);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(stored.State, Is.EqualTo(AttemptState.ImageShown));
            Assert.That(stored.ImageShownAt, Is.EqualTo(Now));
            Assert.That(stored.ImageHiddenAt, Is.EqualTo(Now.AddMilliseconds(DisplayTimeMs)));
        }
    }

    [Test]
    public async Task ARenderReportAfterTheGraceIsRefusedAndTheGraceStartedTheDisplayTime()
    {
        var (trainee, attemptId) = await ImageServedAsync();

        using (trainee)
        {
            var served = Now;

            factory.Clock.Advance(AttemptRules.RenderGrace + TimeSpan.FromMilliseconds(1));

            using var response = await trainee.PostAsync($"/attempts/{attemptId}/rendered");
            var stored = await StoredAsync(attemptId);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That((await ProblemAsync(response)).Extensions["code"]?.ToString(), Is.EqualTo("OutOfOrder"));
            Assert.That(stored.ImageShownAt, Is.EqualTo(served + AttemptRules.RenderGrace));
        }
    }

    [Test]
    public async Task AnAttemptLeftAfterReadyIsStoredAsAbandoned()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee, scheduling.Id);

        await PostOkAsync(trainee, $"/attempts/{attemptId}/ready");

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/left");
        var stored = await StoredAsync(attemptId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(stored.State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That(stored.EndedAt, Is.EqualTo(Now));
    }

    [Test]
    public async Task ATimedOutAttemptIsStoredAsADistractionNoDecisionWithoutAPageReport()
    {
        var (trainee, attemptId) = await ImageHiddenAsync();

        using (trainee)
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(20));

            using var response = await trainee.GetAsync($"/attempts/{attemptId}");
            var view = (await response.Content.ReadFromJsonAsync<AttemptView>(TraineeClient.Json))!;
            var stored = await StoredAsync(attemptId);

            Assert.That(view.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
            Assert.That(stored.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
            Assert.That(stored.NoDecisionReason, Is.EqualTo(NoDecisionReason.Distraction));
            Assert.That(stored.NoDecisionRecordedBySystem, Is.True);
        }
    }

    [Test]
    public async Task EndingTheSessionAbandonsItsAttemptAndRefusesTheSessionAfterwards()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(trainee, scheduling.Id);

        await PostOkAsync(trainee, $"/attempts/{attemptId}/ready");
        await PostOkAsync(trainee, "/session/sign-out");

        using var response = await trainee.PostAsync($"/attempts/{attemptId}/activity");

        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task AFailureWhileEndingTheSessionLeavesTheSessionAndItsAttemptsAlone()
    {
        var failure = new FailAttemptUpdates();

        using var failing = new HoldFireApiFactory(configureServices: services => services.ConfigureDbContext<HoldFireDbContext>(options => options.AddInterceptors(failure)));
        using var trainee = await TraineeClient.SignInAsync(failing);

        await PostOkAsync(trainee, "/me/disclaimer");

        var attemptId = await StartAsync(trainee, scheduling.Id);

        failure.Armed = true;

        using var response = await trainee.PostAsync("/session/sign-out");

        failure.Armed = false;

        using var afterwards = await trainee.PostAsync($"/attempts/{attemptId}/activity");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Reading));
        Assert.That(afterwards.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task AnotherAccountCannotSeeOrActOnTheAttempt()
    {
        using var owner = await AcknowledgedTraineeAsync();
        using var other = await AcknowledgedTraineeAsync();
        var attemptId = await StartAsync(owner, scheduling.Id);

        using var read = await other.GetAsync($"/attempts/{attemptId}");
        using var ready = await other.PostAsync($"/attempts/{attemptId}/ready");

        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(ready.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Reading));
    }

    [Test]
    public async Task TheOwnerCannotActOnTheAttemptFromAnotherSession()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        using var otherSession = await TraineeClient.SignInAsync(factory, trainee.AccountId);
        var attemptId = await StartAsync(trainee, scheduling.Id);

        using var response = await otherSession.PostAsync($"/attempts/{attemptId}/ready");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.Reading));
    }

    private sealed class FailAttemptUpdates : DbCommandInterceptor
    {
        public bool Armed { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Fail(command);

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Fail(command);

            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        private void Fail(DbCommand command)
        {
            if (Armed && command.CommandText.StartsWith("UPDATE attempts", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The database failed while abandoning attempts.");
            }
        }
    }

    [Test]
    public async Task AStartAfterTheAttemptWasSubmittedOrAbandonedIsAccepted()
    {
        using var trainee = await AcknowledgedTraineeAsync();
        var firstId = await StartAsync(trainee, scheduling.Id);

        await PostOkAsync(trainee, $"/attempts/{firstId}/ready");
        await PostOkAsync(trainee, $"/attempts/{firstId}/left");

        var secondId = await StartAsync(trainee, scheduling.Id);

        await PostOkAsync(trainee, $"/attempts/{secondId}/ready");
        await PostOkAsync(trainee, $"/attempts/{secondId}/left");

        using var response = await trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }
}
