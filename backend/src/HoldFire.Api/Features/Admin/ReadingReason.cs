using System.Text.RegularExpressions;
using HoldFire.Api.Data;
using HoldFire.Api.Data.Configurations;
using HoldFire.Api.Features.Attempts;

namespace HoldFire.Api.Features.Admin;

public enum ReadingReasonRefusal
{
    ReasonMissing,

    ReasonTooLong,

    /// <summary>It names the trainee, and an audit entry can never be corrected afterwards (PRD 0002 19.5, ADR 0007).</summary>
    ReasonNamesTrainee,
}

/// <summary>The reason an admin gives for reading a trainee's text (PRD 0002 17.4). It is kept forever in the audit log.</summary>
public static class ReadingReason
{
    public static ReadingReasonRefusal? Check(
        string? reason,
        Account trainee)
    {
        if (!AttemptTextRules.IsStorable(reason) || AttemptTextRules.Normalize(reason) is not { } text)
        {
            return ReadingReasonRefusal.ReasonMissing;
        }

        if (text.EnumerateRunes().Count() > AuditEntryConfiguration.ReasonMaxLength)
        {
            return ReadingReasonRefusal.ReasonTooLong;
        }

        return Mentions(text, trainee.Email) || Mentions(text, trainee.Name) ? ReadingReasonRefusal.ReasonNamesTrainee : null;
    }

    /// <summary>Whole words only, or a trainee called Al would rule out "also".</summary>
    private static bool Mentions(
        string text,
        string? identifier) =>
        identifier is not null &&
        Regex.IsMatch(text, $@"(?<!\w){Regex.Escape(identifier)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
