namespace HoldFire.Api.Data;

/// <summary>An admin-set release of a scenario. Scheduling a scenario again adds a new row (PRD 0004 UF3.5).</summary>
public class Scheduling
{
    public Guid Id { get; set; }

    public Guid ScenarioId { get; set; }

    public Scenario Scenario { get; set; } = null!;

    /// <summary>The release date in US Eastern time (PRD 0004 UF3.3).</summary>
    public DateOnly ReleaseDate { get; set; }
}
