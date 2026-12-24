using System.Text.Json;
using HoldFire.Api.Features.Attempts;

namespace HoldFire.Api.Features.Grading;

/// <summary>
/// Checks the reply again after the provider's own schema enforcement, which cannot express every rule and which
/// another provider may not have (ADR 0004). An unexpected field fails the reply, so a score can never come back for a
/// "no decision".
/// </summary>
public static class GraderOutputParser
{
    public const int MaxScore = 5;

    public const int MaxQuestions = 3;

    public static GraderOutput? Parse(
        GraderTask task,
        string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;

            return task switch
            {
                GraderTask.Grade => ParseGrade(root),
                GraderTask.Feedback => ParseFeedback(root),
                GraderTask.Questions => ParseQuestions(root),
                _ => throw new ArgumentOutOfRangeException(nameof(task), task, null),
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static GraderOutput? ParseGrade(JsonElement root)
    {
        if (!HasExactly(root, "points_covered", "points_missed", "score", "feedback") ||
            Texts(root.GetProperty("points_covered")) is not { } covered ||
            Texts(root.GetProperty("points_missed")) is not { } missed ||
            Score(root.GetProperty("score")) is not { } score ||
            Text(root.GetProperty("feedback")) is not { } feedback)
        {
            return null;
        }

        return new GraderOutput(score, feedback, PointsCovered: covered, PointsMissed: missed);
    }

    private static GraderOutput? ParseFeedback(JsonElement root) =>
        HasExactly(root, "feedback") && Text(root.GetProperty("feedback")) is { } feedback
            ? new GraderOutput(Feedback: feedback)
            : null;

    private static GraderOutput? ParseQuestions(JsonElement root) =>
        HasExactly(root, "questions") && Texts(root.GetProperty("questions")) is { Count: >= 1 and <= MaxQuestions } questions
            ? new GraderOutput(Questions: questions)
            : null;

    private static bool HasExactly(
        JsonElement root,
        params string[] names) =>
        root.ValueKind == JsonValueKind.Object &&
        root
            .EnumerateObject()
            .Select(property => property.Name)
            .Order()
            .SequenceEqual(names.Order());

    private static int? Score(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var score) && score is >= 0 and <= MaxScore
            ? score
            : null;

    private static List<string>? Texts(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var texts = value
            .EnumerateArray()
            .Select(Text)
            .OfType<string>()
            .ToList();

        return texts.Count == value.GetArrayLength() ? texts : null;
    }

    private static string? Text(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            var text = AttemptTextRules.Normalize(value.GetString());

            return AttemptTextRules.IsStorable(text) ? text : null;
        }
        catch (InvalidOperationException)
        {
            // GetString throws on an escaped unpaired surrogate, which JSON's grammar allows.
            return null;
        }
    }
}
