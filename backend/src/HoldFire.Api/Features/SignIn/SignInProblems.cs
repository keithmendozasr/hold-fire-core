using HoldFire.Api.Infrastructure.Problems;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HoldFire.Api.Features.SignIn;

public static class SignInProblems
{
    /// <summary>The same for an unknown, used, replaced and expired link.</summary>
    public static ProblemHttpResult LinkNotValid() => CodedProblem.Create(
        StatusCodes.Status410Gone,
        "LinkNotValid",
        "The link has expired or was already used.");

    public static ProblemHttpResult NameNotValid() => CodedProblem.Create(
        StatusCodes.Status400BadRequest,
        "NameNotValid",
        "Give a name of up to 100 characters.");
}
