using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.SignIn;

/// <summary>PRD 0002 T3 and T6: what an invitation and a sign-in link do, and when they stop working.</summary>
[TestFixture]
public class LinkSignInTests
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

    /// <summary>Uses a link the way its page does.</summary>
    private Task<HttpResponseMessage> UseAsync(
        LinkPurpose purpose,
        string token) =>
        purpose == LinkPurpose.Invitation
            ? anyone.PostAsJsonAsync("/invitations/accept", new AcceptInvitationRequest(token, "Test Person"))
            : anyone.PostAsJsonAsync("/sign-in/link", new LinkSignInRequest(token));

    private async Task<HttpStatusCode> StatusOfUseAsync(
        LinkPurpose purpose,
        string token)
    {
        using var response = await UseAsync(purpose, token);

        return response.StatusCode;
    }

    [Test]
    public async Task AnInvitationSetsUpTheAccountAndSignsTheTraineeIn()
    {
        var account = await accounts.CreateAsync(setUp: false);
        var token = await accounts.IssueLinkAsync(account, LinkPurpose.Invitation);

        using var response = await anyone.PostAsJsonAsync("/invitations/accept", new AcceptInvitationRequest(token, "  Jo Trainee "));
        using var trainee = SessionClient.FromSignIn(factory, response, account.Id);
        using var library = await trainee.GetAsync("/library");

        var session = (await response.Content.ReadFromJsonAsync<SessionView>(SessionClient.Json))!;
        var stored = await TestAccounts.StoredAsync(account.Id);

        Assert.That(session, Is.EqualTo(new SessionView(
            account.Id,
            "Jo Trainee",
            account.Email,
            AccountRole.Trainee,
            SessionMode.Trainee,
            CanReadReasoning: false)));
        Assert.That(stored.SetUpAt, Is.EqualTo(factory.Clock.GetUtcNow()));
        Assert.That(library.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("Two\nlines")]
    public async Task ARefusedNameDoesNotUseUpTheInvitation(string name)
    {
        var account = await accounts.CreateAsync(setUp: false);
        var token = await accounts.IssueLinkAsync(account, LinkPurpose.Invitation);

        using var refused = await anyone.PostAsJsonAsync("/invitations/accept", new AcceptInvitationRequest(token, name));

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await StatusOfUseAsync(LinkPurpose.Invitation, token), Is.EqualTo(HttpStatusCode.OK));
    }

    [TestCase(LinkPurpose.Invitation)]
    [TestCase(LinkPurpose.SignIn)]
    public async Task ALinkWorksOnceEvenWhenUsedTwiceAtTheSameMoment(LinkPurpose purpose)
    {
        var account = await accounts.CreateAsync(setUp: purpose == LinkPurpose.SignIn);
        var token = await accounts.IssueLinkAsync(account, purpose);
        var together = await Task.WhenAll(
            StatusOfUseAsync(purpose, token),
            StatusOfUseAsync(purpose, token));

        Assert.That(together, Is.EquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Gone }));
        Assert.That(await StatusOfUseAsync(purpose, token), Is.EqualTo(HttpStatusCode.Gone));
    }

    [TestCase(LinkPurpose.Invitation, 48 * 60)]
    [TestCase(LinkPurpose.SignIn, 10)]
    public async Task ALinkStopsWorkingWhenItExpires(
        LinkPurpose purpose,
        int minutes)
    {
        var lifetime = TimeSpan.FromMinutes(minutes);
        var early = await accounts.CreateAsync(setUp: purpose == LinkPurpose.SignIn);
        var late = await accounts.CreateAsync(setUp: purpose == LinkPurpose.SignIn);
        var earlyToken = await accounts.IssueLinkAsync(early, purpose);
        var lateToken = await accounts.IssueLinkAsync(late, purpose);

        factory.Clock.Advance(lifetime - TimeSpan.FromSeconds(1));

        Assert.That(await StatusOfUseAsync(purpose, earlyToken), Is.EqualTo(HttpStatusCode.OK));

        factory.Clock.Advance(TimeSpan.FromSeconds(1));

        Assert.That(await StatusOfUseAsync(purpose, lateToken), Is.EqualTo(HttpStatusCode.Gone));
    }

    [Test]
    public async Task ANewLinkCancelsTheEarlierOne()
    {
        var account = await accounts.CreateAsync();
        var earlier = await accounts.IssueLinkAsync(account, LinkPurpose.SignIn);
        var newer = await accounts.IssueLinkAsync(account, LinkPurpose.SignIn);

        Assert.That(await StatusOfUseAsync(LinkPurpose.SignIn, earlier), Is.EqualTo(HttpStatusCode.Gone));
        Assert.That(await StatusOfUseAsync(LinkPurpose.SignIn, newer), Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task ALinkWorksOnlyForWhatItWasMadeFor()
    {
        var account = await accounts.CreateAsync(setUp: false);
        var token = await accounts.IssueLinkAsync(account, LinkPurpose.Invitation);

        Assert.That(await StatusOfUseAsync(LinkPurpose.SignIn, token), Is.EqualTo(HttpStatusCode.Gone));
    }

    [Test]
    public async Task AnAdminsInvitationNeverStartsASession()
    {
        var admin = await accounts.CreateAsync(AccountRole.Admin, setUp: false);
        var token = await accounts.IssueLinkAsync(admin, LinkPurpose.Invitation);

        Assert.That(await StatusOfUseAsync(LinkPurpose.Invitation, token), Is.EqualTo(HttpStatusCode.Gone));
        Assert.That((await TestAccounts.StoredAsync(admin.Id)).SetUpAt, Is.Null);
    }

    [Test]
    public async Task ADisabledAccountCannotSignInWithALinkItAlreadyHas()
    {
        var account = await accounts.CreateAsync(status: AccountStatus.Disabled);
        var token = await accounts.IssueLinkAsync(account, LinkPurpose.SignIn);

        await using var database = PostgresDatabase.CreateContext();

        Assert.That(await StatusOfUseAsync(LinkPurpose.SignIn, token), Is.EqualTo(HttpStatusCode.Gone));
        Assert.That(await database.Sessions.AnyAsync(session => session.AccountId == account.Id), Is.False);
    }
}
