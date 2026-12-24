using Microsoft.Extensions.Options;
using System.Security.Cryptography;

namespace Spikylin.Features.Shared;

public sealed class SecurityHeadersMiddleware(RequestDelegate next, IOptions<S3Options> s3Options)
{
    public const string ScriptNonceKey = "ScriptNonce";

    private readonly string contentSecurityPolicy = BuildContentSecurityPolicy(s3Options.Value.WebsiteEndpoint);

    public async Task InvokeAsync(HttpContext context)
    {
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
        context.Items[ScriptNonceKey] = nonce;

        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["Content-Security-Policy"] = contentSecurityPolicy.Replace("{nonce}", nonce, StringComparison.Ordinal);

        await next(context).ConfigureAwait(false);
    }

    private static string BuildContentSecurityPolicy(string websiteEndpoint)
    {
        var imageSource = new Uri(websiteEndpoint).GetLeftPart(UriPartial.Authority);
        return "default-src 'self'; "
            + "base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; "
            + "script-src 'self' https://cdn.jsdelivr.net 'nonce-{nonce}'; "
            + "style-src 'self' 'unsafe-inline' https://cdnjs.cloudflare.com; "
            + $"img-src 'self' data: {imageSource}; "
            + "font-src 'self' data: https://cdnjs.cloudflare.com; "
            + "connect-src 'self'; upgrade-insecure-requests";
    }
}
