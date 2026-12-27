using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Library;

namespace HoldFire.Api.Features.Grading;

/// <summary>Pure: the caller passes the stored data and the clock in.</summary>
public static class GradingRules
{
    /// <summary>Longer than a run with every retry timing out can take, so a live run is never taken for a dead one (ADR 0004).</summary>
    public static readonly TimeSpan InterruptedAfter = TimeSpan.FromSeconds(90);

    public const int TraineeRetriesPerDay = 3;

    /// <summary>Null when the reason gets no grader call (PRD 0001 No-decision feedback).</summary>
    public static GraderTask? TaskFor(NoDecisionReason reason) =>
        reason switch
        {
            NoDecisionReason.SceneReading or
                NoDecisionReason.CueInterpretation or
                NoDecisionReason.Hesitation or
                NoDecisionReason.Other => GraderTask.Feedback,
            NoDecisionReason.FearOfError => GraderTask.Questions,
            NoDecisionReason.Pace or NoDecisionReason.Distraction => null,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
        };

    public static GraderTask? TaskFor(Attempt attempt) =>
        attempt.NoDecisionReason is { } reason ? TaskFor(reason) : GraderTask.Grade;

    /// <summary>
    /// Called as the attempt is submitted, so the wait for a grade is stored in the same save. An attempt whose first
    /// run never starts is then found by the sweep like any other interrupted one.
    /// </summary>
    public static void Request(
        Attempt attempt,
        DateTimeOffset now)
    {
        if (TaskFor(attempt) is null)
        {
            attempt.GradingStatus = GradingStatus.NotRequired;

            return;
        }

        attempt.GradingStatus = GradingStatus.Pending;
        attempt.GradingRequestedAt = now;
        attempt.GradingStartedAt = now;
    }

    /// <summary>Makes the run the attempt's current one, which stops an earlier run from saving its result.</summary>
    public static void Begin(
        Attempt attempt,
        GradingRun run)
    {
        attempt.GradingStatus = GradingStatus.Pending;
        attempt.GradingRunId = run.Id;
        attempt.GradingTrigger = run.Trigger;
        attempt.GradingStartedAt = run.StartedAt;

        if (run.Trigger == GradingTrigger.TraineeRetry)
        {
            attempt.GradingRequestedAt = run.StartedAt;
        }
    }

    public static bool IsInterrupted(
        Attempt attempt,
        DateTimeOffset now) =>
        attempt.GradingStatus == GradingStatus.Pending &&
        attempt.GradingStartedAt + InterruptedAfter <= now;

    /// <summary>
    /// The scheduled job tries an interrupted attempt once (PRD 0005 10.4), so an interrupted scheduled run ends the
    /// wait. Any other interruption is left for that job.
    /// </summary>
    public static void Evaluate(
        Attempt attempt,
        DateTimeOffset now)
    {
        if (IsInterrupted(attempt, now) && attempt.GradingTrigger == GradingTrigger.Scheduled)
        {
            attempt.GradingStatus = GradingStatus.NotGraded;
            attempt.GradingFinishedAt = attempt.GradingStartedAt + InterruptedAfter;
        }
    }

    public static bool IsCurrentRun(
        Attempt attempt,
        Guid runId) =>
        attempt.GradingStatus == GradingStatus.Pending && attempt.GradingRunId == runId;

    /// <summary>A null <paramref name="output"/> means every try failed.</summary>
    public static void Finish(
        Attempt attempt,
        GraderOutput? output,
        Decision correctDecision,
        Guid? promptVersionId,
        string modelId,
        DateTimeOffset now)
    {
        attempt.GradingFinishedAt = now;

        if (output is null)
        {
            attempt.GradingStatus = GradingStatus.NotGraded;

            return;
        }

        attempt.GradingStatus = GradingStatus.Graded;
        attempt.GradingTimeMs = (int)(now - attempt.GradingRequestedAt!.Value).TotalMilliseconds;
        attempt.Score = attempt.Decision is { } decision
            ? Score(decision, correctDecision, output.Score!.Value)
            : null;
        attempt.Feedback = output.Feedback;
        attempt.Questions = output.Questions;
        attempt.PointsCovered = output.PointsCovered;
        attempt.PointsMissed = output.PointsMissed;
        attempt.PromptVersionId = promptVersionId;
        attempt.GraderModelId = modelId;
    }

    public static int Score(
        Decision decision,
        Decision correctDecision,
        int graderScore) =>
        decision == correctDecision ? graderScore : 0;

    /// <summary>The day turns over at midnight US Eastern, as release dates do.</summary>
    public static bool UnderRetryLimit(
        IEnumerable<DateTimeOffset> earlierRetries,
        DateTimeOffset now)
    {
        var today = LibraryRules.Today(now);

        return earlierRetries.Count(retry => LibraryRules.Today(retry) == today) < TraineeRetriesPerDay;
    }
}
