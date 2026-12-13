using SkiaSharp;
using TarjetasPro.Api;
using Xunit;

namespace TarjetasPro.Tests;

/// <summary>Imagen de vista previa al compartir por WhatsApp (og.jpg).</summary>
public class OgCardImageTests
{
    private static byte[] Photo(int w, int h)
    {
        using var surface = SKSurface.Create(new SKImageInfo(w, h));
        surface.Canvas.Clear(SKColors.SteelBlue);
        using var p = new SKPaint { Color = SKColors.Orange, IsAntialias = true };
        surface.Canvas.DrawCircle(w / 2f, h / 2f, Math.Min(w, h) / 3f, p);
        using var snap = surface.Snapshot();
        return snap.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    private static SKBitmap Render(byte[]? photo)
    {
        var jpg = OgCardImage.Render("Andrea", "Ejecutiva de ventas · KARSHA", "https://karsha.mx/andrea-ventas", photo);
        var out_ = Environment.GetEnvironmentVariable("OG_TEST_OUT");
        if (!string.IsNullOrEmpty(out_)) File.WriteAllBytes(Path.Combine(out_, $"og-{(photo is null ? "qr" : "foto")}-{Guid.NewGuid():N}.jpg"), jpg);
        return SKBitmap.Decode(jpg);
    }

    [Theory]
    [InlineData(300, 300)]   // retrato cuadrado
    [InlineData(480, 270)]   // portada o logo ancho: entra completo sobre blanco
    [InlineData(200, 900)]   // muy alta
    public void ConFoto_Mide1200x630YLaFotoQuedaALaDerecha(int w, int h)
    {
        using var bmp = Render(Photo(w, h));
        Assert.Equal(OgCardImage.W, bmp.Width);
        Assert.Equal(OgCardImage.H, bmp.Height);
        // Al centro del cuadro de la foto hay color de la foto (naranja), no el fondo oscuro.
        var c = bmp.GetPixel(OgCardImage.W - 70 - 200, OgCardImage.H / 2);
        Assert.True(c.Red > 180 && c.Green > 100 && c.Blue < 120, $"centro {c}");
    }

    [Fact]
    public void FotoIlegible_SaleElQr()
    {
        using var bmp = Render([1, 2, 3, 4]);
        Assert.Equal(OgCardImage.W, bmp.Width);
        // El cuadro del QR es blanco en su borde.
        var c = bmp.GetPixel(OgCardImage.W - 80 - 320 + 8, OgCardImage.H / 2);
        Assert.True(c.Red > 240 && c.Green > 240 && c.Blue > 240, $"borde QR {c}");
    }

    [Theory]
    [InlineData("#fff0f5", "#d6336c", true)]   // rosa claro: fondo claro, letra oscura
    [InlineData("#0b1220", "#3b82f6", false)]  // noche: fondo oscuro, letra blanca
    [InlineData(null, "#7c3aed", false)]       // solo acento: fondo muy oscuro del mismo tono
    [InlineData("rojo", "nada", false)]        // colores inválidos: el oscuro de KARSHA
    public void UsaLosColoresDeLaTarjeta(string? bg, string? accent, bool claro)
    {
        var jpg = OgCardImage.Render("Andrea", "Ventas", "https://karsha.mx/andrea", null, bg, accent);
        using var bmp = SKBitmap.Decode(jpg);
        // Esquina inferior derecha: solo fondo (lejos del brillo, del texto y del QR).
        var c = bmp.GetPixel(OgCardImage.W - 10, OgCardImage.H - 10);
        var luz = (c.Red + c.Green + c.Blue) / 3;
        Assert.True(claro ? luz > 200 : luz < 90, $"fondo {c}");
    }
}
