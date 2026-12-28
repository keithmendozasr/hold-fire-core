using Microsoft.AspNetCore.Http.HttpResults;

namespace HoldFire.Api.Features.Passkeys;

public static class PasskeyProblems
{
    /// <summary>The same for an unknown passkey, a disabled account and an answer that fails the checks.</summary>
    public static ProblemHttpResult NotAccepted() => Problem(
        StatusCodes.Status400BadRequest,
        "PasskeyNotAccepted",
        "The passkey was not accepted.");

    public static ProblemHttpResult TooMany() => Problem(
        StatusCodes.Status409Conflict,
        "TooManyPasskeys",
        $"An account can have up to {PasskeyRules.MaxPerAccount} passkeys.");

    public static ProblemHttpResult LastOne() => Problem(
        StatusCodes.Status409Conflict,
        "LastPasskey",
        "An admin account must keep at least one passkey.");

    private static ProblemHttpResult Problem(
        int status,
        string code,
        string title) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
