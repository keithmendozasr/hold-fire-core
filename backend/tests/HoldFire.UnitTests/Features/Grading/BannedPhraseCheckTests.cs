using HoldFire.Api.Features.Grading;

namespace HoldFire.UnitTests.Features.Grading;

/// <summary>PRD 0005 T2: the banned phrase check (9.2).</summary>
[TestFixture]
public class BannedPhraseCheckTests
{
    private static bool Hits(
        string feedback,
        params string[] phrases) =>
        BannedPhraseCheck.ContainsAny(new GraderOutput(Feedback: feedback), phrases);
}
