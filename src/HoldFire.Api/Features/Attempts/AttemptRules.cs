using HoldFire.Api.Data;

namespace HoldFire.Api.Features.Attempts;

/// <summary>
/// The attempt state machine (PRD 0004 1.1 to 6.1). Pure: it reads and changes only the attempt it is given, and the
/// caller passes the server's clock in. Every step first brings the attempt up to date with <see cref="Evaluate"/>,
/// then either applies the step and records the activity, or returns a refusal and leaves the attempt as it was.
/// </summary>
public static class AttemptRules
{
    /// <summary>The time the trainee has to call once the image hides (4.1).</summary>
    public static readonly TimeSpan CallTime = TimeSpan.FromSeconds(5);

    /// <summary>Allowance on top of <see cref="CallTime"/> for network delay and device clock skew (4.3).</summary>
    public static readonly TimeSpan CallTolerance = TimeSpan.FromSeconds(1);

    /// <summary>Inactivity at any step after which the attempt is abandoned or, at the reason picker, recorded (6.1).</summary>
    public static readonly TimeSpan InactivityLimit = TimeSpan.FromMinutes(5);

    public static bool IsTerminal(AttemptState state) =>
        state is AttemptState.Submitted or AttemptState.NoDecisionSubmitted or AttemptState.Abandoned;

    /// <summary>
    /// Brings the attempt up to date from its stored timestamps, as if every deadline had been acted on when it
    /// passed. A call window that closed with no call moves it to the reason picker; 5 minutes of inactivity abandons
    /// it or, at the reason picker, records a "no decision" with the distraction reason. Both can have passed while
    /// nobody looked: the inactivity at the picker is measured from the later of the window closing and the last
    /// activity. The end time is when the deadline passed, not <paramref name="now"/>.
    /// </summary>
    /// <returns>True if the attempt changed.</returns>
    public static bool Evaluate(
        Attempt attempt,
        DateTimeOffset now)
    {
        switch (attempt.State)
        {
            case AttemptState.Reading or AttemptState.ImageIssued or AttemptState.Reasoning:
                return AbandonIfInactive(attempt, now);

            case AttemptState.ImageShown:
                var windowCloses = CallWindowClosesAt(attempt);

                if (attempt.LastActivityAt + InactivityLimit <= windowCloses)
                {
                    return AbandonIfInactive(attempt, now);
                }

                if (now <= windowCloses)
                {
                    return false;
                }

                attempt.State = AttemptState.AwaitingReason;
                RecordDistractionIfInactive(attempt, now);

                return true;

            case AttemptState.AwaitingReason:
                return RecordDistractionIfInactive(attempt, now);

            default:
                return false;
        }
    }

    /// <summary>The trainee has read the context and tapped Ready (1.1); the image can now be fetched once.</summary>
    public static AttemptRefusal? Ready(
        Attempt attempt,
        DateTimeOffset now) =>
        Step(attempt, now, AttemptState.Reading, () =>
        {
            attempt.State = AttemptState.ImageIssued;
            attempt.ReadyAt = now;
        });

    /// <summary>The server has served the image bytes: it is shown now and hides after the display time (2.1).</summary>
    public static AttemptRefusal? ImageServed(
        Attempt attempt,
        DateTimeOffset now) =>
        Step(attempt, now, AttemptState.ImageIssued, () =>
        {
            attempt.State = AttemptState.ImageShown;
            attempt.ImageShownAt = now;
            attempt.ImageHiddenAt = now.AddMilliseconds(attempt.DisplayTimeMs);
        });

    /// <summary>
    /// Shoot or No Shoot. In time if made within <see cref="CallTime"/> plus <see cref="CallTolerance"/> of the
    /// image hiding, inclusive (4.3); refused while the image is still shown.
    /// </summary>
    public static AttemptRefusal? Call(
        Attempt attempt,
        Decision decision,
        DateTimeOffset now)
    {
        Evaluate(attempt, now);

        if (attempt.State == AttemptState.AwaitingReason)
        {
            return AttemptRefusal.CallWindowClosed;
        }

        if (attempt.State == AttemptState.ImageShown && now < attempt.ImageHiddenAt)
        {
            return AttemptRefusal.ImageNotHidden;
        }

        return Step(attempt, now, AttemptState.ImageShown, () =>
        {
            attempt.State = AttemptState.Reasoning;
            attempt.CallAt = now;
            attempt.Decision = decision;
        });
    }

    /// <summary>Submits the call's reasoning (4.4, 5.1), which ends the attempt as submitted.</summary>
    public static AttemptRefusal? SubmitReasoning(
        Attempt attempt,
        string? reasoning,
        DateTimeOffset now)
    {
        Evaluate(attempt, now);

        if (attempt.State != AttemptState.Reasoning)
        {
            return RefuseOutOfState(attempt);
        }

        if (AttemptTextRules.CheckReasoning(reasoning) is { } refusal)
        {
            return refusal;
        }

        attempt.Reasoning = AttemptTextRules.Normalize(reasoning);
        End(attempt, AttemptState.Submitted, now);

        return null;
    }

