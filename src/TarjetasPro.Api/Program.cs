using Microsoft.AspNetCore.DataProtection;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;
using TarjetasPro.Api.Security;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Auth;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(o => o.Filters.Add<TarjetasPro.Api.Security.AuditFilter>())
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        o.JsonSerializerOptions.Converters.Add(new TarjetasPro.Api.UtcDateTimeConverter());
    });
builder.Services.AddOpenApi();
// Los secretos de Google se guardan cifrados con estas llaves. En producción, apunta DataProtection:KeysPath a una carpeta que persista (si no, al redesplegar habría que volver a vincular Drive).
var dpb = builder.Services.AddDataProtection().SetApplicationName("KARSHA");
if (builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath) dpb.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
builder.Services.AddInfrastructure(builder.Configuration);

var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key debe tener al menos 32 caracteres (usa user-secrets).");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            NameClaimType = "name",
        };
    });
builder.Services.AddAuthorization(o => o.AddPermissionPolicies());

var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddSingleton<TarjetasPro.Api.Presence.PresenceTracker>();
// Fotos de clientes: en Azure Blob si hay Storage:Blob:ConnectionString; si no, en wwwroot/uploads.
builder.Services.AddSingleton<TarjetasPro.Api.Storage.UploadStore>();
builder.Services.AddHostedService<TarjetasPro.Api.Storage.UploadSyncService>();
// Gasto de Azure para Admin (solo lectura, ver AzureCostService).
builder.Services.AddHttpClient(nameof(TarjetasPro.Api.Costs.AzureCostService), c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton<TarjetasPro.Api.Costs.AzureCostService>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()
        .WithExposedHeaders("Retry-After"))); // la página pública lo lee para saber cuándo reintentar

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Sin cuerpo, la pantalla no sabía qué decir: se manda el mensaje y cuánto esperar.
    o.OnRejected = async (ctx, ct) =>
    {
        var wait = ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var ra) ? (int)Math.Ceiling(ra.TotalSeconds) : 300;
        ctx.HttpContext.Response.Headers.RetryAfter = wait.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var min = Math.Max(1, (int)Math.Ceiling(wait / 60.0));
        await ctx.HttpContext.Response.WriteAsJsonAsync(new { errors = new[] { $"Demasiados intentos seguidos. Espera {min} {(min == 1 ? "minuto" : "minutos")} y vuelve a probar." } }, ct);
    };
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(10) }));
    // Login / confirmación / login social: frena fuerza bruta (por IP). Cada cuenta ya se bloquea sola tras 5 fallos (Identity Lockout),
    // así que el tope por IP puede ser holgado: una oficina o un café con el mismo wifi no queda fuera por los errores de otros.
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(5) }));
    // Fotos del álbum: en una fiesta muchos invitados comparten el wifi (misma IP), por eso el tope es alto pero frena abusos.
    o.AddPolicy("album", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(10) }));
    // Abrir una tarjeta, invitación o álbum: en un salón todos los invitados comparten el wifi (misma IP) y la abren a la vez.
    // Va en su propio cupo, más alto, para que leer no se coma el de confirmar/visitas ni muestre la invitación como caída.
    o.AddPolicy("public-read", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("public", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));
});

if (!builder.Environment.IsDevelopment() &&
    string.Equals(builder.Configuration["Payments:Provider"], "Simulated", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("El proveedor de pagos 'Simulated' solo se permite en Development.");

builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);

var app = builder.Build();
app.UseMiddleware<TarjetasPro.Api.Security.ErrorCaptureMiddleware>();
app.UseMiddleware<TarjetasPro.Api.Security.SecurityHeadersMiddleware>();
if (!app.Environment.IsDevelopment()) app.UseHsts();

// Para el health check de Azure y monitores de disponibilidad: sin sesión y sin tocar datos sensibles.
app.MapGet("/health", async (TarjetasPro.Infrastructure.AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "ok" })
        : Results.Json(new { status = "db" }, statusCode: StatusCodes.Status503ServiceUnavailable));

