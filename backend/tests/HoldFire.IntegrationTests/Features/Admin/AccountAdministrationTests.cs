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
    public async Task AnAdminCannotCreateAnAdminOrTouchOne()
    {
        var target = await accounts.CreateAsync(AccountRole.Admin);

        using var admin = await accounts.SignInNewAdminAsync();

        var create = new CreateAccountRequest($"new-{Guid.NewGuid():N}@holdfire.app", AccountRole.Admin);

        Assert.That(await StatusOfAsync(admin.PostAsync("/admin/accounts", create)), Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(await StatusOfAsync(admin.PostAsync($"/admin/accounts/{target.Id}/disable")), Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That((await TestAccounts.StoredAsync(target.Id)).Status, Is.EqualTo(AccountStatus.Active));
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

    [Test]
    public async Task DisablingEndsSessionsForGoodAndStillGradesASubmittedAttempt()
    {
        var account = await accounts.CreateAsync();
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<GraderReply>(TaskCreationOptions.RunContinuationsAsynchronously);

        factory.Grader.Enqueue(_ =>
        {
            asked.SetResult();

            return answer.Task;
        });

        using var admin = await accounts.SignInNewAdminAsync();
        using var trainee = await accounts.SignInWithLinkAsync(account);
        using var disclaimer = await trainee.PostAsync("/me/disclaimer");

        var run = new ScenarioRun(factory, scheduling);
        var submitted = await run.CallAsync(trainee, Decision.NoShoot);
        var submit = trainee.PostAsync($"/attempts/{submitted}/reasoning", new ReasoningRequest(ScenarioRun.Reasoning));

        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var running = await run.CallAsync(trainee, Decision.NoShoot);
        var link = await accounts.IssueLinkAsync(account, LinkPurpose.SignIn);

        await ChangeAsync(admin.PostAsync($"/admin/accounts/{account.Id}/disable"));
        answer.SetResult(FakeGraderClient.Valid(GraderTask.Grade));

        using var graded = await submit.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.That(await StatusOfAsync(trainee.GetAsync("/session")), Is.EqualTo(HttpStatusCode.Unauthorized));

        await ChangeAsync(admin.PostAsync($"/admin/accounts/{account.Id}/enable"));

        Assert.That(await StatusOfAsync(trainee.GetAsync("/session")), Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(
            await StatusOfAsync(anyone.PostAsJsonAsync("/sign-in/link", new LinkSignInRequest(link))),
            Is.EqualTo(HttpStatusCode.Gone));
        Assert.That((await ScenarioRun.StoredAsync(running)).State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That((await ScenarioRun.StoredAsync(submitted)).GradingStatus, Is.EqualTo(GradingStatus.Graded));
    }

    [Test]
    public async Task ANewSetupLinkRemovesPasskeysAndEndsSessions()
    {
        using var superAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);
        using var target = await accounts.SignInNewAdminAsync();

        var change = await ChangeAsync(superAdmin.PostAsync($"/admin/accounts/{target.AccountId}/passkey-setup"));

        Assert.That(factory.Email.To(change.Account.Email!).Single().Kind, Is.EqualTo(EmailKind.PasskeySetupLink));
        Assert.That(await StatusOfAsync(target.GetAsync("/session")), Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(await PasskeysOfAsync(target.AccountId), Is.Zero);
    }

    [Test]
    public async Task ATooFrequentSetupLinkChangesNothing()
    {
        using var superAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);

        var account = await accounts.CreateAsync(AccountRole.Admin);

        for (var issued = 1; issued < AccountLinks.MaxPerHour; issued++)
        {
            await accounts.IssueLinkAsync(account, LinkPurpose.PasskeySetup);
        }

        await accounts.SetUpPasskeyAsync(account);

        Assert.That(
            await StatusOfAsync(superAdmin.PostAsync($"/admin/accounts/{account.Id}/passkey-setup")),
            Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That(await PasskeysOfAsync(account.Id), Is.EqualTo(1));
    }

    [Test]
    public async Task ATraineeMadeAnAdminNeedsANewPasskey()
    {
        var account = await accounts.CreateAsync();

        await using (var database = PostgresDatabase.CreateContext())
        {
            account.Email = $"user-{account.Id:N}@holdfire.app";
            database.Accounts.Update(account);
            await database.SaveChangesAsync();
        }

        using var superAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);
        using var trainee = await accounts.SignInWithLinkAsync(account);
        using var begun = await trainee.PostAsync("/me/passkeys/options");
        using var added = await trainee.PostAsync(
            "/me/passkeys",
            new SoftwarePasskey().Register((await begun.Content.ReadFromJsonAsync<PasskeyPrompt>())!));

        Assert.That(await PasskeysOfAsync(account.Id), Is.EqualTo(1));

        await ChangeAsync(superAdmin.PostAsync($"/admin/accounts/{account.Id}/role", new ChangeRoleRequest(AccountRole.Admin)));

        Assert.That(await PasskeysOfAsync(account.Id), Is.Zero);
        Assert.That(await StatusOfAsync(trainee.GetAsync("/session")), Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(factory.Email.To(account.Email!).Single().Kind, Is.EqualTo(EmailKind.PasskeySetupLink));
    }

    [Test]
    public async Task ANewRoleReplacesAnInvitationNotUsedYet()
    {
        var account = await accounts.CreateAsync(AccountRole.Admin, setUp: false);
        var earlier = await accounts.IssueLinkAsync(account, LinkPurpose.Invitation);

        using var superAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);

        var change = await ChangeAsync(superAdmin.PostAsync($"/admin/accounts/{account.Id}/role", new ChangeRoleRequest(AccountRole.Trainee)));

        Assert.That(change.EmailSent, Is.True);
        Assert.That(
            await StatusOfAsync(anyone.PostAsJsonAsync("/invitations/accept", new AcceptInvitationRequest(earlier, "New Trainee"))),
            Is.EqualTo(HttpStatusCode.Gone));
        Assert.That(
            await StatusOfAsync(anyone.PostAsJsonAsync(
                "/invitations/accept",
                new AcceptInvitationRequest(factory.Email.LastTokenTo(account.Email!), "New Trainee"))),
            Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task ANewAdminRoleReplacesASetupLinkNotUsedYet()
    {
        var account = await accounts.CreateAsync(AccountRole.Admin);

        await accounts.IssueLinkAsync(account, LinkPurpose.PasskeySetup);

        using var superAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);

        await ChangeAsync(superAdmin.PostAsync($"/admin/accounts/{account.Id}/role", new ChangeRoleRequest(AccountRole.SuperAdmin)));

        Assert.That(factory.Email.To(account.Email!).Single().Kind, Is.EqualTo(EmailKind.PasskeySetupLink));
    }

    [Test]
    public async Task LosingTheAdminRoleEndsTheSessionAndThePermission()
    {
        using var superAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);
        using var target = await accounts.SignInNewAdminAsync();

        await ChangeAsync(superAdmin.PostAsync($"/admin/accounts/{target.AccountId}/reasoning-permission", new ReasoningPermissionRequest(true)));
        await ChangeAsync(superAdmin.PostAsync($"/admin/accounts/{target.AccountId}/role", new ChangeRoleRequest(AccountRole.Trainee)));

        var stored = await TestAccounts.StoredAsync(target.AccountId);

        Assert.That((stored.Role, stored.CanReadReasoning), Is.EqualTo((AccountRole.Trainee, false)));
        Assert.That(await StatusOfAsync(target.GetAsync("/session")), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task TwoSuperAdminsWhoDisableEachOtherAtOnceLeaveOneActive()
    {
        using var one = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);
        using var other = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);

        var statuses = await Task.WhenAll(
            StatusOfAsync(one.PostAsync($"/admin/accounts/{other.AccountId}/disable")),
            StatusOfAsync(other.PostAsync($"/admin/accounts/{one.AccountId}/disable")));

        Assert.That(statuses.Count(status => status == HttpStatusCode.OK), Is.EqualTo(1));
    }

    [Test]
    public async Task AnAdminFindsAUserWithTheirStatusAndAttemptCount()
    {
        var account = await accounts.CreateAsync(status: AccountStatus.Disabled);

        await TestScenarios.AddAttemptAsync(account.Id, scheduling, AttemptState.Abandoned);

        using var admin = await accounts.SignInNewAdminAsync();
        using var byEmail = await admin.PostAsync("/admin/accounts/search", new SearchAccountsRequest(account.Email!.ToUpperInvariant(), null));
        using var byName = await admin.PostAsync("/admin/accounts/search", new SearchAccountsRequest(account.Name, null));
        using var byWildcard = await admin.PostAsync("/admin/accounts/search", new SearchAccountsRequest("%", null));

        var found = (await byEmail.Content.ReadFromJsonAsync<Page<AdminAccountView>>(SessionClient.Json))!.Items.Single();

        Assert.That((found.Id, found.Status, found.AttemptCount), Is.EqualTo((account.Id, AccountStatus.Disabled, 1)));
        Assert.That((await byName.Content.ReadFromJsonAsync<Page<AdminAccountView>>(SessionClient.Json))!.Items.Single().Id, Is.EqualTo(account.Id));
        Assert.That((await byWildcard.Content.ReadFromJsonAsync<Page<AdminAccountView>>(SessionClient.Json))!.Total, Is.Zero);
    }
}
