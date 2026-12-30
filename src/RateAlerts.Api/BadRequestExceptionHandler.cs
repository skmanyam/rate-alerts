using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using RateAlerts.Api.Alerts;

namespace RateAlerts.Api;

/// <summary>
/// Turns request bodies that cannot be read (malformed, empty, wrong JSON types) into ProblemDetails,
/// naming the field when the JSON error points at one.
/// </summary>
public sealed class BadRequestExceptionHandler : IExceptionHandler
{
    private static readonly string[] Fields =
    [
        CreateAlertValidator.BorrowerEmailField,
        CreateAlertValidator.LoanProductField,
        CreateAlertValidator.TargetRateField,
    ];

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
        {
            return false;
        }

        IResult result = FindField(badRequest.InnerException as JsonException) is { } field
            ? TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [field] = [$"{field} is malformed or has the wrong JSON type."],
            })
            : TypedResults.Problem(statusCode: badRequest.StatusCode, detail: "The request could not be read.");

        await result.ExecuteAsync(httpContext);
        return true;
    }

    // Property names are matched case-insensitively when binding, so the path may use the client's casing.
    private static string? FindField(JsonException? exception) =>
        Fields.FirstOrDefault(field =>
            exception?.Path?.StartsWith($"$.{field}", StringComparison.OrdinalIgnoreCase) == true);
}
