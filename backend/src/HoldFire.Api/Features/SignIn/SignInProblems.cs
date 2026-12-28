using Microsoft.AspNetCore.Http.HttpResults;

namespace HoldFire.Api.Features.SignIn;

public static class SignInProblems
{
    /// <summary>The same for an unknown, used, replaced and expired link.</summary>
    public static ProblemHttpResult LinkNotValid() => Problem(
        StatusCodes.Status410Gone,
        "LinkNotValid",
        "The link has expired or was already used.");

    public static ProblemHttpResult NameNotValid() => Problem(
        StatusCodes.Status400BadRequest,
        "NameNotValid",
        "Give a name of up to 100 characters.");

    private static ProblemHttpResult Problem(
        int status,
        string code,
        string title) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
