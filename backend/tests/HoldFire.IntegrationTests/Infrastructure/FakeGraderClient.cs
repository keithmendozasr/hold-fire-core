using System.Collections.Concurrent;
using HoldFire.Api.Features.Grading;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>
/// Answers in place of the model. A test queues the replies it cares about; after those, every request gets a valid
/// answer to its task. Requests are kept so a test can see what would have been sent.
/// </summary>
public sealed class FakeGraderClient : IGraderClient
{
    public const string Feedback = "[Test] You read his hands.";

    public const int Score = 4;

    public static readonly GraderUsage Usage = new(100, 20, 300, 5);

    private readonly ConcurrentQueue<Func<CancellationToken, Task<GraderReply>>> scripted = new();

    public ConcurrentQueue<GraderRequest> Requests { get; } = new();

    public string ModelId => "fake-model";

    public static GraderReply Valid(GraderTask task) =>
        new(
            GraderStop.Completed,
            task switch
            {
                GraderTask.Grade => $$"""{"points_covered":["the hands"],"points_missed":["the exit"],"score":{{Score}},"feedback":"{{Feedback}}"}""",
                GraderTask.Feedback => $$"""{"feedback":"{{Feedback}}"}""",
                GraderTask.Questions => """{"questions":["[Test] What was in his hand?","[Test] How was he moving?"]}""",
                _ => throw new ArgumentOutOfRangeException(nameof(task), task, null),
            },
            Usage);

    public void Enqueue(params GraderReply[] replies)
    {
        foreach (var reply in replies)
        {
            scripted.Enqueue(_ => Task.FromResult(reply));
        }
    }

    public void Enqueue(Func<CancellationToken, Task<GraderReply>> reply) => scripted.Enqueue(reply);

    /// <summary>A whole run's worth of refusals, which ends as "not graded" without waiting between calls.</summary>
    public void EnqueueFailedRun() => Enqueue([.. Enumerable.Repeat(new GraderReply(GraderStop.Refused, "", Usage), Grader.MaxCalls)]);

    public void Reset()
    {
        scripted.Clear();
        Requests.Clear();
    }

    public Task<GraderReply> SendAsync(
        GraderRequest request,
        CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);

        return scripted.TryDequeue(out var reply) ? reply(cancellationToken) : Task.FromResult(Valid(request.Task));
    }
}
