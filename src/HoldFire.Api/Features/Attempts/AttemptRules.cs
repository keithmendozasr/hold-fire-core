using HoldFire.Api.Data;

namespace HoldFire.Api.Features.Attempts;

/// <summary>
/// The attempt state machine (PRD 0004 1.1 to 6.1). A refused step can still have changed the attempt, because every
/// step first applies any deadline that had passed (<see cref="Evaluate"/>).
/// </summary>
public static class AttemptRules
{
    public static readonly TimeSpan CallTime = TimeSpan.FromSeconds(5);

    /// <summary>Allowance on top of <see cref="CallTime"/> for network delay and device clock skew (4.3).</summary>
    public static readonly TimeSpan CallTolerance = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How long after serving the image the server waits for the client to report it rendered. Past this the image
    /// counts as shown from the end of the wait, so a client that never reports cannot gain extra viewing time.
    /// </summary>
    public static readonly TimeSpan RenderGrace = TimeSpan.FromSeconds(5);

    public static readonly TimeSpan InactivityLimit = TimeSpan.FromMinutes(5);

    public static bool IsTerminal(AttemptState state) =>
        state is AttemptState.Submitted or AttemptState.NoDecisionSubmitted or AttemptState.Abandoned;

    /// <summary>
    /// Applies every deadline that has passed, as if it had been acted on when it passed: nothing runs between
    /// requests, so this is the only place timeouts happen. The end time is the deadline, not <paramref name="now"/>.
    /// At the picker, inactivity counts from the later of the window closing and the last activity.
    /// </summary>
    public static bool Evaluate(
        Attempt attempt,
        DateTimeOffset now)
    {
        switch (attempt.State)
        {
            case AttemptState.Reading or AttemptState.ImageIssued or AttemptState.Reasoning:
                return AbandonIfInactive(attempt, now);

            case AttemptState.ImageServed:
                var graceEnds = (attempt.ImageServedAt ?? throw new InvalidOperationException("A served image has a serve time.")) +
                    RenderGrace;

                if (now < graceEnds)
                {
                    return false;
                }

                ShowImage(attempt, graceEnds);
                Evaluate(attempt, now);

                return true;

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

    public static AttemptRefusal? Ready(
        Attempt attempt,
        DateTimeOffset now) =>
        Step(attempt, now, AttemptState.Reading, () =>
        {
            attempt.State = AttemptState.ImageIssued;
            attempt.ReadyAt = now;
        });

    public static AttemptRefusal? ImageServed(
        Attempt attempt,
        DateTimeOffset now) =>
        Step(attempt, now, AttemptState.ImageIssued, () =>
        {
            attempt.State = AttemptState.ImageServed;
            attempt.ImageServedAt = now;
        });

    /// <summary>
    /// The image counts as shown when the client reports it rendered, so the display time is not spent on download
    /// time (PRD 0004 2.1, 4.3). Without a report in time, <see cref="Evaluate"/> starts it at the end of
    /// <see cref="RenderGrace"/>.
    /// </summary>
    public static AttemptRefusal? ImageRendered(
        Attempt attempt,
        DateTimeOffset now) =>
        Step(attempt, now, AttemptState.ImageServed, () => ShowImage(attempt, now));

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

    /// <summary>Accepted during the tolerance period too, because the trainee's own picker is already showing.</summary>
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

    /// <summary>
    /// A heartbeat is valid at every step, including while the image is shown: the trainee is watching, not idle (6.1).
    /// </summary>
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
    /// The client shows the picker when <see cref="CallTime"/> runs out, up to <see cref="CallTolerance"/> before the
    /// server's window closes. Call after <see cref="Evaluate"/>.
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

    private static void ShowImage(
        Attempt attempt,
        DateTimeOffset at)
    {
        attempt.State = AttemptState.ImageShown;
        attempt.ImageShownAt = at;
        attempt.ImageHiddenAt = at.AddMilliseconds(attempt.DisplayTimeMs);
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
