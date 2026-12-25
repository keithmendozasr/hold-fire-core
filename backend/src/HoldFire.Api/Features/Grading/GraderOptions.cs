using System.ComponentModel.DataAnnotations;

namespace HoldFire.Api.Features.Grading;

public enum GraderProvider
{
    /// <summary>Answers without a network call. Development only.</summary>
    Stub,

    Anthropic,
}

public sealed class GraderOptions
{
    public const string Section = "Grader";

    /// <summary>No default: a host that forgets it must not start, rather than hand out made-up grades.</summary>
    [Required]
    public GraderProvider? Provider { get; set; }

    /// <summary>Injected by the host from its secret store (ADR 0002).</summary>
    public string? ApiKey { get; set; }

    public string Model { get; set; } = "claude-sonnet-5-6";

    /// <summary>How much the model reasons before it answers: low, medium, high, xhigh or max. Trades grading time for care.</summary>
    public string Effort { get; set; } = "medium";

    /// <summary>Covers the model's reasoning as well as its answer, so it is far above the answer's own length.</summary>
    public int MaxTokens { get; set; } = 8000;

    public GraderStop StubStop { get; set; } = GraderStop.Completed;

    /// <summary>Long enough to see the page's wait state.</summary>
    public TimeSpan StubDelay { get; set; } = TimeSpan.Zero;
}
