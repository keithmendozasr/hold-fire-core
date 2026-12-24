using HoldFire.Api.Data;

namespace HoldFire.Api.Features.Grading;

/// <summary>
/// The only place a grader request is put together. The trainee's reasoning goes only inside the fence, with the
/// characters that could close it escaped. The "no decision" Other text is never read here, so it cannot be sent
/// (PRD 0001 No-decision feedback).
/// </summary>
public static class GraderPrompt
{
    public const string Fence = "trainee_answer";

    public static GraderRequest Build(
        GraderTask task,
        PromptVersion prompt,
        ScenarioVersion scenario,
        Attempt attempt) =>
        new(
            task,
            InstructionsFor(task, prompt),
            task == GraderTask.Grade ? GradedScenario(scenario) : NoDecisionScenario(scenario),
            task == GraderTask.Grade ? Answer(attempt, scenario) : Reason(attempt),
            GraderSchemas.For(task));

    private static string InstructionsFor(
        GraderTask task,
        PromptVersion prompt) =>
        task switch
        {
            GraderTask.Grade => prompt.GradeInstructions,
            GraderTask.Feedback => prompt.FeedbackInstructions,
            GraderTask.Questions => prompt.QuestionsInstructions,
            _ => throw new ArgumentOutOfRangeException(nameof(task), task, null),
        };

    private static string NoDecisionScenario(ScenarioVersion scenario) =>
        $"""
        <scenario_context>
        {scenario.ContextText}
        </scenario_context>

        <image_description>
        {scenario.ImageDescription}
        </image_description>

        <expected_answer>
        {scenario.ExpectedAnswer}
        </expected_answer>
        """;

    private static string GradedScenario(ScenarioVersion scenario) =>
        $"""
        {NoDecisionScenario(scenario)}

        <correct_decision>{scenario.CorrectDecision}</correct_decision>

        <sample_answer score="0">
        {scenario.SampleAnswer0}
        </sample_answer>

        <sample_answer score="3">
        {scenario.SampleAnswer3}
        </sample_answer>

        <sample_answer score="5">
        {scenario.SampleAnswer5}
        </sample_answer>
        """;

    private static string Answer(
        Attempt attempt,
        ScenarioVersion scenario) =>
        $"""
        <trainee_decision correct="{(attempt.Decision == scenario.CorrectDecision ? "true" : "false")}">{attempt.Decision}</trainee_decision>

        <{Fence}>
        {Escape(attempt.Reasoning ?? "")}
        </{Fence}>
        """;

    private static string Reason(Attempt attempt) => $"<no_decision_reason>{attempt.NoDecisionReason}</no_decision_reason>";

    private static string Escape(string text) =>
        text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
}
