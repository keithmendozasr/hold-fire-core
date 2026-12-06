namespace HoldFire.Api.Features.Attempts;

/// <summary>Why the trainee did not choose in time, stored as a fixed code (PRD 0004 4.2).</summary>
public enum NoDecisionReason
{
    /// <summary>"I couldn't tell what was happening in the scene."</summary>
    SceneReading,

    /// <summary>"I saw what was happening but wasn't sure if it was a threat."</summary>
    CueInterpretation,

    /// <summary>"I knew what to do but couldn't commit."</summary>
    Hesitation,

    /// <summary>"I was afraid of making the wrong call."</summary>
    FearOfError,

    /// <summary>"I ran out of time while still thinking it through."</summary>
    Pace,

    /// <summary>"I got distracted or missed the start." Not a skill gap; also recorded by the server when the trainee leaves at the reason picker.</summary>
    Distraction,

    /// <summary>"Other", with required text of at most 200 characters.</summary>
    Other,
}
