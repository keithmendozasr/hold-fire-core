using System.Net;
using System.Net.Http.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Admin;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Audit;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Admin;

/// <summary>PRD 0002 T5: every admin write and every read of a trainee's text leaves one entry. The log covers the whole shared database, so this fixture's dates are in 2040, after every other fixture's.</summary>
[TestFixture]
public class AuditLogTests
{
    private const string Reason = "Checking a grade that looks wrong";

    private HoldFireApiFactory factory = null!;

    private TestAccounts accounts = null!;

    private SessionClient superAdmin = null!;

    private ScenarioRun run = null!;

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2040, 3, 1, 15, 0, 0, TimeSpan.Zero));
        accounts = new TestAccounts(factory);
        superAdmin = await accounts.SignInNewAdminAsync(AccountRole.SuperAdmin);
        run = new ScenarioRun(factory, await TestScenarios.CreateAsync(new DateOnly(2040, 2, 1)));
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        superAdmin.Dispose();
        factory.Dispose();
    }

    private static async Task<List<AuditEntry>> EntriesAboutAsync(Guid targetId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.AuditEntries
            .Where(entry => entry.TargetId == targetId)
            .OrderBy(entry => entry.Id)
            .ToListAsync();
    }

    private static IEnumerable<TestCaseData> EachAccountAction()
    {
        TestCaseData Action(
            string path,
            object? body,
            AuditAction expected,
            AccountRole role = AccountRole.Trainee,
            AccountStatus status = AccountStatus.Active,
            bool setUp = true,
            AccountRole? recorded = null) =>
            new TestCaseData(path, body, role, status, setUp, expected, recorded).SetName($"AnAccountActionLeavesOneEntry({expected})");

        yield return Action("invitation", null, AuditAction.InvitationSent, setUp: false);
        yield return Action("disable", null, AuditAction.AccountDisabled);
        yield return Action("enable", null, AuditAction.AccountEnabled, status: AccountStatus.Disabled);
        yield return Action("passkey-setup", null, AuditAction.PasskeySetupLinkIssued, AccountRole.Admin);
        yield return Action(
            "role",
            new ChangeRoleRequest(AccountRole.SuperAdmin),
            AuditAction.RoleChanged,
            AccountRole.Admin,
            recorded: AccountRole.SuperAdmin);
        yield return Action(
            "reasoning-permission",
            new ReasoningPermissionRequest(true),
            AuditAction.ReasoningPermissionGranted,
            AccountRole.Admin);
    }

    [TestCaseSource(nameof(EachAccountAction))]
    public async Task AnAccountActionLeavesOneEntry(
        string path,
        object? body,
        AccountRole role,
        AccountStatus status,
        bool setUp,
        AuditAction expected,
        AccountRole? recordedRole)
    {
        var account = await accounts.CreateAsync(role, setUp, status);

        using var done = await superAdmin.PostAsync($"/admin/accounts/{account.Id}/{path}", body);

        var entry = (await EntriesAboutAsync(account.Id)).Single();

        Assert.That(done.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(
            (entry.ActorAccountId, entry.Action, entry.TargetKind, entry.At, entry.Role, entry.Reason),
            Is.EqualTo((superAdmin.AccountId, expected, AuditTargetKind.Account, factory.Clock.GetUtcNow(), recordedRole, (string?)null)));
    }

    [Test]
    public async Task CreatingAnAccountLeavesOneEntry()
    {
        using var response = await superAdmin.PostAsync(
            "/admin/accounts",
            new CreateAccountRequest($"new-{Guid.NewGuid():N}@holdfire.app", AccountRole.Admin));

        var created = (await response.Content.ReadFromJsonAsync<AccountChangeView>(SessionClient.Json))!;
        var entry = (await EntriesAboutAsync(created.Account.Id)).Single();

        Assert.That((entry.Action, entry.Role), Is.EqualTo((AuditAction.AccountCreated, AccountRole.Admin)));
    }

    [Test]
    public async Task DeletingAnAccountLeavesAnEntryThatOutlivesIt()
    {
        var account = await accounts.CreateAsync(AccountRole.Admin);

        using var response = await superAdmin.DeleteAsync($"/admin/accounts/{account.Id}");

        var entry = (await EntriesAboutAsync(account.Id)).Single();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((entry.Action, entry.ActorAccountId), Is.EqualTo((AuditAction.AccountDeleted, superAdmin.AccountId)));
    }

    [Test]
    public async Task TakingThePermissionAwayLeavesItsOwnEntry()
    {
        var account = await accounts.CreateAsync(AccountRole.Admin);

        using var granted = await superAdmin.PostAsync($"/admin/accounts/{account.Id}/reasoning-permission", new ReasoningPermissionRequest(true));
        using var removed = await superAdmin.PostAsync($"/admin/accounts/{account.Id}/reasoning-permission", new ReasoningPermissionRequest(false));

        Assert.That(
            (await EntriesAboutAsync(account.Id)).Select(entry => entry.Action),
            Is.EquivalentTo(new[] { AuditAction.ReasoningPermissionGranted, AuditAction.ReasoningPermissionRemoved }));
    }

    [Test]
    public async Task ARefusedActionLeavesNone()
    {
        var account = await accounts.CreateAsync();

        using var refused = await superAdmin.PostAsync($"/admin/accounts/{account.Id}/enable");

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await EntriesAboutAsync(account.Id), Is.Empty);
    }

    [Test]
    public async Task AnAdminsOwnPasskeyChangesAreRecorded()
    {
        using var admin = await accounts.SignInNewAdminAsync();
        using var begun = await admin.PostAsync("/me/passkeys/options");
        using var added = await admin.PostAsync(
            "/me/passkeys",
            new SoftwarePasskey().Register((await begun.Content.ReadFromJsonAsync<PasskeyPrompt>())!));
        using var listed = await admin.GetAsync("/me/passkeys");

        var passkeys = (await listed.Content.ReadFromJsonAsync<List<PasskeyView>>())!;

        using var removed = await admin.DeleteAsync($"/me/passkeys/{passkeys[0].Id}");

        Assert.That(
            (await EntriesAboutAsync(admin.AccountId)).Select(entry => (entry.Action, entry.ActorAccountId)),
            Is.EquivalentTo(new (AuditAction, Guid?)[]
            {
                (AuditAction.PasskeyAdded, admin.AccountId),
                (AuditAction.PasskeyAdded, admin.AccountId),
                (AuditAction.PasskeyRemoved, admin.AccountId),
            }));
    }

    [Test]
    public async Task ReadingReasoningNeedsAReasonAndIsRecordedWithoutTheText()
    {
        using var trainee = await run.SignInAsync();

        var attemptId = await run.SubmitAsync(trainee);

        using var refused = await superAdmin.PostAsync($"/admin/attempts/{attemptId}/reasoning", new ReadReasoningRequest(" "));

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await refused.Content.ReadAsStringAsync(), Does.Not.Contain(ScenarioRun.Reasoning));
        Assert.That(await EntriesAboutAsync(attemptId), Is.Empty);

        using var read = await superAdmin.PostAsync($"/admin/attempts/{attemptId}/reasoning", new ReadReasoningRequest($" {Reason} "));

        var text = (await read.Content.ReadFromJsonAsync<AttemptTextView>(SessionClient.Json))!;
        var entry = (await EntriesAboutAsync(attemptId)).Single();

        Assert.That(text.Reasoning, Is.EqualTo(ScenarioRun.Reasoning));
        Assert.That(
            (entry.ActorAccountId, entry.Action, entry.TargetKind, entry.At, entry.Reason),
            Is.EqualTo((superAdmin.AccountId, AuditAction.ReasoningRead, AuditTargetKind.Attempt, factory.Clock.GetUtcNow(), Reason)));
    }

    [Test]
    public async Task TheAttemptListShowsNoTextFromOrAboutTheTrainee()
    {
        using var trainee = await run.SignInAsync();

        var attemptId = await run.SubmitNoDecisionAsync(trainee, NoDecisionReason.Other, "The sun was in my eyes.");

        using var listed = await superAdmin.GetAsync($"/admin/accounts/{trainee.AccountId}/attempts");
        using var read = await superAdmin.PostAsync($"/admin/attempts/{attemptId}/reasoning", new ReadReasoningRequest(Reason));

        var attempt = (await listed.Content.ReadFromJsonAsync<Page<AdminAttemptView>>(SessionClient.Json))!.Items.Single();
        var text = (await read.Content.ReadFromJsonAsync<AttemptTextView>(SessionClient.Json))!;

        Assert.That((attempt.Id, attempt.NoDecisionReason), Is.EqualTo((attemptId, NoDecisionReason.Other)));
        Assert.That(await listed.Content.ReadAsStringAsync(), Does.Not.Contain("sun"));
        Assert.That(text.NoDecisionOtherText, Is.EqualTo("The sun was in my eyes."));
    }

    [Test]
    public async Task TheLogListsTheNewestFirstAndNamesOnlyTheAdmin()
    {
        var account = await accounts.CreateAsync();

        factory.Clock.Advance(TimeSpan.FromSeconds(1));

        using var disabled = await superAdmin.PostAsync($"/admin/accounts/{account.Id}/disable");
        using var response = await superAdmin.GetAsync("/admin/audit-log");

        var actor = await TestAccounts.StoredAsync(superAdmin.AccountId);
        var body = await response.Content.ReadAsStringAsync();
        var newest = (await response.Content.ReadFromJsonAsync<Page<AuditEntryView>>(SessionClient.Json))!.Items[0];

        Assert.That((newest.Action, newest.TargetId, newest.ActorEmail), Is.EqualTo((AuditAction.AccountDisabled, account.Id, actor.Email)));
        Assert.That(body, Does.Not.Contain(account.Email).And.Not.Contain(account.Name));
    }
}
