using HoldFire.Api.Data;
using HoldFire.Api.Features.Admin;

namespace HoldFire.UnitTests.Features.Admin;

/// <summary>PRD 0002 T5: what counts as a reason for reading a trainee's text. The audit log keeps it for good.</summary>
[TestFixture]
public class ReadingReasonTests
{
    private static readonly Account Trainee = new() { Email = "al.lee@example.com", Name = "Al" };
}
