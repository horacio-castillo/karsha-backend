using Microsoft.Extensions.FileProviders;
using SkiaSharp;

namespace TarjetasPro.Api;

/// <summary>
/// Miniaturas de las fotos de /gfx: <c>/gfx/invitacion/xxx.jpg?w=360</c> entrega la foto reducida (la galería no necesita bajar la de 170 KB para dibujar un cuadrito).
/// Solo se aceptan unos anchos fijos (nadie puede pedir tamaños raros) y cada miniatura se genera una vez y se guarda en disco.
/// Sin <c>w</c>, o con un ancho no permitido, se entrega la foto completa como siempre.
/// </summary>
public static class GfxThumbs
{
    public static readonly int[] Widths = [200, 360, 720];

    /// <summary>Un día: si se cambia una foto con el mismo nombre, en poco tiempo se ve la nueva.</summary>
    public const string CacheControl = "public, max-age=86400";

    private static readonly SemaphoreSlim Gate = new(2);

    public static bool TryWidth(string? raw, out int width) =>
        int.TryParse(raw, out width) && Array.IndexOf(Widths, width) >= 0;

    /// <summary>Reduce un JPG al ancho dado (sin agrandar nunca). Devuelve null si no es una imagen válida.</summary>
    public static byte[]? Resize(byte[] source, int width)
    {
        SKBitmap? original;
        // Con un archivo dañado esta versión de SkiaSharp lanza error en lugar de devolver null.
        try { original = SKBitmap.Decode(source); } catch (ArgumentException) { return null; }
        if (original is null) return null;
        using var _ = original;
        var scale = Math.Min(1.0, (double)width / original.Width);
        var info = new SKImageInfo(Math.Max(1, (int)Math.Round(original.Width * scale)), Math.Max(1, (int)Math.Round(original.Height * scale)));
        using var surface = SKSurface.Create(info);
        surface.Canvas.Clear(SKColors.White);
        using (var img = SKImage.FromBitmap(original))
            surface.Canvas.DrawImage(img, new SKRect(0, 0, info.Width, info.Height), new SKSamplingOptions(SKCubicResampler.Mitchell));
        using var snap = surface.Snapshot();
        using var jpg = snap.Encode(SKEncodedImageFormat.Jpeg, 80);
        return jpg.ToArray();
    }

    /// <summary>Middleware: atiende <c>?w=</c> en las fotos .jpg de /gfx; todo lo demás sigue al siguiente paso.</summary>
    public static void Use(WebApplication app)
    {
        var cacheDir = Path.Combine(Path.GetTempPath(), "karsha-thumbs");
        Directory.CreateDirectory(cacheDir);

        app.Use(async (ctx, next) =>
        {
            var path = ctx.Request.Path.Value ?? "";
            if (!(HttpMethods.IsGet(ctx.Request.Method) || HttpMethods.IsHead(ctx.Request.Method))
                || !path.StartsWith("/gfx/", StringComparison.OrdinalIgnoreCase)
                || !path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                || !TryWidth(ctx.Request.Query["w"], out var w))
            {
                await next();
                return;
            }

            // El proveedor de archivos rechaza rutas con «..», así que no se puede salir de wwwroot.
            var file = app.Environment.WebRootFileProvider.GetFileInfo(path);
            if (!file.Exists || file.PhysicalPath is null) { await next(); return; }

            var key = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(
                System.Text.Encoding.UTF8.GetBytes($"{path.ToLowerInvariant()}|{w}|{file.LastModified.UtcTicks}")));
            var cached = Path.Combine(cacheDir, key + ".jpg");

            if (!File.Exists(cached))
            {
                await Gate.WaitAsync(ctx.RequestAborted);
                try
                {
                    if (!File.Exists(cached))
                    {
                        var bytes = Resize(await File.ReadAllBytesAsync(file.PhysicalPath, ctx.RequestAborted), w);
                        if (bytes is null) { await next(); return; }
                        var tmp = cached + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        await File.WriteAllBytesAsync(tmp, bytes, ctx.RequestAborted);
                        File.Move(tmp, cached, overwrite: true);
                    }
                }
                finally { Gate.Release(); }
            }

            ctx.Response.Headers["Access-Control-Allow-Origin"] = "*";
            ctx.Response.Headers.CacheControl = CacheControl;
            ctx.Response.ContentType = "image/jpeg";
            await ctx.Response.SendFileAsync(new PhysicalFileProvider(cacheDir).GetFileInfo(key + ".jpg"), ctx.RequestAborted);
        });
    }
}
