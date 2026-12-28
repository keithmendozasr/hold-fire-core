using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;

namespace HoldFire.UnitTests.Features.Accounts;

/// <summary>PRD 0002 T1: which changes to an account are allowed.</summary>
[TestFixture]
public class AccountRulesTests
{
    private static Account Make(
        AccountRole role = AccountRole.Trainee,
        AccountStatus status = AccountStatus.Active,
        string email = "someone@holdfire.app",
        bool setUp = true,
        bool canReadReasoning = false,
        bool deletionRequested = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            Email = email,
            Role = role,
            Status = status,
            SetUpAt = setUp ? DateTimeOffset.UnixEpoch : null,
            CanReadReasoning = canReadReasoning,
            DeletionRequestedAt = deletionRequested ? DateTimeOffset.UnixEpoch : null,
        };

    [TestCase(AccountRole.Admin, AccountRole.Trainee, null)]
    [TestCase(AccountRole.Admin, AccountRole.Admin, AccountRefusal.NotAllowed)]
    [TestCase(AccountRole.Admin, AccountRole.SuperAdmin, AccountRefusal.NotAllowed)]
    [TestCase(AccountRole.SuperAdmin, AccountRole.Trainee, null)]
    [TestCase(AccountRole.SuperAdmin, AccountRole.Admin, null)]
    [TestCase(AccountRole.SuperAdmin, AccountRole.SuperAdmin, null)]
    public void OnlyASuperAdminActsOnAdminAccounts(
        AccountRole actor,
        AccountRole target,
        AccountRefusal? expected)
    {
        Assert.That(AccountRules.CheckActor(Guid.NewGuid(), actor, Make(target)), Is.EqualTo(expected));
        Assert.That(AccountRules.CheckCreate(actor, target, "new@holdfire.app"), Is.EqualTo(expected));
    }

    [Test]
    public void NobodyChangesTheirOwnAccount()
    {
        var self = Make(AccountRole.SuperAdmin);

        Assert.That(AccountRules.CheckActor(self.Id, self.Role, self), Is.EqualTo(AccountRefusal.OwnAccount));
    }

    [TestCase(AccountRole.Trainee, "new@example.com", null)]
    [TestCase(AccountRole.Trainee, null, AccountRefusal.EmailNotValid)]
    [TestCase(AccountRole.Admin, "new@example.com", AccountRefusal.AdminAddressRequired)]
    [TestCase(AccountRole.SuperAdmin, "new@example.com", AccountRefusal.AdminAddressRequired)]
    public void AnAdminAccountNeedsAHoldFireAddress(
        AccountRole role,
        string? email,
        AccountRefusal? expected) =>
        Assert.That(AccountRules.CheckCreate(AccountRole.SuperAdmin, role, email), Is.EqualTo(expected));

    [TestCase(AccountRole.Trainee, AccountStatus.Active, 1, null)]
    [TestCase(AccountRole.Admin, AccountStatus.Active, 1, null)]
    [TestCase(AccountRole.SuperAdmin, AccountStatus.Active, 2, null)]
    [TestCase(AccountRole.SuperAdmin, AccountStatus.Active, 1, AccountRefusal.LastSuperAdmin)]
    [TestCase(AccountRole.Trainee, AccountStatus.Disabled, 1, AccountRefusal.NothingToChange)]
    public void AnActiveAccountCanBeDisabledUnlessItIsTheLastSuperAdmin(
        AccountRole role,
        AccountStatus status,
        int activeSuperAdmins,
        AccountRefusal? expected) =>
        Assert.That(AccountRules.CheckDisable(Make(role, status), activeSuperAdmins), Is.EqualTo(expected));

    [TestCase(AccountStatus.Disabled, null)]
    [TestCase(AccountStatus.Active, AccountRefusal.NothingToChange)]
    public void OnlyADisabledAccountCanBeEnabled(
        AccountStatus status,
        AccountRefusal? expected) =>
        Assert.That(AccountRules.CheckEnable(Make(status: status)), Is.EqualTo(expected));

    [TestCase(AccountRole.Trainee, AccountRole.Admin, AccountStatus.Active, 1, null)]
    [TestCase(AccountRole.Trainee, AccountRole.Admin, AccountStatus.Disabled, 1, AccountRefusal.AccountDisabled)]
    [TestCase(AccountRole.Admin, AccountRole.Admin, AccountStatus.Active, 1, AccountRefusal.NothingToChange)]
    [TestCase(AccountRole.Admin, AccountRole.Trainee, AccountStatus.Disabled, 1, null)]
    [TestCase(AccountRole.SuperAdmin, AccountRole.Admin, AccountStatus.Active, 2, null)]
    [TestCase(AccountRole.SuperAdmin, AccountRole.Admin, AccountStatus.Active, 1, AccountRefusal.LastSuperAdmin)]
    [TestCase(AccountRole.SuperAdmin, AccountRole.Trainee, AccountStatus.Disabled, 1, null)]
    public void ARoleCanChangeUnlessItTakesTheLastSuperAdmin(
        AccountRole from,
        AccountRole to,
        AccountStatus status,
        int activeSuperAdmins,
        AccountRefusal? expected) =>
        Assert.That(AccountRules.CheckRoleChange(Make(from, status), to, activeSuperAdmins), Is.EqualTo(expected));

