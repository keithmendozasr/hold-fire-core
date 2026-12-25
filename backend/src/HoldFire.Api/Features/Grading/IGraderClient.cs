namespace HoldFire.Api.Features.Grading;

/// <summary>
/// The provider boundary (ADR 0004). An implementation makes one request per call, with no retries of its own, and
/// reports a provider failure as a <see cref="GraderStop"/> rather than an exception, because a provider's exception
/// message can carry the request's content into a log. Cancelling is the only way it throws.
/// </summary>
public interface IGraderClient
{
    /// <summary>The model that answers, stored with every call and grade.</summary>
    string ModelId { get; }

    Task<GraderReply> SendAsync(
        GraderRequest request,
        CancellationToken cancellationToken);
}

public sealed record GraderReply(
    GraderStop Stop,
    string Text,
    GraderUsage Usage)
{
    public static GraderReply Failed(GraderStop stop) => new(stop, "", GraderUsage.None);
}

public enum GraderStop
{
    Completed,

    /// <summary>The provider answered, but cut the reply short or could not meet the schema.</summary>
    Incomplete,

    Refused,
    RateLimited,
    Unavailable,
}

/// <summary><paramref name="InputTokens"/> leaves out the cached tokens, which are priced differently.</summary>
public sealed record GraderUsage(
    long InputTokens,
    long OutputTokens,
    long CacheReadTokens,
    long CacheWriteTokens)
{
    public static readonly GraderUsage None = new(0, 0, 0, 0);
}