    /// <summary>
    /// Submits a "no decision" with the reason the trainee picked (4.2, 4.4). Accepted whenever the picker is shown
    /// (<see cref="PickerShown"/>), including the tolerance period after <see cref="CallTime"/>.
    /// </summary>
    public static AttemptRefusal? SubmitNoDecision(
        Attempt attempt,
        NoDecisionReason reason,
        string? otherText,
        DateTimeOffset now)
    {
        Evaluate(attempt, now);

        if (!PickerShown(attempt, now))
        {
            return RefuseOutOfState(attempt);
        }

        if (AttemptTextRules.CheckNoDecision(reason, otherText) is { } refusal)
        {
            return refusal;
        }

        attempt.NoDecisionReason = reason;
        attempt.NoDecisionOtherText = reason == NoDecisionReason.Other ? AttemptTextRules.Normalize(otherText) : null;
        End(attempt, AttemptState.NoDecisionSubmitted, now);

        return null;
    }

    /// <summary>The trainee is still active at whatever step the attempt is at.</summary>
    public static AttemptRefusal? Activity(
        Attempt attempt,
        DateTimeOffset now)
    {
        Evaluate(attempt, now);

        if (IsTerminal(attempt.State))
        {
            return AttemptRefusal.AttemptEnded;
        }

        attempt.LastActivityAt = now;

        return null;
    }

    /// <summary>
    /// The trainee has left: the page became hidden, was closed or navigated away from, or the session ended (6.1).
    /// The attempt is abandoned, except that leaving once the reason picker is shown (see <see cref="PickerShown"/>)
    /// records a "no decision" with the distraction reason (4.2).
    /// </summary>
    public static AttemptRefusal? Leave(
        Attempt attempt,
        DateTimeOffset now)
    {
        Evaluate(attempt, now);

        if (IsTerminal(attempt.State))
        {
            return AttemptRefusal.AttemptEnded;
        }

        if (PickerShown(attempt, now))
        {
            RecordDistraction(attempt, now);
        }
        else
        {
            End(attempt, AttemptState.Abandoned, now);
        }

        return null;
    }

    /// <summary>
    /// Whether the trainee is at the reason picker: the server's call window has closed, or the trainee's own
    /// <see cref="CallTime"/> has run out while the server's tolerance is still running. Call after
    /// <see cref="Evaluate"/>.
    /// </summary>
    private static bool PickerShown(
        Attempt attempt,
        DateTimeOffset now) =>
        attempt.State == AttemptState.AwaitingReason ||
        (attempt.State == AttemptState.ImageShown && now >= attempt.ImageHiddenAt + CallTime);

    private static AttemptRefusal? Step(
        Attempt attempt,
        DateTimeOffset now,
        AttemptState from,
        Action apply)
    {
        Evaluate(attempt, now);

        if (attempt.State != from)
        {
            return RefuseOutOfState(attempt);
        }

        apply();
        attempt.LastActivityAt = now;

        return null;
    }

    private static AttemptRefusal RefuseOutOfState(Attempt attempt) =>
        IsTerminal(attempt.State) ? AttemptRefusal.AttemptEnded : AttemptRefusal.OutOfOrder;

    private static DateTimeOffset CallWindowClosesAt(Attempt attempt) =>
        (attempt.ImageHiddenAt ?? throw new InvalidOperationException("A shown image has a hide time.")) +
        CallTime +
        CallTolerance;

    private static bool AbandonIfInactive(
        Attempt attempt,
        DateTimeOffset now)
    {
        var limit = attempt.LastActivityAt + InactivityLimit;

        if (now < limit)
        {
            return false;
        }

        End(attempt, AttemptState.Abandoned, limit);

        return true;
    }

    private static bool RecordDistractionIfInactive(
        Attempt attempt,
        DateTimeOffset now)
    {
        var windowCloses = CallWindowClosesAt(attempt);
        var limit = (attempt.LastActivityAt > windowCloses ? attempt.LastActivityAt : windowCloses) + InactivityLimit;

        if (now < limit)
        {
            return false;
        }

        RecordDistraction(attempt, limit);

        return true;
    }

    private static void RecordDistraction(
        Attempt attempt,
        DateTimeOffset at)
    {
        attempt.NoDecisionReason = NoDecisionReason.Distraction;
        attempt.NoDecisionRecordedBySystem = true;
        End(attempt, AttemptState.NoDecisionSubmitted, at);
    }

    private static void End(
        Attempt attempt,
        AttemptState state,
        DateTimeOffset at)
    {
        attempt.State = state;
        attempt.EndedAt = at;
    }
}
