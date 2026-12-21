using CarTrack.Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using CarTrack.Api.History;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace CarTrack.Api.Documentation;

internal static class ApiDocumentation
{
    public static void AddCarTrackDocumentation(this IServiceCollection services) => services.AddOpenApi("v1", options =>
    {
        options.AddDocumentTransformer((document, context, _) =>
        {
            document.Info.Title = "CarTrack API";
            document.Info.Description = "Personal vehicle history. Use a personal API key as a Bearer credential for personal operations. " +
                "Browser-only operations require the Keycloak session cookie and a CSRF token from GET /auth/csrf for writes. " +
                "Distances are expressed in kilometres, measurements use metric units, and historical dates may contain only a year, year and month, or a full date. " +
                "Pagination is one-based (default page 1, usually limit 25, global search 15, maximum limit 100). Error responses use problem details with a machine-readable code where available.";
            document.Servers = [new OpenApiServer { Url = context.ApplicationServices.GetRequiredService<IOptions<AppOriginOptions>>().Value.PublicUrl.TrimEnd('/') }];
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["personalKey"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", Description = "CarTrack personal API key, created in your account settings." },
                ["browserSession"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Cookie, Name = "__Host-CarTrack.Session", Description = "Regular Keycloak browser session (development cookie: CarTrack.Dev.Session)." },
                ["csrf"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Header, Name = CarTrackAuthenticationNames.CsrfHeader, Description = "Request token obtained from GET /auth/csrf, required for browser writes." },
            };
            return Task.CompletedTask;
        });
        options.AddSchemaTransformer((schema, context, _) =>
        {
            if (context.JsonTypeInfo.Type == typeof(HistoricalDateInput))
                schema.Description = "Known calendar components. A day requires a month; omit unknown components.";
            if (context.JsonTypeInfo.Type == typeof(ProblemDetails))
            {
                schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
                schema.Properties["code"] = new OpenApiSchema { Type = JsonSchemaType.String, Description = "CarTrack error code when available." };
                schema.Properties["existingVehicleId"] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid", Description = "Existing personal vehicle when provided for a VIN conflict." };
            }
            return Task.CompletedTask;
        });
        options.AddOperationTransformer((operation, context, _) =>
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;
            if (metadata.OfType<IAllowAnonymous>().Any()) return Task.CompletedTask;
            var policies = metadata.OfType<IAuthorizeData>().Select(data => data.Policy).ToArray();
            var browserOnly = policies.Contains(CarTrackAuthenticationNames.BrowserPolicy) || policies.Contains(CarTrackAuthenticationNames.AdminPolicy);
            var method = context.Description.HttpMethod;
            var isWrite = method is not ("GET" or "HEAD" or "OPTIONS" or "TRACE");
            var browser = new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("browserSession", context.Document)] = [] };
            if (isWrite) browser[new OpenApiSecuritySchemeReference("csrf", context.Document)] = [];
            operation.Security = browserOnly ? [browser] : [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("personalKey", context.Document)] = [] }, browser];
            operation.Description = (operation.Description ?? "") + (policies.Contains(CarTrackAuthenticationNames.AdminPolicy)
                ? " Requires an administrator's regular browser session." : browserOnly ? " Requires a regular browser session." : " Requires access to the relevant personal records.");
            operation.Responses ??= new OpenApiResponses();
            operation.Responses.TryAdd("401", Error("Authentication required or invalid credentials."));
            operation.Responses.TryAdd("403", Error("Access denied."));
            if (isWrite) operation.Responses.TryAdd("400", Error("Invalid request or missing browser CSRF token."));
            operation.Responses.TryAdd("503", Error("Service temporarily unavailable."));
            operation.Parameters ??= [];
            if (metadata.OfType<VersionContract>().LastOrDefault() is { } version)
            {
                if (version.RequiresMatch)
                {
                    operation.Parameters.Add(new OpenApiParameter { Name = "If-Match", In = ParameterLocation.Header, Required = true,
                        Description = "Quoted record version returned as ETag by the preceding read.", Schema = new OpenApiSchema { Type = JsonSchemaType.String } });
                    operation.Responses.TryAdd("428", Error("An If-Match header is required."));
                    operation.Responses.TryAdd("409", Error("The record has changed or conflicts with another record."));
                    operation.Responses.TryAdd("400", Error("The supplied version or input is invalid."));
                }
                if (version.ReturnsTag)
                    foreach (var response in operation.Responses.Where(item => item.Key is "200" or "201").Select(item => item.Value).OfType<OpenApiResponse>())
                    {
                        response.Headers ??= new Dictionary<string, IOpenApiHeader>();
                        response.Headers["ETag"] = new OpenApiHeader { Description = "Quoted record version.", Schema = new OpenApiSchema { Type = JsonSchemaType.String } };
                    }
            }

            if (context.Description.RelativePath?.StartsWith("api/v1", StringComparison.Ordinal) == true)
                operation.Parameters.Add(new OpenApiParameter { Name = "X-CarTrack-User", In = ParameterLocation.Header,
                Description = "Optional expected local account identifier. A different authenticated account receives HTTP 401.", Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" } });
            if (operation.RequestBody?.Content is { } content)
                foreach (var part in content.Where(item => item.Key is "application/zip" or "application/octet-stream" || item.Key.StartsWith("image/", StringComparison.Ordinal)))
                    part.Value.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" };
            foreach (var response in operation.Responses.Values)
                if (response.Content is { } responseContent)
                    foreach (var media in responseContent.Where(item => item.Key is "application/zip" or "image/webp"))
                        media.Value.Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" };
            return Task.CompletedTask;
        });
    });

    public static void UseCarTrackDocumentationSecurity(this WebApplication app) => app.Use(async (context, next) =>
    {
        if (context.Request.Path.StartsWithSegments("/scalar"))
        {
            context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self' 'unsafe-inline'; " +
                "style-src 'self' 'unsafe-inline'; connect-src 'self'; img-src 'self' data: blob:; font-src 'self' data:; " +
                "worker-src 'self' blob:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
        }
        await next(context);
    });

    public static void MapCarTrackDocumentation(this WebApplication app)
    {
        app.MapOpenApi().AllowAnonymous();
        app.MapScalarApiReference(options => options.WithTitle("CarTrack API")
            .DisableAgent().DisableTelemetry().DisableDefaultFonts().HideDeveloperTools()).AllowAnonymous();
        app.MapFallback("/openapi/{**path}", () => Results.NotFound()).AllowAnonymous();
        app.MapFallback("/scalar/{**path}", () => Results.NotFound()).AllowAnonymous();
    }

    private static OpenApiResponse Error(string description) => new()
    {
        Description = description,
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/problem+json"] = new() { Schema = new OpenApiSchema { Type = JsonSchemaType.Object,
                Properties = new Dictionary<string, IOpenApiSchema>
                {
                    ["type"] = new OpenApiSchema { Type = JsonSchemaType.String }, ["title"] = new OpenApiSchema { Type = JsonSchemaType.String },
                    ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer }, ["code"] = new OpenApiSchema { Type = JsonSchemaType.String },
                } } },
        },
    };
}
