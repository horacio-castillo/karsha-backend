using QRCoder;
using SkiaSharp;

namespace TarjetasPro.Api;

/// <summary>
/// Imagen para compartir (1200×630) de una tarjeta sin foto ni logo: nombre, puesto, enlace y QR.
/// Antes salía el logo genérico de KARSHA; así en WhatsApp se ve de quién es la tarjeta.
/// La letra va incluida (Assets/fonts, Inter, licencia OFL) porque el servidor Linux de Azure no trae fuentes.
/// </summary>
public static class OgCardImage
{
    public const int W = 1200, H = 630;

    private static readonly Lazy<SKTypeface> Bold = new(() => Load("Inter-Bold.ttf"));
    private static readonly Lazy<SKTypeface> Regular = new(() => Load("Inter-Regular.ttf"));
    private static SKTypeface Load(string file) =>
        SKTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "Assets", "fonts", file)) ?? SKTypeface.Default;

    private static readonly SKColor Ink = SKColor.Parse("#0b0f14");
    private static readonly SKColor Mute = SKColor.Parse("#b9c3cf");
    private static readonly SKColor Accent = SKColor.Parse("#7cc4ff");

    public static byte[] Render(string name, string? role, string url)
    {
        using var surface = SKSurface.Create(new SKImageInfo(W, H));
        var c = surface.Canvas;
        c.Clear(Ink);

        // Luz suave en la esquina: da profundidad sin competir con el texto.
        using (var glow = new SKPaint { IsAntialias = true })
        {
            glow.Shader = SKShader.CreateRadialGradient(new SKPoint(140, 60), 720,
                [SKColor.Parse("#1747d1").WithAlpha(150), SKColors.Transparent], SKShaderTileMode.Clamp);
            c.DrawRect(0, 0, W, H, glow);
        }

        const float left = 80, textMax = 640;
        using var white = new SKPaint { IsAntialias = true, Color = SKColors.White };
        using var mute = new SKPaint { IsAntialias = true, Color = Mute };
        using var accent = new SKPaint { IsAntialias = true, Color = Accent };

        using (var brand = new SKFont(Bold.Value, 30))
            DrawSpaced(c, "KARSHA", left, 112, brand, new SKPaint { IsAntialias = true, Color = SKColors.White.WithAlpha(200) }, 6);

        // Nombre: lo más grande que quepa en 2 renglones.
        var size = 96f;
        List<string> lines;
        while (true)
        {
            using var f = new SKFont(Bold.Value, size);
            lines = Wrap(name, f, textMax, 2);
            var cut = lines.Any(l => l.EndsWith('…')) && !name.EndsWith('…');
            if (!cut || size <= 48) break;
            size -= 4;
        }
        var y = 250f;
        using (var nameFont = new SKFont(Bold.Value, size))
            foreach (var l in lines) { c.DrawText(l, left, y, SKTextAlign.Left, nameFont, white); y += size * 1.08f; }

        if (!string.IsNullOrWhiteSpace(role))
        {
            using var rf = new SKFont(Regular.Value, 36);
            y += 6;
            // Con nombre de 2 renglones, el puesto va en 1 para no pegarse al enlace de abajo.
            foreach (var l in Wrap(role!, rf, textMax, lines.Count > 1 ? 1 : 2)) { c.DrawText(l, left, y, SKTextAlign.Left, rf, mute); y += 46; }
        }

        var host = url.Replace("https://", "").Replace("http://", "");
        using (var uf = new SKFont(Bold.Value, 32))
            c.DrawText(Fit(host, uf, textMax), left, H - 80, SKTextAlign.Left, uf, accent);

        // QR en una tarjeta blanca: se puede escanear directo desde la vista previa.
        const float box = 320, bx = W - 80 - box, by = (H - box) / 2;
        using (var card = new SKPaint { IsAntialias = true, Color = SKColors.White })
            c.DrawRoundRect(bx, by, box, box, 28, 28, card);
        using (var gen = new QRCodeGenerator())
        using (var data = gen.CreateQrCode(url, QRCodeGenerator.ECCLevel.M))
        using (var qr = SKBitmap.Decode(new PngByteQRCode(data).GetGraphic(10, [11, 15, 20], [255, 255, 255])))
        using (var img = SKImage.FromBitmap(qr))
            c.DrawImage(img, new SKRect(bx + 24, by + 24, bx + box - 24, by + box - 24), new SKSamplingOptions(SKFilterMode.Nearest));

        using var snap = surface.Snapshot();
        using var jpg = snap.Encode(SKEncodedImageFormat.Jpeg, 88);
        return jpg.ToArray();
    }

    private static void DrawSpaced(SKCanvas c, string text, float x, float y, SKFont f, SKPaint p, float spacing)
    {
        foreach (var ch in text)
        {
            var s = ch.ToString();
            c.DrawText(s, x, y, SKTextAlign.Left, f, p);
            x += f.MeasureText(s) + spacing;
        }
        p.Dispose();
    }

    /// <summary>Parte en renglones por palabras; el último se recorta con «…» si no cabe.</summary>
    private static List<string> Wrap(string text, SKFont f, float max, int maxLines)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var cur = "";
        foreach (var w in words)
        {
            var next = cur.Length == 0 ? w : cur + " " + w;
            if (f.MeasureText(next) <= max || cur.Length == 0) { cur = next; continue; }
            lines.Add(cur);
            cur = w;
        }
        if (cur.Length > 0) lines.Add(cur);
        if (lines.Count > maxLines)
        {
            lines = lines.Take(maxLines).ToList();
            lines[^1] += "…";
        }
        if (lines.Count == maxLines || lines.Count == 1) lines[^1] = Fit(lines[^1], f, max);
        return lines;
    }

    private static string Fit(string s, SKFont f, float max)
    {
        if (f.MeasureText(s) <= max) return s;
        while (s.Length > 1 && f.MeasureText(s + "…") > max) s = s[..^1];
        return s.TrimEnd() + "…";
    }
}
