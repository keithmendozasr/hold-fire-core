using System.Text.Json;
using Microsoft.Extensions.Options;

namespace HoldFire.Api.Features.Grading;

/// <summary>
/// Stands in for the model so the whole stack runs with no account or network (ADR 0002). Set
/// <see cref="GraderOptions.StubStop"/> to see how the app handles a failing grader.
/// </summary>
public sealed class StubGraderClient(
    IOptions<GraderOptions> options,
    TimeProvider timeProvider) : IGraderClient
{
    public string ModelId => "stub";

    public async Task<GraderReply> SendAsync(
        GraderRequest request,
        CancellationToken cancellationToken)
    {
        await Task.Delay(options.Value.StubDelay, timeProvider, cancellationToken);

        return new GraderReply(options.Value.StubStop, Answer(request.Task), GraderUsage.None);
    }

    private static string Answer(GraderTask task) =>
        task switch
        {
            GraderTask.Grade => JsonSerializer.Serialize(new
            {
                points_covered = new[] { "[Stub] A covered point." },
                points_missed = new[] { "[Stub] A missed point." },
                score = 3,
                feedback = "[Stub grader] You named one cue. Next time, look at both hands before anything else.",
            }),
            GraderTask.Feedback => JsonSerializer.Serialize(new
            {
                feedback = "[Stub grader] Look at both hands first, then at how the person is moving.",
            }),
            GraderTask.Questions => JsonSerializer.Serialize(new
            {
                questions = new[]
                {
                    "[Stub grader] What was in each hand?",
                    "[Stub grader] How was the person moving?",
                },
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(task), task, null),
        };
}
