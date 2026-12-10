namespace HoldFire.Api.Features.Attempts;

/// <summary>A refusal applies no step, but deadlines that had passed still apply.</summary>
public enum AttemptRefusal
{
    AttemptEnded,

    OutOfOrder,

    /// <summary>The call clock starts when the image hides, so an earlier call is refused rather than counted as instant.</summary>
    ImageNotHidden,

    CallWindowClosed,

    /// <summary>Text containing a character that cannot be stored: NUL or an unpaired surrogate.</summary>
    InvalidText,

    ReasoningTooShort,

    ReasoningTooLong,

    OtherTextMissing,

    OtherTextTooLong,

    OtherTextNotAllowed,
}
