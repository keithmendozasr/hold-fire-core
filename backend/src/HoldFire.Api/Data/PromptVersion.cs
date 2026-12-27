namespace HoldFire.Api.Data;

/// <summary>
/// One version of the system instructions for every grader task, so a grade points at one version whichever task
/// produced it (ADR 0004). Hand-loaded until PRD 0005's prompt screens are built.
/// </summary>
public class PromptVersion
{
    public Guid Id { get; set; }

    public int Number { get; set; }

    public string GradeInstructions { get; set; } = "";

    public string FeedbackInstructions { get; set; } = "";

    public string QuestionsInstructions { get; set; } = "";

    public bool Active { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
