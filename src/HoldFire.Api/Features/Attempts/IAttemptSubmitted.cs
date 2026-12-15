using HoldFire.Api.Data;

namespace HoldFire.Api.Features.Attempts;

/// <summary>
/// Called once an attempt is submitted with a call and its reasoning, after it is saved. Grading (PRD 0005) hooks in
/// here; a "no decision" is never scored, so it does not call this.
/// </summary>
public interface IAttemptSubmitted
{
    Task OnSubmittedAsync(
        Attempt attempt,
        CancellationToken cancellationToken);
}

/// <summary>Stands in until PRD 0005's grading is built.</summary>
public sealed class NoGrading : IAttemptSubmitted
{
    public Task OnSubmittedAsync(
        Attempt attempt,
        CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
