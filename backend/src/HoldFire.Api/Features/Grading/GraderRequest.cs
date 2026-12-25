namespace HoldFire.Api.Features.Grading;

/// <summary>
/// A provider-neutral request (ADR 0004), most stable part first so the provider can cache <see cref="Instructions"/>
/// and <see cref="ScenarioMessage"/>. <see cref="AnswerMessage"/> can hold the trainee's reasoning: never log it.
/// </summary>
public sealed record GraderRequest(
    GraderTask Task,
    string Instructions,
    string ScenarioMessage,
    string AnswerMessage,
    string OutputSchema)
{
    /// <summary>Leaves the content out, since a record's generated text would put the reasoning in any log that prints it.</summary>
    public override string ToString() => $"{nameof(GraderRequest)} ({Task})";
}
