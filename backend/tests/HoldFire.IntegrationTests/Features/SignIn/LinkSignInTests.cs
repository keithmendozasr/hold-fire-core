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
}
