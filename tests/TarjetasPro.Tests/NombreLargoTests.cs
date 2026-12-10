using TarjetasPro.Application.Templates;

namespace TarjetasPro.Tests;

/// <summary>Nombre largo en las plantillas: la letra baja sola (hasta 70 %) y el script está permitido por la CSP.</summary>
public class NombreLargoTests
{
    private const string Html = "<h1>{{nombre}}</h1><p>{{puesto}}</p>";

    [Fact]
    public void Con_nombre_va_el_ajuste_de_letra_y_su_permiso()
    {
        var html = TemplateRenderer.Render(Html, "", new Dictionary<string, string> { ["nombre"] = "María <Fernanda> Castillo" });
        Assert.Contains("<meta name=\"k-name\" content=\"María &lt;Fernanda&gt; Castillo\">", html);
        Assert.Contains("meta[name=k-name]", html);
        var csp = html[html.IndexOf("script-src", StringComparison.Ordinal)..];
        Assert.Equal(3, csp[..csp.IndexOf('"')].Split("'sha256-").Length); // fondo + nombre
    }

    [Fact]
    public void Sin_nombre_no_se_agrega_nada()
    {
        var html = TemplateRenderer.Render(Html, "", new Dictionary<string, string> { ["puesto"] = "Diseñadora" });
        Assert.DoesNotContain("k-name", html);
    }
}
