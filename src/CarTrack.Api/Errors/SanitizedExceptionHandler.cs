using Microsoft.AspNetCore.Diagnostics;

namespace CarTrack.Api.Errors;

internal sealed class SanitizedExceptionHandler(ILogger<SanitizedExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError("Unhandled request failure ({ExceptionType}).", exception.GetType().Name);

        await Results.Problem(
            statusCode: StatusCodes.Status500InternalServerError,
            extensions: new Dictionary<string, object?> { ["code"] = "unexpected_error" })
            .ExecuteAsync(httpContext);
        return true;
    }
}
