using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.SignIn;

/// <summary>PRD 0002 T3 and T6: sign-in with a passkey, and the choice an admin makes after it.</summary>
[TestFixture]
public class PasskeySignInTests
{
    private HoldFireApiFactory factory = null!;

    private TestAccounts accounts = null!;

    private HttpClient anyone = null!;

    [OneTimeSetUp]
    public void StartApi()
    {
        factory = new HoldFireApiFactory();
        accounts = new TestAccounts(factory);
        anyone = factory.CreateClient();
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        anyone.Dispose();
        factory.Dispose();
    }

    private async Task<PasskeyPrompt> BeginAsync()
    {
        using var response = await anyone.PostAsync("/sign-in/passkey/options", null);

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<PasskeyPrompt>())!;
    }

    private async Task<HttpStatusCode> StatusOfSignInAsync(PasskeyAnswer answer)
    {
        using var response = await anyone.PostAsJsonAsync("/sign-in/passkey", answer);

        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> StatusOfAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;

        return response.StatusCode;
    }

    [Test]
    public async Task AnAdminsSessionOpensNothingUntilTheyChoose()
    {
        using var admin = await accounts.SignInNewAdminAsync(mode: null);

        var session = await (await admin.GetAsync("/session")).Content.ReadFromJsonAsync<SessionView>(SessionClient.Json);

        Assert.That(session!.Mode, Is.Null);
        Assert.That(await StatusOfAsync(admin.GetAsync("/library")), Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(await StatusOfAsync(admin.GetAsync("/me/passkeys")), Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [TestCase(SessionMode.Admin, HttpStatusCode.Forbidden, HttpStatusCode.OK)]
    [TestCase(SessionMode.Trainee, HttpStatusCode.OK, HttpStatusCode.Forbidden)]
    public async Task AnAdminTrainsOrAdministersButNotBothInOneSession(
        SessionMode mode,
        HttpStatusCode training,
        HttpStatusCode ownPasskeys)
    {
        using var admin = await accounts.SignInNewAdminAsync(mode: mode);

        var other = mode == SessionMode.Admin ? SessionMode.Trainee : SessionMode.Admin;

        Assert.That(await StatusOfAsync(admin.PostAsync("/session/mode", new ChooseModeRequest(other))), Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await StatusOfAsync(admin.GetAsync("/library")), Is.EqualTo(training));
        Assert.That(await StatusOfAsync(admin.GetAsync("/me/passkeys")), Is.EqualTo(ownPasskeys));
    }

    [Test]
    public async Task ATraineesSessionCannotBecomeAnAdminSession()
    {
        using var trainee = await accounts.SignInWithLinkAsync(await accounts.CreateAsync());

        Assert.That(
            await StatusOfAsync(trainee.PostAsync("/session/mode", new ChooseModeRequest(SessionMode.Admin))),
            Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task AnAnswerSignsInOnce()
    {
        var admin = await accounts.CreateAsync(AccountRole.Admin);
        var passkey = await accounts.SetUpPasskeyAsync(admin);
        var answer = passkey.SignIn(await BeginAsync());

        Assert.That(await StatusOfSignInAsync(answer), Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await StatusOfSignInAsync(answer), Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task AnAnswerAfterFiveMinutesIsRefused()
    {
        var admin = await accounts.CreateAsync(AccountRole.Admin);
        var passkey = await accounts.SetUpPasskeyAsync(admin);
        var answer = passkey.SignIn(await BeginAsync());

        factory.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.That(await StatusOfSignInAsync(answer), Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task ADisabledAccountCannotSignInWithItsPasskey()
    {
        var admin = await accounts.CreateAsync(AccountRole.Admin);
        var passkey = await accounts.SetUpPasskeyAsync(admin);

        await using var database = PostgresDatabase.CreateContext();

        await database.Accounts
            .Where(account => account.Id == admin.Id)
            .ExecuteUpdateAsync(update => update.SetProperty(account => account.Status, AccountStatus.Disabled));

        Assert.That(await StatusOfSignInAsync(passkey.SignIn(await BeginAsync())), Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await database.Sessions.AnyAsync(session => session.AccountId == admin.Id), Is.False);
    }

    [Test]
    public async Task AnAdminSessionEndsAfterAnHourWithoutUse()
    {
        using var admin = await accounts.SignInNewAdminAsync();

        factory.Clock.Advance(SessionRules.AdminIdleLimit - TimeSpan.FromSeconds(1));

        Assert.That(await StatusOfAsync(admin.GetAsync("/session")), Is.EqualTo(HttpStatusCode.OK));

        factory.Clock.Advance(SessionRules.AdminIdleLimit);

        Assert.That(await StatusOfAsync(admin.GetAsync("/session")), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task AnAdminSessionEndsAfterFourHoursInUse()
    {
        using var admin = await accounts.SignInNewAdminAsync();

        for (var used = TimeSpan.FromMinutes(30); used < SessionRules.AdminMaxLength; used += TimeSpan.FromMinutes(30))
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(30));

            Assert.That(await StatusOfAsync(admin.GetAsync("/session")), Is.EqualTo(HttpStatusCode.OK));
        }

        factory.Clock.Advance(TimeSpan.FromMinutes(30));

        Assert.That(await StatusOfAsync(admin.GetAsync("/session")), Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
