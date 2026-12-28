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

        var namesTrainee = Mentions(text, trainee.Email) ||
            Mentions(text, trainee.Name) ||
            NamePartsOf(trainee).Any(part => Mentions(text, part));

        return namesTrainee ? ReadingReasonRefusal.ReasonNamesTrainee : null;
    }

    /// <summary>
    /// A first or last name alone still names the trainee. A Latin initial does not, and would rule out "a" and "I".
    /// </summary>
    private static IEnumerable<string> NamePartsOf(Account trainee) =>
        Regex.Split(trainee.Name ?? "", @"[\s\p{Pd}]+")
            .Select(part => Regex.Replace(part, @"^\p{P}+|\p{P}+$", ""))
            .Where(part => part is not ("" or [>= 'A' and <= 'Z' or >= 'a' and <= 'z']));

    /// <summary>Whole words only, or a trainee called Al would rule out "also".</summary>
    private static bool Mentions(
        string text,
        string? identifier) =>
        identifier is not null &&
        Regex.IsMatch(text, $@"(?<!\w){Regex.Escape(identifier)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
