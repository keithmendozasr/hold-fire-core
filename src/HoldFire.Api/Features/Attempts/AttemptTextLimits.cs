namespace HoldFire.Api.Features.Attempts;

/// <summary>Length limits for the trainee's text (PRD 0004 4.2 and 5.1).</summary>
public static class AttemptTextLimits
{
    public const int ReasoningMinLength = 20;

    public const int ReasoningMaxLength = 2000;

    public const int OtherTextMaxLength = 200;
}
