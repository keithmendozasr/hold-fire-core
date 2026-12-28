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
}
