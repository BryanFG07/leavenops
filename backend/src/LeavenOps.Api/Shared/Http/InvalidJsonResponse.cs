using Microsoft.AspNetCore.Mvc;

namespace LeavenOps.Api.Shared.Http;

// A value that cannot be read ("abc" for a number, "2,5" with a comma) fails before the endpoint runs.
// Answer like any other validation error, with the field path and a code the frontend translates:
//   "$.items[0].amount" -> { "items[0].amount": ["invalid_value"] }
public static class InvalidJsonResponse
{
    public static IActionResult Create(ActionContext context)
    {
        var state = context.ModelState.Where(e => e.Value?.Errors.Count > 0).ToList();
        var jsonPaths = state.Where(e => e.Key.StartsWith('$')).Select(e => e.Key).ToList();

        var errors = jsonPaths.Count > 0
            ? jsonPaths.ToDictionary(k => k.StartsWith("$.") ? k[2..] : "body", _ => new[] { "invalid_value" })
            : state.ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => x.ErrorMessage).ToArray());

        return new BadRequestObjectResult(new ValidationProblemDetails(errors) { Status = StatusCodes.Status400BadRequest });
    }
}
