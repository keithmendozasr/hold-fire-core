namespace HoldFire.Api.Features.Attempts;

/// <summary>
/// The server-side rules for the trainee's text (PRD 0004 4.2 and 5.1). Text is measured after trimming leading and
/// trailing whitespace, and in characters (Unicode code points, as PostgreSQL counts a varchar), not UTF-16 units.
/// </summary>
public static class AttemptTextRules
{
    public static AttemptRefusal? CheckReasoning(string? reasoning)
    {
        if (!IsStorable(reasoning))
        {
            return AttemptRefusal.InvalidText;
        }

        var length = Length(reasoning);

        if (length < AttemptTextLimits.ReasoningMinLength)
        {
            return AttemptRefusal.ReasoningTooShort;
        }

        return length > AttemptTextLimits.ReasoningMaxLength ? AttemptRefusal.ReasoningTooLong : null;
    }

    /// <summary>
    /// Checks a "no decision": no reasoning is asked for. "Other" needs text that is not blank and at most 200
    /// characters; any other reason takes no text, and blank text counts as none.
    /// </summary>
    public static AttemptRefusal? CheckNoDecision(
        NoDecisionReason reason,
        string? otherText)
    {
        if (!IsStorable(otherText))
        {
            return AttemptRefusal.InvalidText;
        }

        var length = Length(otherText);

        if (reason != NoDecisionReason.Other)
        {
            return length == 0 ? null : AttemptRefusal.OtherTextNotAllowed;
        }

        if (length == 0)
        {
            return AttemptRefusal.OtherTextMissing;
        }

        return length > AttemptTextLimits.OtherTextMaxLength ? AttemptRefusal.OtherTextTooLong : null;
    }

    /// <summary>The text as it is checked and stored: trimmed, and null when blank.</summary>
    public static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    // PostgreSQL text cannot hold NUL, and a lone surrogate has no UTF-8 encoding; either would fail at save.
    private static bool IsStorable(string? text)
    {
        for (var i = 0; i < (text?.Length ?? 0); i++)
        {
            if (text![i] == '\0')
            {
                return false;
            }

            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(text[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static int Length(string? text) => Normalize(text)?.EnumerateRunes().Count() ?? 0;
}
