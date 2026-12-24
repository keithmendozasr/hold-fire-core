using System.ComponentModel.DataAnnotations;

namespace HoldFire.Api.Features.Grading;

public enum GraderProvider
{
    /// <summary>Answers without a network call. Development only.</summary>
    Stub,
}

public sealed class GraderOptions
{
    public const string Section = "Grader";

    /// <summary>No default: a host that forgets it must not start, rather than hand out made-up grades.</summary>
    [Required]
    public GraderProvider? Provider { get; set; }

    public GraderStop StubStop { get; set; } = GraderStop.Completed;

    /// <summary>Long enough to see the page's wait state.</summary>
    public TimeSpan StubDelay { get; set; } = TimeSpan.Zero;
}