    [Test]
    public void ATraineeWithAnotherAddressCannotBecomeAnAdmin() =>
        Assert.That(
            AccountRules.CheckRoleChange(Make(email: "someone@example.com"), AccountRole.Admin, 1),
            Is.EqualTo(AccountRefusal.AdminAddressRequired));

    [TestCase(false, AccountStatus.Active, null)]
    [TestCase(true, AccountStatus.Active, AccountRefusal.AlreadySetUp)]
    [TestCase(false, AccountStatus.Disabled, AccountRefusal.AccountDisabled)]
    public void AnInvitationGoesOnlyToAnActiveAccountThatIsNotSetUp(
        bool setUp,
        AccountStatus status,
        AccountRefusal? expected) =>
        Assert.That(AccountRules.CheckInvitation(Make(status: status, setUp: setUp)), Is.EqualTo(expected));

    [TestCase(AccountRole.Admin, true, AccountStatus.Active, null)]
    [TestCase(AccountRole.SuperAdmin, true, AccountStatus.Active, null)]
    [TestCase(AccountRole.Trainee, true, AccountStatus.Active, AccountRefusal.NotAnAdmin)]
    [TestCase(AccountRole.Admin, false, AccountStatus.Active, AccountRefusal.NotSetUp)]
    [TestCase(AccountRole.Admin, true, AccountStatus.Disabled, AccountRefusal.AccountDisabled)]
    public void APasskeySetupLinkGoesOnlyToAnActiveAdminWhoIsSetUp(
        AccountRole role,
        bool setUp,
        AccountStatus status,
        AccountRefusal? expected) =>
        Assert.That(AccountRules.CheckPasskeySetup(Make(role, status, setUp: setUp)), Is.EqualTo(expected));

    [TestCase(AccountRole.Admin, false, true, null)]
    [TestCase(AccountRole.Admin, true, false, null)]
    [TestCase(AccountRole.Admin, true, true, AccountRefusal.NothingToChange)]
    [TestCase(AccountRole.Trainee, false, true, AccountRefusal.NotAnAdmin)]
    [TestCase(AccountRole.SuperAdmin, false, true, AccountRefusal.NotAnAdmin)]
    public void OnlyAnAdminsReasoningPermissionCanChange(
        AccountRole role,
        bool has,
        bool granted,
        AccountRefusal? expected) =>
        Assert.That(AccountRules.CheckReasoningPermission(Make(role, canReadReasoning: has), granted), Is.EqualTo(expected));

    [TestCase(AccountRole.Trainee, AccountStatus.Active, false, true, false)]
    [TestCase(AccountRole.Trainee, AccountStatus.Active, true, false, true)]
    [TestCase(AccountRole.Trainee, AccountStatus.Disabled, false, false, false)]
    [TestCase(AccountRole.Trainee, AccountStatus.Disabled, true, false, false)]
    [TestCase(AccountRole.Admin, AccountStatus.Active, false, false, false)]
    public void AnActiveTraineeCanRequestDeletionAndWithdrawIt(
        AccountRole role,
        AccountStatus status,
        bool requested,
        bool canRequest,
        bool canWithdraw)
    {
        var account = Make(role, status, deletionRequested: requested);

        Assert.That(AccountRules.CanRequestDeletion(account), Is.EqualTo(canRequest));
        Assert.That(AccountRules.CanWithdrawDeletion(account), Is.EqualTo(canWithdraw));
    }

    [TestCase(AccountRole.Trainee, AccountStatus.Active, true, 1, null)]
    [TestCase(AccountRole.Trainee, AccountStatus.Disabled, true, 1, null)]
    [TestCase(AccountRole.Trainee, AccountStatus.Active, false, 1, AccountRefusal.DeletionNotRequested)]
    [TestCase(AccountRole.Admin, AccountStatus.Active, false, 1, null)]
    [TestCase(AccountRole.SuperAdmin, AccountStatus.Active, false, 2, null)]
    [TestCase(AccountRole.SuperAdmin, AccountStatus.Active, false, 1, AccountRefusal.LastSuperAdmin)]
    public void ATraineeIsDeletedOnlyOnRequestAndTheLastSuperAdminNever(
        AccountRole role,
        AccountStatus status,
        bool requested,
        int activeSuperAdmins,
        AccountRefusal? expected) =>
        Assert.That(
            AccountRules.CheckDeletion(Make(role, status, deletionRequested: requested), activeSuperAdmins),
            Is.EqualTo(expected));

    [Test]
    public void ATraineeWaitingForDeletionCannotBecomeAnAdmin() =>
        Assert.That(
            AccountRules.CheckRoleChange(Make(deletionRequested: true), AccountRole.Admin, 1),
            Is.EqualTo(AccountRefusal.DeletionPending));
}
