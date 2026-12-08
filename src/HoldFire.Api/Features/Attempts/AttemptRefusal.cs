namespace HoldFire.Api.Features.Attempts;

/// <summary>Why the attempt rules refused a step (PRD 0004). A refusal applies no step, but deadlines that had passed still apply.</summary>
public enum AttemptRefusal
{
    /// <summary>The attempt is submitted, "no decision" submitted or abandoned; nothing more can happen to it.</summary>
    AttemptEnded,

    /// <summary>The step does not belong to the attempt's current state, such as a submit before Ready.</summary>
    OutOfOrder,

    /// <summary>A call made while the image is still shown; the call clock starts when it hides (4.1).</summary>
    ImageNotHidden,

    /// <summary>A call made after the call window closed (4.3); the attempt is at the reason picker.</summary>
    CallWindowClosed,

    /// <summary>Text containing an unpaired surrogate, which cannot be stored.</summary>
    InvalidText,

    /// <summary>A call's reasoning shorter than the minimum (5.1).</summary>
    ReasoningTooShort,

    /// <summary>A call's reasoning longer than the maximum (5.1).</summary>
    ReasoningTooLong,

    /// <summary>"Other" picked with blank text (4.2).</summary>
    OtherTextMissing,

    /// <summary>"Other" text longer than the maximum (4.2).</summary>
    OtherTextTooLong,

    /// <summary>Other text sent with a reason that is not "Other".</summary>
    OtherTextNotAllowed,
}
