using TarjetasPro.Application.Canvas;

namespace TarjetasPro.Tests;

/// <summary>Menú para TV: el lienzo de pantalla es siempre 1280×720 y llena la TV; el de celular no cambia.</summary>
public class CanvasTvTests
{
    private static CanvasEl Text(double x, double w) => new("t1", "text", x, 40, w, 60, Text: "TACOS", Size: 48);

    [Fact]
    public void Sanitize_tv_fija_1280x720_y_deja_elementos_a_la_derecha()
    {
        var d = CanvasRules.Sanitize(new CanvasDoc(1500, "#000000", null, [Text(1000, 240)], Width: 1280));
        Assert.Equal(1280, d.Width);
        Assert.Equal(720, d.Height);
        Assert.Equal(1000, d.Els[0].X);
    }

    [Fact]
    public void Sanitize_celular_sigue_en_390_y_recorta_x()
    {
        var d = CanvasRules.Sanitize(new CanvasDoc(900, "#ffffff", null, [Text(1000, 240)]));
        Assert.Equal(390, d.Width);
        Assert.Equal(900, d.Height);
        Assert.Equal(800, d.Els[0].X);
    }

    [Fact]
    public void Tv_permite_letra_gigante_y_celular_no()
    {
        var big = new CanvasEl("t1", "text", 0, 0, 600, 300, Text: "2×1", Size: 300);
        Assert.Equal(300, CanvasRules.Sanitize(new CanvasDoc(720, "#000000", null, [big], Width: 1280)).Els[0].Size);
        Assert.Equal(200, CanvasRules.Sanitize(new CanvasDoc(720, "#000000", null, [big])).Els[0].Size);
    }

    [Fact]
    public void Ancho_raro_cae_en_celular()
    {
        Assert.Equal(390, CanvasRules.Sanitize(new CanvasDoc(700, "#ffffff", null, [], Width: 640)).Width);
    }

    [Fact]
    public void Render_tv_usa_16_9_y_escala_contra_1280()
    {
        var html = CanvasRules.Render(new CanvasDoc(720, "#000000", null, [Text(640, 320)], Width: 1280), "https://api.test", false);
        Assert.Contains("aspect-ratio:1280/720", html);
        Assert.Contains("font-size:calc(48 * var(--u))", html);
        Assert.Contains("@supports(width:1cqw){.cv{--u:calc(100cqw / 1280)}}", html);
        // Chromecast y teles con Chrome viejo (sin cqw): la medida sale del alto/ancho de la pantalla.
        Assert.Contains(".cv{--u:calc(min(100vw,calc(100vh * 1280 / 720)) / 1280)}", html);
        Assert.Contains("left:50%", html);
        Assert.DoesNotContain("max-width:440px", html);
    }

    [Fact]
    public void Imagen_de_fondo_va_encima_del_color()
    {
        var html = CanvasRules.Render(new CanvasDoc(720, "#121110", "/gfx/tv/tex-grunge.svg", [], Width: 1280), "https://api.test", false);
        Assert.Contains("background:url('https://api.test/gfx/tv/tex-grunge.svg') center/cover no-repeat,#121110", html);
        Assert.DoesNotContain("#121110,url(", html);
    }

    [Fact]
    public void Render_celular_no_cambia()
    {
        var html = CanvasRules.Render(new CanvasDoc(780, "#ffffff", null, [Text(39, 312)]), "https://api.test", false);
        Assert.Contains("aspect-ratio:390/780", html);
        Assert.Contains("max-width:440px", html);
        Assert.Contains("font-size:calc(48 * var(--u))", html);
        Assert.Contains("@supports(width:1cqw){.cv{--u:calc(100cqw / 390)}}", html);
        Assert.Contains(".cv{--u:calc(min(100vw,440px) / 390)}", html);
    }

    [Fact]
    public void Menu_horizontal_solo_gira_en_celular_tactil_y_avisa()
    {
        var html = CanvasRules.Render(new CanvasDoc(720, "#000000", null, [Text(640, 320)], Width: 1280), "https://api.test", false);
        Assert.Contains("(max-width:820px) and (pointer:coarse)", html);
        Assert.Contains("Gira tu teléfono", html);
    }
}
