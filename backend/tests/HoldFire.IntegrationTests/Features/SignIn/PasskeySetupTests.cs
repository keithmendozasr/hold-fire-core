using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.SignIn;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.SignIn;

/// <summary>PRD 0002 T3: an admin registers a passkey with their invitation or a setup link.</summary>
[TestFixture]
public class PasskeySetupTests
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

    private async Task<PasskeyPrompt> BeginAsync(string token)
    {
        using var response = await anyone.PostAsJsonAsync("/passkey-setup/options", new PasskeySetupOptionsRequest(token));

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<PasskeyPrompt>())!;
    }

    private Task<HttpResponseMessage> RegisterAsync(
        string token,
        PasskeyAnswer answer,
        string? name = "Test Admin") =>
        anyone.PostAsJsonAsync("/passkey-setup", new PasskeySetupRequest(token, name, answer.ChallengeId, answer.Credential));

    private static async Task<int> PasskeysOfAsync(Account account)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Passkeys.CountAsync(passkey => passkey.AccountId == account.Id);
    }

    [Test]
    public async Task AnInvitationNamesTheAdminAndAddsTheirPasskeyButStartsNoSession()
    {
        var admin = await accounts.CreateAsync(AccountRole.Admin, setUp: false);
        var token = await accounts.IssueLinkAsync(admin, LinkPurpose.Invitation);
        var passkey = new SoftwarePasskey();

        using var response = await RegisterAsync(token, passkey.Register(await BeginAsync(token)), " Sam Admin ");
        using var session = await accounts.SignInWithPasskeyAsync(admin, passkey);

        var stored = await TestAccounts.StoredAsync(admin.Id);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(response.Headers.Contains("Set-Cookie"), Is.False);
        Assert.That(stored.Name, Is.EqualTo("Sam Admin"));
        Assert.That(stored.SetUpAt, Is.EqualTo(factory.Clock.GetUtcNow()));
    }

    [Test]
    public async Task ThePromptAsksForAVerifiedUserAndAPasskeyTheDeviceCanFindByItself()
    {
        var admin = await accounts.CreateAsync(AccountRole.Admin);
        var options = (await BeginAsync(await accounts.IssueLinkAsync(admin, LinkPurpose.PasskeySetup))).Options;
        var selection = options.GetProperty("authenticatorSelection");

        Assert.That(options.GetProperty("rp").GetProperty("id").GetString(), Is.EqualTo("holdfire.app"));
        Assert.That(selection.GetProperty("userVerification").GetString(), Is.EqualTo("required"));
        Assert.That(selection.GetProperty("residentKey").GetString(), Is.EqualTo("required"));
    }

    [Test]
    public async Task ARefusedPasskeyLeavesTheLinkUsableAndAnAcceptedOneUsesItUp()
    {
        var admin = await accounts.CreateAsync(AccountRole.Admin);
        var token = await accounts.IssueLinkAsync(admin, LinkPurpose.PasskeySetup);
        var elsewhere = new SoftwarePasskey { Origin = "https://holdfire.app.example.com" };

        using var refused = await RegisterAsync(token, elsewhere.Register(await BeginAsync(token)));

        var first = await BeginAsync(token);
        var second = await BeginAsync(token);

        using var accepted = await RegisterAsync(token, new SoftwarePasskey().Register(first));
        using var again = await RegisterAsync(token, new SoftwarePasskey().Register(second));

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.Gone));
        Assert.That(await PasskeysOfAsync(admin), Is.EqualTo(1));
    }

    [TestCase(LinkPurpose.Invitation)]
    [TestCase(LinkPurpose.PasskeySetup)]
    public async Task AnAdminsLinkStopsWorkingAfterThirtyMinutes(LinkPurpose purpose)
    {
        var admin = await accounts.CreateAsync(AccountRole.Admin, setUp: purpose == LinkPurpose.PasskeySetup);
        var token = await accounts.IssueLinkAsync(admin, purpose);

        factory.Clock.Advance(TimeSpan.FromMinutes(30) - TimeSpan.FromSeconds(1));

        var prompt = await BeginAsync(token);

        factory.Clock.Advance(TimeSpan.FromSeconds(1));

        using var response = await RegisterAsync(token, new SoftwarePasskey().Register(prompt));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Gone));
        Assert.That(await PasskeysOfAsync(admin), Is.Zero);
    }

    [Test]
    public async Task APromptMadeForOneAccountAddsNoPasskeyToAnother()
    {
        var one = await accounts.CreateAsync(AccountRole.Admin);
        var other = await accounts.CreateAsync(AccountRole.Admin);
        var prompt = await BeginAsync(await accounts.IssueLinkAsync(one, LinkPurpose.PasskeySetup));

        using var response = await RegisterAsync(
            await accounts.IssueLinkAsync(other, LinkPurpose.PasskeySetup),
            new SoftwarePasskey().Register(prompt));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await PasskeysOfAsync(other), Is.Zero);
    }
}
