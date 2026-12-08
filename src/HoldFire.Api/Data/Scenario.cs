namespace HoldFire.Api.Data;

/// <summary>A scenario. Its content lives in immutable <see cref="ScenarioVersion"/> rows; the newest one is current.</summary>
public class Scenario
{
    public Guid Id { get; set; }

    /// <summary>Shown in the library (PRD 0001 Content pipeline). Not versioned: editing it changes no grade.</summary>
    public string Title { get; set; } = "";

    public bool Published { get; set; }

    public List<ScenarioVersion> Versions { get; set; } = [];

    public List<Scheduling> Schedulings { get; set; } = [];
}
