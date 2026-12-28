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
        bool canReadReasoning = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            Email = email,
            Role = role,
            Status = status,
            SetUpAt = setUp ? DateTimeOffset.UnixEpoch : null,
            CanReadReasoning = canReadReasoning,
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

    [Test]
    public void ATraineeWithAnotherAddressCannotBecomeAnAdmin() =>
        Assert.That(
            AccountRules.CheckRoleChange(Make(email: "someone@example.com"), AccountRole.Admin, 1),
            Is.EqualTo(AccountRefusal.AdminAddressRequired));
}
