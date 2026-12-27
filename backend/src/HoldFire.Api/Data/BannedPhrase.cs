namespace HoldFire.Api.Data;

/// <summary>A phrase feedback must not contain, such as a legal conclusion or an organization's name (PRD 0005 9.2).</summary>
public class BannedPhrase
{
    public Guid Id { get; set; }

    public string Phrase { get; set; } = "";
}
