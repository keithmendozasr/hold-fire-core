using HoldFire.Api.Infrastructure.Media;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;

namespace HoldFire.Api.Features.Attempts;

/// <summary>Sends a scenario image so that no cache keeps it, whichever endpoint decided the trainee may see it.</summary>
public static class AttemptImageResponse
{
    /// <summary>Call this before deciding, so refusals are not cached either.</summary>
    public static void NoStore(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store, private";
        response.Headers.Pragma = "no-cache";
        response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
    }

    public static async Task<Results<FileStreamHttpResult, NotFound, ProblemHttpResult>> SendAsync(
        Guid attemptId,
        string imageKey,
        IMediaStore mediaStore,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var image = await mediaStore.OpenAsync(imageKey, cancellationToken);

        if (image is null)
        {
            loggerFactory
                .CreateLogger(typeof(AttemptImageResponse))
                .LogError("The image for attempt {AttemptId} is missing from the media store.", attemptId);

            return TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError);
        }

        return TypedResults.Stream(image.Content, image.ContentType);
    }
}
