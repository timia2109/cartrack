using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;

namespace CarTrack.Api.Authentication;

internal sealed class ApiAntiforgeryMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery)
    {
        var method = context.Request.Method;
        var isWrite = !HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) &&
            !HttpMethods.IsOptions(method) && !HttpMethods.IsTrace(method);

        if (isWrite && context.Request.Path.StartsWithSegments("/api") &&
            context.User.Identity is not { IsAuthenticated: true, AuthenticationType: CarTrackAuthenticationNames.ApiKey } &&
            context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null)
        {
            try
            {
                if (!context.Request.Headers.TryGetValue(CarTrackAuthenticationNames.CsrfHeader, out var token) ||
                    string.IsNullOrWhiteSpace(token))
                    throw new AntiforgeryValidationException("The request token is required.");

                await antiforgery.ValidateRequestAsync(context);
            }
            catch (AntiforgeryValidationException)
            {
                await Results.Problem(statusCode: 400,
                        extensions: new Dictionary<string, object?> { ["code"] = "csrf_invalid" })
                    .ExecuteAsync(context);
                return;
            }
        }

        await next(context);
    }
}
