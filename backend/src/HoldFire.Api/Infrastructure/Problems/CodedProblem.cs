using Microsoft.AspNetCore.Http.HttpResults;

namespace HoldFire.Api.Infrastructure.Problems;

public static class CodedProblem
{
    /// <summary>The web app decides what to show from the code (web/src/api), so a code does not change once in use.</summary>
    public static ProblemHttpResult Create(
        int status,
        string code,
        string title) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
