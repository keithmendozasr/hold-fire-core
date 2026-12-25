using HoldFire.Api.Features.Attempts;

namespace HoldFire.Api.Data;

/// <summary>
/// One immutable version of a scenario's content. Attempts point at the version they ran, so later edits
/// (a new version) never change a past attempt.
/// </summary>
public class ScenarioVersion
{
    public Guid Id { get; set; }

    public Guid ScenarioId { get; set; }

    public Scenario Scenario { get; set; } = null!;

    public int Number { get; set; }

    public string ContextText { get; set; } = "";

    /// <summary>Random storage key of the image. Never sent to the client.</summary>
    public string ImageKey { get; set; } = "";

    public int DisplayTimeMs { get; set; }

    /// <summary>What the image shows, for the grader, which never sees the image itself.</summary>
    public string ImageDescription { get; set; } = "";

    public Decision CorrectDecision { get; set; }

    public string ExpectedAnswer { get; set; } = "";

    public string SampleAnswer0 { get; set; } = "";

    public string SampleAnswer3 { get; set; } = "";

    public string SampleAnswer5 { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }
}