await DbSeeder.SeedAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// /gfx/...jpg?w=360 → miniatura (ver GfxThumbs); sin «w» pasa a los archivos normales.
TarjetasPro.Api.GfxThumbs.Use(app);
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Las fotos y gráficos se pueden leer desde el editor (quitar fondo en el navegador).
        ctx.Context.Response.Headers["Access-Control-Allow-Origin"] = "*";
        // Los gráficos casi no cambian: el navegador no tiene que volver a preguntar en cada vista.
        if (ctx.Context.Request.Path.StartsWithSegments("/gfx"))
            ctx.Context.Response.Headers.CacheControl = TarjetasPro.Api.GfxThumbs.CacheControl;
    },
});
app.UseCors();
// Imágenes guardadas en Drive: se entregan desde aquí (el archivo no es público en Drive). Las locales ya las sirvió UseStaticFiles.
app.MapGet("/uploads/drive-{id}.{ext}", async (string id, string ext, TarjetasPro.Infrastructure.Storage.DriveLinkService drive, HttpContext ctx, CancellationToken ct) =>
{
    if (id.Length is < 10 or > 100 || !id.All(c => char.IsLetterOrDigit(c) || c is '-' or '_') || ext is not ("jpg" or "png" or "webp"))
        return Results.NotFound();
    var file = await drive.OpenAsync(id, ct);
    if (file is null) return Results.NotFound();
    ctx.Response.Headers["Access-Control-Allow-Origin"] = "*";
    ctx.Response.Headers.CacheControl = "public, max-age=604800, immutable";
    return Results.File(file.Value.Stream, file.Value.ContentType);
});
// Fotos que ya no están en disco (se guardaron en Blob, o una publicación limpió la carpeta): se manda al navegador a Blob,
// que las entrega directo. Las que siguen en disco ya las sirvió UseStaticFiles; las de Drive, la ruta de arriba.
app.MapGet("/uploads/{**name}", (string name, TarjetasPro.Api.Storage.UploadStore store, HttpContext ctx) =>
{
    if (TarjetasPro.Api.Storage.UploadStore.SafeName(name) is null) return Results.NotFound();
    ctx.Response.Headers["Access-Control-Allow-Origin"] = "*";
    // Sin Blob (en local) la foto se entrega desde el disco: como esta ruta ya coincidió, UseStaticFiles la deja pasar sin servirla.
    if (store.BlobUrl(name) is not { } url)
        return store.LocalPath(name) is { } file ? Results.File(file, TarjetasPro.Api.Storage.UploadStore.MimeOf(name)) : Results.NotFound();
    ctx.Response.Headers.CacheControl = "public, max-age=604800";
    return Results.Redirect(url);
});
// Detrás del proxy de Azure, toma la IP real del cliente: sin esto todas las personas comparten el límite de intentos.
// Si la plataforma ya lo hace (ASPNETCORE_FORWARDEDHEADERS_ENABLED) no se repite: la segunda vuelta leería un dato que escribe el cliente.
if (!string.Equals(app.Configuration["FORWARDEDHEADERS_ENABLED"], "true", StringComparison.OrdinalIgnoreCase))
{
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                         | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1, // solo el último dato, el que agrega el proxy
    };
    // Por defecto solo se confía en la propia máquina («{ }» no vacía la lista). A la API solo se llega por el proxy.
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownProxies.Clear();
    app.UseForwardedHeaders(forwarded);
}
app.UseRateLimiter();
app.UseAuthentication();
// «Ver como cliente» es solo lectura: con esa sesión se rechaza todo lo que cambie datos (salvo vistas previas y cotizaciones).
app.Use(async (ctx, next) =>
{
    var m = ctx.Request.Method;
    if (ctx.User.HasClaim(c => c.Type == TarjetasPro.Domain.Security.ViewAs.AdminClaim)
        && !HttpMethods.IsGet(m) && !HttpMethods.IsHead(m) && !HttpMethods.IsOptions(m)
        && !TarjetasPro.Domain.Security.ViewAs.ReadOnlyPosts.Any(p => ctx.Request.Path.Equals(p, StringComparison.OrdinalIgnoreCase)))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { errors = new[] { "Estás viendo como cliente: es solo lectura, no se puede cambiar nada." } });
        return;
    }
    await next();
});
app.UseAuthorization();
app.MapControllers();

app.Run();
