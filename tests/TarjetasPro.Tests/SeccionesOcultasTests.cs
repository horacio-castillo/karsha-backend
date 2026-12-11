using TarjetasPro.Application.Templates;

namespace TarjetasPro.Tests;

/// <summary>Ocultar una sección es como dejarla vacía: se respeta en el plan Sencilla y no cuenta como diseño de pago.</summary>
public class SeccionesOcultasTests
{
    private static readonly string[] Fields = ["nombre", "whatsapp", "facebook", "instagram"];

    [Fact]
    public void Sencilla_respeta_las_secciones_ocultas_y_nada_mas()
    {
        var t = ThemeRules.HiddenOnly(new CardTheme(Accent: "#ff0000", Font: "serif", Hidden: ["facebook", "instagram", "facebook", "noexiste"]), Fields);

        Assert.NotNull(t);
        Assert.Equal(["facebook", "instagram"], t!.Hidden);
        Assert.Null(t.Accent);
        Assert.Null(t.Font);
    }

    [Fact]
    public void Sin_secciones_ocultas_no_hay_tema()
    {
        Assert.Null(ThemeRules.HiddenOnly(new CardTheme(Accent: "#ff0000"), Fields));
        Assert.Null(ThemeRules.HiddenOnly(null, Fields));
    }

    [Fact]
    public void La_seccion_oculta_no_sale_en_la_tarjeta()
    {
        const string html = "<h1>{{nombre}}</h1>{{#facebook}}<a href=\"{{facebook}}\">Facebook</a>{{/facebook}}";
        var data = new Dictionary<string, string> { ["nombre"] = "Ana", ["facebook"] = "https://facebook.com/ana" };
        var theme = ThemeRules.HiddenOnly(new CardTheme(Hidden: ["facebook"]), Fields);

        var outHtml = TemplateRenderer.Render(html, "", data, extras: new TemplateRenderer.Extras(theme));

        Assert.Contains("Ana", outHtml);
        Assert.DoesNotContain("Facebook", outHtml);
    }
}
