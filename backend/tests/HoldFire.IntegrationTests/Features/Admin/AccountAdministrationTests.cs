using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Admin;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using HoldFire.Api.Infrastructure.Email;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Admin;

/// <summary>PRD 0002 T3: what an admin's change does to the account, its sessions and its links. This fixture's dates are in 2035.</summary>
[TestFixture]
public class AccountAdministrationTests
{
    private HoldFireApiFactory factory = null!;

    private TestAccounts accounts = null!;

    private HttpClient anyone = null!;

    private Scheduling scheduling = null!;

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2035, 3, 1, 15, 0, 0, TimeSpan.Zero));
        accounts = new TestAccounts(factory);
        anyone = factory.CreateClient();
        scheduling = await TestScenarios.CreateAsync(new DateOnly(2035, 2, 1));
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        anyone.Dispose();
        factory.Dispose();
    }

    private static async Task<HttpStatusCode> StatusOfAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;

        return response.StatusCode;
    }

    private static async Task<AccountChangeView> ChangeAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());

        return (await response.Content.ReadFromJsonAsync<AccountChangeView>(SessionClient.Json))!;
    }

    private static async Task<int> PasskeysOfAsync(Guid accountId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Passkeys.CountAsync(passkey => passkey.AccountId == accountId);
    }

    [Test]
    public async Task ANewTraineeIsInvitedAndSignsIn()
    {
        var email = $"new-{Guid.NewGuid():N}@example.com";

        using var admin = await accounts.SignInNewAdminAsync();

        var created = await ChangeAsync(admin.PostAsync("/admin/accounts", new CreateAccountRequest($" {email.ToUpperInvariant()}", AccountRole.Trainee)));

        using var accepted = await anyone.PostAsJsonAsync(
            "/invitations/accept",
            new AcceptInvitationRequest(factory.Email.LastTokenTo(email), "New Trainee"));

        Assert.That(created.EmailSent, Is.True);
        Assert.That((created.Account.Email, created.Account.IsSetUp), Is.EqualTo((email, false)));
        Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task AnAddressCanHaveOnlyOneAccount()
    {
        var existing = await accounts.CreateAsync();

        using var admin = await accounts.SignInNewAdminAsync();

        Assert.That(
            await StatusOfAsync(admin.PostAsync("/admin/accounts", new CreateAccountRequest(existing.Email, AccountRole.Trainee))),
            Is.EqualTo(HttpStatusCode.Conflict));
    }

    [Test]
    public async Task AnUnsentInvitationIsReportedAndCanBeSentAgain()
    {
        using var failing = new HoldFireApiFactory();
        using var admin = await new TestAccounts(failing).SignInNewAdminAsync();

        var email = $"new-{Guid.NewGuid():N}@example.com";

        failing.Email.Failing = true;

        var created = await ChangeAsync(admin.PostAsync("/admin/accounts", new CreateAccountRequest(email, AccountRole.Trainee)));

        failing.Email.Failing = false;

        var resent = await ChangeAsync(admin.PostAsync($"/admin/accounts/{created.Account.Id}/invitation"));

        Assert.That((created.EmailSent, resent.EmailSent), Is.EqualTo((false, true)));
        Assert.That(failing.Email.To(email).Last().Kind, Is.EqualTo(EmailKind.Invitation));
    }
}
