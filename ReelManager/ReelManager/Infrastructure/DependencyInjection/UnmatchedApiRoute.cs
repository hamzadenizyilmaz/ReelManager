using System.Globalization;
using Microsoft.AspNetCore.Routing.Template;

namespace ReelManager.Infrastructure.DependencyInjection;

/// <summary>
/// Answers API addresses that no action accepted. The catch-all route hides the framework's own 405 and 415 answers,
/// so the reason is worked out here.
/// </summary>
internal static class UnmatchedApiRoute
{
    internal static Task HandleAsync(HttpContext context, EndpointDataSource source)
    {
        var known = source.Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>() is not null && Matches(e, context.Request.Path))
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList();
        if (known.Count == 0) return ErrorCatalog.WriteAsync(context, "API_ENDPOINT_NOT_FOUND", 404);
        if (known.Contains(context.Request.Method, StringComparer.OrdinalIgnoreCase)) return ErrorCatalog.WriteAsync(context, "MEDIA_TYPE", 415);
        context.Response.Headers.Allow = string.Join(", ", known);
        return ErrorCatalog.WriteAsync(context, "METHOD_NOT_ALLOWED", 405);
    }

    private static bool Matches(RouteEndpoint endpoint, PathString path)
    {
        var pattern = endpoint.RoutePattern;
        var values = new RouteValueDictionary();
        return pattern.RawText is not null && new TemplateMatcher(TemplateParser.Parse(pattern.RawText), new RouteValueDictionary()).TryMatch(path, values) &&
            pattern.ParameterPolicies.All(p => p.Value.All(policy => policy.Content != "long") ||
                long.TryParse(values[p.Key]?.ToString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _));
    }
}
