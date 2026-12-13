using QRCoder;
using SkiaSharp;

namespace TarjetasPro.Api;

/// <summary>
/// Imagen para compartir (1200×630): nombre, puesto y enlace a la izquierda; a la derecha la foto (o logo) de la tarjeta
/// y, si no tiene, el QR, con el fondo y el acento de la tarjeta (letra clara u oscura según el fondo). Antes se mandaba la foto subida tal cual y en WhatsApp salía recortada o con bordes vacíos.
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
    private static readonly SKColor DefaultAccent = SKColor.Parse("#1747d1");

    /// <param name="bg">Fondo de la tarjeta (hex). Sin él se usa un tono muy oscuro de <paramref name="accent"/>.</param>
    /// <param name="accent">Color principal de la tarjeta (botones). Sin él, el azul de KARSHA.</param>
    public static byte[] Render(string name, string? role, string url, byte[]? photo = null, string? bg = null, string? accent = null)
    {
        var (back, acc) = Colors(bg, accent);
        var dark = Contrast(SKColors.White, back) >= Contrast(Ink, back); // letra blanca o negra, la que se lea mejor
        var ink = dark ? SKColors.White : Ink;
        var link = Contrast(acc, back) >= 3 ? acc : ink;

        using var surface = SKSurface.Create(new SKImageInfo(W, H));
        var c = surface.Canvas;
        c.Clear(back);

        // Luz suave del color de la tarjeta en la esquina: da profundidad sin competir con el texto.
        using (var glow = new SKPaint { IsAntialias = true })
        {
            glow.Shader = SKShader.CreateRadialGradient(new SKPoint(140, 60), 720,
                [acc.WithAlpha(dark ? (byte)150 : (byte)70), SKColors.Transparent], SKShaderTileMode.Clamp);
            c.DrawRect(0, 0, W, H, glow);
        }

        const float left = 80, textMax = 640;
        using var white = new SKPaint { IsAntialias = true, Color = ink };
        using var mute = new SKPaint { IsAntialias = true, Color = ink.WithAlpha(dark ? (byte)200 : (byte)180) };
        using var accentPaint = new SKPaint { IsAntialias = true, Color = link };

        using (var brand = new SKFont(Bold.Value, 30))
            DrawSpaced(c, "KARSHA", left, 112, brand, new SKPaint { IsAntialias = true, Color = ink.WithAlpha(200) }, 6);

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
            c.DrawText(Fit(host, uf, textMax), left, H - 80, SKTextAlign.Left, uf, accentPaint);

        using var pic = Decode(photo);
        if (pic is not null && pic.Width > 0 && pic.Height > 0) { DrawPhoto(c, pic); return Encode(surface); }

        // QR en una tarjeta blanca: se puede escanear directo desde la vista previa.
        const float box = 320, bx = W - 80 - box, by = (H - box) / 2;
        if (!dark)
            using (var shadow = new SKPaint { IsAntialias = true, Color = SKColors.Black.WithAlpha(40), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 18) })
                c.DrawRoundRect(bx, by + 10, box, box, 28, 28, shadow);
        using (var card = new SKPaint { IsAntialias = true, Color = SKColors.White })
            c.DrawRoundRect(bx, by, box, box, 28, 28, card);
        using (var gen = new QRCodeGenerator())
        using (var data = gen.CreateQrCode(url, QRCodeGenerator.ECCLevel.M))
        using (var qr = SKBitmap.Decode(new PngByteQRCode(data).GetGraphic(10, [11, 15, 20], [255, 255, 255])))
        using (var img = SKImage.FromBitmap(qr))
            c.DrawImage(img, new SKRect(bx + 24, by + 24, bx + box - 24, by + box - 24), new SKSamplingOptions(SKFilterMode.Nearest));

        return Encode(surface);
    }

    /// <summary>Fondo y acento a partir de los colores de la tarjeta (hex «#rrggbb» o «#rgb»; lo demás se ignora).</summary>
    private static (SKColor Bg, SKColor Accent) Colors(string? bg, string? accent)
    {
        var acc = Hex(accent) ?? DefaultAccent;
        if (Hex(bg) is { } b) return (b, acc);
        return (Mix(acc, Ink, .82f), acc);
    }

    private static SKColor? Hex(string? s) =>
        s is { Length: 4 or 7 } && s[0] == '#' && SKColor.TryParse(s, out var c) ? c.WithAlpha(255) : null;

    private static SKColor Mix(SKColor a, SKColor b, float t) => new(
        (byte)(a.Red + (b.Red - a.Red) * t), (byte)(a.Green + (b.Green - a.Green) * t), (byte)(a.Blue + (b.Blue - a.Blue) * t));

    /// <summary>Luminancia relativa (WCAG), de 0 (negro) a 1 (blanco).</summary>
    private static double Luma(SKColor c)
    {
        static double Lin(byte v) { var x = v / 255.0; return x <= .03928 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4); }
        return .2126 * Lin(c.Red) + .7152 * Lin(c.Green) + .0722 * Lin(c.Blue);
    }

    private static double Contrast(SKColor a, SKColor b)
    {
        var (l1, l2) = (Luma(a), Luma(b));
        return (Math.Max(l1, l2) + .05) / (Math.Min(l1, l2) + .05);
    }

    /// <summary>Lee la foto; si viene dañada o en un formato que Skia no entiende, null (y sale el QR).</summary>
    private static SKBitmap? Decode(byte[]? photo)
    {
        if (photo is not { Length: > 0 }) return null;
        try { return SKBitmap.Decode(photo); } catch (ArgumentException) { return null; }
    }

    private static byte[] Encode(SKSurface surface)
    {
        using var snap = surface.Snapshot();
        using var jpg = snap.Encode(SKEncodedImageFormat.Jpeg, 88);
        return jpg.ToArray();
    }

    /// <summary>
    /// Foto en un cuadro redondeado a la derecha. Una foto casi cuadrada o vertical (retrato) llena el cuadro;
    /// una muy ancha o muy alta (logo, portada) entra completa sobre blanco para no cortarla.
    /// </summary>
    private static void DrawPhoto(SKCanvas c, SKBitmap pic)
    {
        const float box = 400, bx = W - 70 - box, by = (H - box) / 2, r = 36;
        var rect = new SKRect(bx, by, bx + box, by + box);
        var ratio = (float)pic.Width / pic.Height;
        var fill = ratio is >= 0.6f and <= 1.4f;

        using (var shadow = new SKPaint { IsAntialias = true, Color = SKColors.Black.WithAlpha(110), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 24) })
            c.DrawRoundRect(bx, by + 14, box, box, r, r, shadow);
        c.Save();
        using (var clip = new SKRoundRect(rect, r, r)) c.ClipRoundRect(clip, SKClipOperation.Intersect, true);
        c.Clear(SKColors.White);
        SKRect src;
        SKRect dst = rect;
        if (fill)
        {
            // Recorte al centro, un poco cargado hacia arriba para no cortar la cara.
            var side = Math.Min(pic.Width, pic.Height);
            var sx = (pic.Width - side) / 2f;
            var sy = (pic.Height - side) * 0.3f;
            src = new SKRect(sx, sy, sx + side, sy + side);
        }
        else
        {
            src = new SKRect(0, 0, pic.Width, pic.Height);
            const float pad = 36;
            var inner = box - pad * 2;
            var (w, h) = ratio > 1 ? (inner, inner / ratio) : (inner * ratio, inner);
            dst = new SKRect(bx + (box - w) / 2, by + (box - h) / 2, bx + (box + w) / 2, by + (box + h) / 2);
        }
        using (var img = SKImage.FromBitmap(pic))
            c.DrawImage(img, src, dst, new SKSamplingOptions(SKCubicResampler.Mitchell));
        c.Restore();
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
