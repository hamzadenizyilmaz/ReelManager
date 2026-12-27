namespace ReelManager.Infrastructure.Authentication;

/// <summary>Browser session cookie. The JWT is never exposed to scripts.</summary>
internal static class SessionCookie
{
    internal static void Append(HttpContext context, CookieAuthOptions options, string token) =>
        context.Response.Cookies.Append(options.Name, token, Build(context, DateTimeOffset.UtcNow.Add(Lifetime(options))));

    internal static void Delete(HttpContext context, CookieAuthOptions options) =>
        context.Response.Cookies.Delete(options.Name, Build(context, null));

    internal static TimeSpan Lifetime(CookieAuthOptions options) => TimeSpan.FromMinutes(Math.Clamp(options.ExpirationMinutes, 15, 43200));

    private static CookieOptions Build(HttpContext context, DateTimeOffset? expires) => new()
    {
        HttpOnly = true, Secure = context.Request.IsHttps, SameSite = SameSiteMode.Strict, Path = "/", Expires = expires
    };
}
