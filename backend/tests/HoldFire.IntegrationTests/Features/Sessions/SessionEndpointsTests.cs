using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Health;
using HoldFire.Api.Features.Sessions;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HoldFire.IntegrationTests.Features.Sessions;

/// <summary>PRD 0002 T3 and T6: which requests need a session, and when a trainee's ends. This fixture's dates are in 2034.</summary>
[TestFixture]
public class SessionEndpointsTests
{
    private HoldFireApiFactory factory = null!;

    private Scheduling scheduling = null!;

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2034, 3, 1, 15, 0, 0, TimeSpan.Zero));
        scheduling = await TestScenarios.CreateAsync(new DateOnly(2034, 2, 1));
    }

    [OneTimeTearDown]
    public void StopApi() => factory.Dispose();

    private static async Task<HttpStatusCode> UseAsync(SessionClient client)
    {
        using var response = await client.GetAsync("/session");

        return response.StatusCode;
    }

    /// <summary>Uses the session often enough that only its maximum length can end it.</summary>
    private async Task KeepUsingAsync(
        SessionClient client,
        TimeSpan duration)
    {
        var step = TimeSpan.FromMinutes(30);

        for (var used = TimeSpan.Zero; used < duration; used += step)
        {
            factory.Clock.Advance(step);

            Assert.That(await UseAsync(client), Is.EqualTo(HttpStatusCode.OK));
        }
    }

    [Test]
    public void OnlyTheListedEndpointsAreOpenToAnyone()
    {
        string[] open =
        [
            HealthEndpoints.LivePath,
            HealthEndpoints.ReadyPath,
            "/dev/sign-in",
            "/invitations/accept",
            "/passkey-setup",
            "/passkey-setup/options",
            "/sign-in/link",
            "/sign-in/links",
            "/sign-in/passkey",
            "/sign-in/passkey/options",
        ];

        var anonymous = factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.RoutePattern.RawText!.TrimEnd('/'));

        Assert.That(anonymous, Is.EquivalentTo(open));
    }

    [Test]
    public async Task AnEndpointThatNamesNoPolicyStillNeedsASession()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/session");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ATraineeSessionEndsAfterSixHoursWithoutUse()
    {
        using var trainee = await SessionClient.SignInAsync(factory);

        factory.Clock.Advance(SessionRules.TraineeIdleLimit - TimeSpan.FromSeconds(1));

        Assert.That(await UseAsync(trainee), Is.EqualTo(HttpStatusCode.OK));

        factory.Clock.Advance(SessionRules.TraineeIdleLimit);

        Assert.That(await UseAsync(trainee), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ATraineeSessionEndsAfterTwelveHoursInUseAndAbandonsItsAttempt()
    {
        using var trainee = await new ScenarioRun(factory, scheduling).SignInAsync();

        await KeepUsingAsync(trainee, SessionRules.TraineeMaxLength - TimeSpan.FromMinutes(30));
        factory.Clock.Advance(TimeSpan.FromMinutes(29));

        using var start = await trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");
        var attempt = (await start.Content.ReadFromJsonAsync<StartedAttempt>(SessionClient.Json))!;

        factory.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.That(await UseAsync(trainee), Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await ScenarioRun.StoredAsync(attempt.Id)).State, Is.EqualTo(AttemptState.Abandoned));
    }

    [Test]
    public async Task AnAttemptDoesNotStartOnASessionThatIsEnding()
    {
        using var trainee = await new ScenarioRun(factory, scheduling).SignInAsync();
        await using var database = PostgresDatabase.CreateContext();
        await using var transaction = await database.Database.BeginTransactionAsync();

        await SessionEnder.EndAllAsync(database, trainee.AccountId, factory.Clock.GetUtcNow(), CancellationToken.None);

        var starting = trainee.PostAsync($"/schedulings/{scheduling.Id}/attempts");

        await PostgresDatabase.WaitUntilBlockingAsync(database);
        await transaction.CommitAsync();

        using var started = await starting.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.That(started.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(await database.Attempts.AnyAsync(attempt => attempt.AccountId == trainee.AccountId), Is.False);
    }
}
