using System.Text;

namespace HoldFire.Api.Features.Grading;

/// <summary>
/// Matches whole words, so a short phrase does not hit inside a longer word. Case, spacing, hyphens, curly quotes and
/// Markdown emphasis are evened out first, since the model varies them freely.
/// </summary>
public static class BannedPhraseCheck
{
    public static bool ContainsAny(
        GraderOutput output,
        IEnumerable<string> phrases)
    {
        string?[] shown = [output.Feedback, .. output.Questions ?? []];
        var texts = shown
            .OfType<string>()
            .Select(Normalize)
            .ToList();

        return phrases
            .Select(Normalize)
            .Where(phrase => phrase.Length > 0)
            .Any(phrase => texts.Any(text => ContainsWords(text, phrase)));
    }

    private static bool ContainsWords(
        string text,
        string phrase)
    {
        for (var at = text.IndexOf(phrase, StringComparison.Ordinal); at >= 0; at = text.IndexOf(phrase, at + 1, StringComparison.Ordinal))
        {
            var end = at + phrase.Length;

            if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
            {
                return true;
            }
        }

        return false;
    }

    private static string Normalize(string text)
    {
        var normalized = new StringBuilder(text.Length);

        foreach (var character in text)
        {
            if (character is '*' or '_')
            {
                continue;
            }

            if (char.IsWhiteSpace(character) || char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.DashPunctuation)
            {
                if (normalized.Length > 0 && normalized[^1] != ' ')
                {
                    normalized.Append(' ');
                }

                continue;
            }

            normalized.Append(character switch
            {
                '\u2018' or '\u2019' => '\'',
                '\u201C' or '\u201D' => '"',
                _ => char.ToLowerInvariant(character),
            });
        }

        return normalized
            .ToString()
            .Trim();
    }
}
