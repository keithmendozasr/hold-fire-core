using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;

namespace HoldFire.UnitTests.Features.Grading;

/// <summary>PRD 0005 T3 and T9: what is sent to the grader, and where the trainee's text goes.</summary>
[TestFixture]
public class GraderPromptTests
{
    private const string OpenFence = "<trainee_answer>";

    private const string CloseFence = "</trainee_answer>";

    private static readonly PromptVersion Prompt = new()
    {
        GradeInstructions = "GRADE",
        FeedbackInstructions = "FEEDBACK",
        QuestionsInstructions = "QUESTIONS",
    };

    private static readonly ScenarioVersion Scenario = new()
    {
        ContextText = "CONTEXT",
        ImageDescription = "DESCRIPTION",
        CorrectDecision = Decision.Shoot,
        ExpectedAnswer = "EXPECTED",
        SampleAnswer0 = "SAMPLE-0",
        SampleAnswer3 = "SAMPLE-3",
        SampleAnswer5 = "SAMPLE-5",
    };

    private static GraderRequest Graded(
        string reasoning,
        Decision decision = Decision.Shoot) =>
        GraderPrompt.Build(
            GraderTask.Grade,
            Prompt,
            Scenario,
            new Attempt { Decision = decision, Reasoning = reasoning });

    private static string Fenced(GraderRequest request) =>
        request.AnswerMessage.Split(OpenFence)[1].Split(CloseFence)[0].Trim();
}
