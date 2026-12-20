namespace HoldFire.Api.Features.Attempts;

/// <summary>Where an attempt is in the run. Submitted, NoDecisionSubmitted and Abandoned are terminal.</summary>
public enum AttemptState
{
    Reading,
    ImageIssued,
    ImageServed,
    ImageShown,
    Reasoning,
    AwaitingReason,
    Submitted,
    NoDecisionSubmitted,
    Abandoned,
}
