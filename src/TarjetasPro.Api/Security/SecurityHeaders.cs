namespace TarjetasPro.Api.Security;

/// <summary>
/// Cabeceras de seguridad para todas las respuestas de la API.
/// La API casi solo devuelve JSON e imágenes; las pocas páginas HTML (vista para compartir) necesitan su script de redirección.
/// </summary>
public class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string JsonCsp = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    private const string HtmlCsp = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src * data:; frame-src 'self'; frame-ancestors 'self'; base-uri 'none'; form-action 'none'";

    public Task InvokeAsync(HttpContext ctx)
    {
        ctx.Response.OnStarting(() =>
        {
            var h = ctx.Response.Headers;
            h.XContentTypeOptions = "nosniff";
            h.XFrameOptions = "SAMEORIGIN";
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
            var html = ctx.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true;
            h.ContentSecurityPolicy = html ? HtmlCsp : JsonCsp;
            return Task.CompletedTask;
        });
        return next(ctx);
    }
}
