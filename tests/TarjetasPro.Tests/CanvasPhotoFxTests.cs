using TarjetasPro.Application.Canvas;

namespace TarjetasPro.Tests;

/// <summary>Degradado sobre foto y filtros de un clic: se limpian al guardar y salen en la tarjeta pública.</summary>
public class CanvasPhotoFxTests
{
    private static CanvasEl Photo(string? over, string? dir, double amt = .7, string? filter = null) =>
        new("p1", "image", 0, 0, 390, 400, Src: "/gfx/tarjeta/x-barberia.jpg", Over: over, OverDir: dir, OverAmt: amt, Filter: filter);

    [Fact]
    public void Sanitize_acepta_degradado_y_filtro_validos()
    {
        var e = CanvasRules.Sanitize(new CanvasDoc(800, "#ffffff", null, [Photo("#0b0f14", "abajo", 2, "bn")])).Els[0];
        Assert.Equal("#0b0f14", e.Over);
        Assert.Equal("abajo", e.OverDir);
        Assert.Equal(1, e.OverAmt);
        Assert.Equal("bn", e.Filter);
    }

    [Fact]
    public void Sanitize_descarta_valores_inventados()
    {
        var e = CanvasRules.Sanitize(new CanvasDoc(800, "#ffffff", null, [Photo("red;x:1", "abajo", .5, "url(x)")])).Els[0];
        Assert.Null(e.Over);
        Assert.Null(e.OverDir);
        Assert.Null(e.Filter);
        var t = CanvasRules.Sanitize(new CanvasDoc(800, "#ffffff", null, [new CanvasEl("t1", "text", 0, 0, 100, 40, Text: "Hola", Over: "#000000", OverDir: "abajo", Filter: "bn")])).Els[0];
        Assert.Null(t.Over);
        Assert.Null(t.Filter);
    }

    [Fact]
    public void Render_pinta_capa_de_degradado_y_filtro()
    {
        var d = CanvasRules.Sanitize(new CanvasDoc(800, "#ffffff", null, [Photo("#112233", "abajo", 1, "calido")]));
        var html = CanvasRules.Render(d, "https://api.karsha.mx", false);
        Assert.Contains("linear-gradient(180deg,#11223300 35%,#112233ff 100%)", html);
        Assert.Contains("pointer-events:none", html);
        Assert.Contains("filter:" + CanvasRules.Filters["calido"], html);
    }

    [Fact]
    public void Foto_movida_mas_alla_del_borde_sale_igual_en_la_tarjeta()
    {
        var d = CanvasRules.Sanitize(new CanvasDoc(800, "#ffffff", null, [Photo(null, null) with { ImgDy = -18.5, ImgDx = 900 }]));
        Assert.Equal(60, d.Els[0].ImgDx);
        Assert.Contains("transform:translate(60%,-18.5%) scale(1)", CanvasRules.Render(d, "", false));
    }

    [Fact]
    public void Overlay_color_corto_se_expande()
    {
        Assert.Equal("#ffffff80", CanvasRules.OverlayCss("#fff", "todo", .5));
        Assert.Null(CanvasRules.OverlayCss("#fff", "girar", .5));
    }
}
