using Calcusystem.Authoring.Drafts;
using Microsoft.AspNetCore.Mvc;
using MoNet;

namespace Calcusystem.Api.Http;

/// <summary>
/// Turns a <see cref="Failure"/> into a response. The only place in Calcusystem that speaks HTTP about one.
/// </summary>
public static class FailureTranslation
{
    /// <summary>The status code a <paramref name="category"/> is reported as.</summary>
    /// <remarks>
    /// Every <see cref="FailureCategory"/> has a status.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="category"/> is not a member of the enum.</exception>
    public static int StatusFor(FailureCategory category) => category switch
    {
        FailureCategory.NotFound => StatusCodes.Status404NotFound,
        FailureCategory.Invalid => StatusCodes.Status400BadRequest,
        FailureCategory.Unprocessable => StatusCodes.Status422UnprocessableEntity,
        FailureCategory.Conflict => StatusCodes.Status409Conflict,
        FailureCategory.Unsupported => StatusCodes.Status501NotImplemented,
        FailureCategory.Unexpected => StatusCodes.Status500InternalServerError,
        FailureCategory.Unauthenticated => StatusCodes.Status401Unauthorized,
        FailureCategory.Forbidden => StatusCodes.Status403Forbidden,
        FailureCategory.Unavailable => StatusCodes.Status503ServiceUnavailable,
        FailureCategory.TimedOut => StatusCodes.Status504GatewayTimeout,
        FailureCategory.RateLimited => StatusCodes.Status429TooManyRequests,
        FailureCategory.DependencyFailed => StatusCodes.Status502BadGateway,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "No status code for this category."),
    };

    /// <summary>The value as a 200, or the failure as a problem document.</summary>
    /// <param name="controller">The controller answering.</param>
    /// <param name="outcome">What the work produced.</param>
    public static IActionResult Respond<TValue>(this ControllerBase controller, Outcome<TValue> outcome) =>
        outcome.Match<IActionResult>(value => controller.Ok(value), controller.AsProblem);

    /// <summary>
    /// <paramref name="failure"/> as an <c>application/problem+json</c> document.
    /// </summary>
    /// <remarks>
    /// A failure carrying <see cref="DraftProblem"/>s puts every one of them under the <c>problems</c>
    /// extension member. A client marking up an editor needs all of them, not the first.
    /// </remarks>
    public static IActionResult AsProblem(this ControllerBase controller, Failure failure)
    {
        var status = StatusFor(failure.Category);

        var details = new ProblemDetails
        {
            Status = status,
            Title = TitleFor(failure.Category),
            Detail = failure.Message,
            Instance = controller.Request.Path,
        };

        // The category by name, so a client can branch on it without reading prose. The wire calls it `reason`.
        details.Extensions["reason"] = failure.Category.ToString();

        if (failure is Failure<IReadOnlyList<DraftProblem>> detailed)
        {
            details.Extensions["problems"] = detailed.Detail;
        }

        var result = new ObjectResult(details) { StatusCode = status };
        result.ContentTypes.Add("application/problem+json");

        return result;
    }

    private static string TitleFor(FailureCategory category) => category switch
    {
        FailureCategory.NotFound => "Not found.",
        FailureCategory.Invalid => "The request could not be read.",
        FailureCategory.Unprocessable => "The request was read but could not be acted on.",
        FailureCategory.Conflict => "That conflicts with the current state.",
        FailureCategory.Unsupported => "Not supported.",
        FailureCategory.Unexpected => "Something went wrong.",
        FailureCategory.Unauthenticated => "Sign-in is required.",
        FailureCategory.Forbidden => "Not permitted.",
        FailureCategory.Unavailable => "Temporarily unavailable.",
        FailureCategory.TimedOut => "No response arrived in time.",
        FailureCategory.RateLimited => "Too many requests.",
        FailureCategory.DependencyFailed => "A dependency failed.",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "No title for this category."),
    };
}
