namespace HoldFire.Api.Data;

/// <summary>A scenario. Its content lives in immutable <see cref="ScenarioVersion"/> rows; the newest one is current.</summary>
public class Scenario
{
    public Guid Id { get; set; }

    public bool Published { get; set; }

    public List<ScenarioVersion> Versions { get; set; } = [];

    public List<Scheduling> Schedulings { get; set; } = [];
}
