namespace HoldFire.Api.Features.Grading;

/// <summary>
/// The JSON schemas sent to the provider. Points come before the score because writing them first steadies the score
/// (PRD 0001 Inputs and output). The provider rejects numeric ranges and array limits above 1, so the score is an enum
/// and the most questions allowed is checked only by <see cref="GraderOutputParser"/>.
/// </summary>
public static class GraderSchemas
{
    public static string For(GraderTask task) =>
        task switch
        {
            GraderTask.Grade => Grade,
            GraderTask.Feedback => Feedback,
            GraderTask.Questions => Questions,
            _ => throw new ArgumentOutOfRangeException(nameof(task), task, null),
        };

    private const string Grade =
        """
        {
          "type": "object",
          "properties": {
            "points_covered": { "type": "array", "items": { "type": "string" }, "description": "Expected-answer points the trainee covered." },
            "points_missed": { "type": "array", "items": { "type": "string" }, "description": "Expected-answer points the trainee missed." },
            "score": { "type": "integer", "enum": [0, 1, 2, 3, 4, 5] },
            "feedback": { "type": "string", "description": "The text shown to the trainee." }
          },
          "required": ["points_covered", "points_missed", "score", "feedback"],
          "additionalProperties": false
        }
        """;

    private const string Feedback =
        """
        {
          "type": "object",
          "properties": {
            "feedback": { "type": "string", "description": "The text shown to the trainee." }
          },
          "required": ["feedback"],
          "additionalProperties": false
        }
        """;

    private const string Questions =
        """
        {
          "type": "object",
          "properties": {
            "questions": { "type": "array", "items": { "type": "string" }, "minItems": 1, "description": "One to three questions shown to the trainee." }
          },
          "required": ["questions"],
          "additionalProperties": false
        }
        """;
}
