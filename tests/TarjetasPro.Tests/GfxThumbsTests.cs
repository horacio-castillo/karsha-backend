using SkiaSharp;
using TarjetasPro.Api;

namespace TarjetasPro.Tests;

/// <summary>Miniaturas de /gfx: solo anchos permitidos, nunca se agranda y el resultado es un JPG válido más ligero.</summary>
public class GfxThumbsTests
{
    private static byte[] Jpg(int w, int h)
    {
        using var bmp = new SKBitmap(w, h);
        using var canvas = new SKCanvas(bmp);
        // Un degradado, para que el JPG pese algo y la reducción se note.
        using var paint = new SKPaint { Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h), [SKColors.Red, SKColors.Blue], SKShaderTileMode.Clamp) };
        canvas.DrawRect(0, 0, w, h, paint);
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Jpeg, 95).ToArray();
    }

    [Theory]
    [InlineData("200", true)]
    [InlineData("360", true)]
    [InlineData("720", true)]
    [InlineData("361", false)]
    [InlineData("0", false)]
    [InlineData("-5", false)]
    [InlineData("99999", false)]
    [InlineData("abc", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Solo_acepta_los_anchos_permitidos(string? raw, bool ok) =>
        Assert.Equal(ok, GfxThumbs.TryWidth(raw, out _));

    [Fact]
    public void Reduce_al_ancho_pedido_y_conserva_la_proporcion()
    {
        var original = Jpg(900, 1350);
        var chica = GfxThumbs.Resize(original, 360)!;
        using var bmp = SKBitmap.Decode(chica);
        Assert.Equal(360, bmp.Width);
        Assert.Equal(540, bmp.Height);
        Assert.True(chica.Length < original.Length);
    }

    [Fact]
    public void No_agranda_una_foto_que_ya_es_mas_chica()
    {
        using var bmp = SKBitmap.Decode(GfxThumbs.Resize(Jpg(150, 200), 720)!);
        Assert.Equal(150, bmp.Width);
        Assert.Equal(200, bmp.Height);
    }

    [Fact]
    public void Un_archivo_que_no_es_imagen_devuelve_null() =>
        Assert.Null(GfxThumbs.Resize("esto no es una foto"u8.ToArray(), 360));
}
