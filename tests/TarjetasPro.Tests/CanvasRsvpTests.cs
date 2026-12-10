using TarjetasPro.Application.Canvas;

namespace TarjetasPro.Tests;

/// <summary>Botón «Confirmar asistencia» del lienzo: abre el formulario de KARSHA y, sin enlace personal, el WhatsApp de respaldo.</summary>
public class CanvasRsvpTests
{
    private static CanvasEl Btn(string? value, string? lada = null) =>
        new("b1", "button", 40, 100, 310, 54, Text: "Confirmar asistencia", Kind: "rsvp", Value: value, Lada: lada);

    private static string Html(CanvasEl e) =>
        CanvasRules.Render(CanvasRules.Sanitize(new CanvasDoc(800, "#ffffff", null, [e])), "https://api.karsha.mx", false);

    [Fact]
    public void Sanitize_conserva_el_tipo_rsvp()
    {
        var e = CanvasRules.Sanitize(new CanvasDoc(800, "#ffffff", null, [Btn(null)])).Els[0];
        Assert.Equal("rsvp", e.Kind);
    }

    [Fact]
    public void Sin_whatsapp_abre_el_formulario_de_la_invitacion()
    {
        var html = Html(Btn(null));
        Assert.Contains("href=\"#confirmar\"", html);
        Assert.Contains("target=\"_top\"", html);
    }

    [Theory]
    [InlineData("5512345678", null, "#confirmar-525512345678")]
    [InlineData("https://wa.me/525512345678", null, "#confirmar-525512345678")]
    [InlineData("2135550100", "1", "#confirmar-12135550100")]
    public void Con_whatsapp_lleva_el_numero_de_respaldo(string value, string? lada, string href)
    {
        Assert.Contains($"href=\"{href}\"", Html(Btn(value, lada)));
    }
}
