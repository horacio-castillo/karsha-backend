using TarjetasPro.Application.Templates;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Auth;

namespace TarjetasPro.Tests;

/// <summary>Galería: pocos diseños que se pintan con paleta, giro y foto, en lugar de una plantilla por giro.</summary>
public class GaleriaDisenosTests
{
    private static Template Row(string code)
    {
        var t = ProfessionThemes.DesignTemplates().First(x => x.Code == code);
        return t;
    }

    private static string[] Markers(string s) =>
        System.Text.RegularExpressions.Regex.Matches(s.Replace(TemplateRenderer.GfxToken, ""), @"\[\[[a-z0-9]+\]\]").Select(m => m.Value).Distinct().ToArray();

    [Fact]
    public void Ningun_diseno_deja_marcadores_al_pintarse()
    {
        foreach (var d in ProfessionThemes.DesignTemplates())
        {
            var (html, css) = ProfessionThemes.Compose(d, new CardTheme(Giro: "dentista-fresco"));
            Assert.True(Markers(html + css).Length == 0, d.Code + ": " + string.Join(",", Markers(html + css)));
        }
    }

    [Fact]
    public void El_catalogo_tiene_pocos_disenos_con_codigo_unico_y_sin_marcadores_de_color()
    {
        var all = ProfessionThemes.DesignTemplates().ToList();
        Assert.InRange(all.Count, 16, 30);
        Assert.Equal(all.Count, all.Select(t => t.Code).Distinct().Count());
        Assert.All(all, t => Assert.DoesNotContain("[[primary]]", t.Css));
        Assert.All(all, t => Assert.Empty(TemplateRenderer.UnknownFields(t.Html)));
        Assert.All(ProfessionThemes.Designs, d => Assert.Contains(d.Style, ProfessionThemes.Styles));
    }

    [Fact]
    public void Compose_llena_paleta_giro_y_foto_sin_dejar_marcadores()
    {
        var (html, css) = ProfessionThemes.Compose(Row("d-retrato"), new CardTheme(Palette: "rosa", Giro: "plomero-agua", Scene: "giros/plomero-b.jpg"));

        Assert.Empty(Markers(html + css));
        Assert.Contains("--k-primary:#d6336c", css);
        Assert.Contains("giros/plomero-b.jpg", html);
        Assert.Contains("Pide tu cotización", html);
    }

    [Fact]
    public void Sin_paleta_usa_los_colores_del_giro_y_sin_giro_los_del_diseno()
    {
        var plomero = ProfessionThemes.Giros.First(g => g.Code == "plomero-agua");
        var (_, conGiro) = ProfessionThemes.Compose(Row("d-tarjeta"), new CardTheme(Giro: "plomero-agua"));
        Assert.Contains($"--k-primary:{plomero.Colors.Primary}", conGiro);

        var (_, solo) = ProfessionThemes.Compose(Row("d-audaz"), null);
        var sol = ProfessionThemes.Palettes.First(p => p.Code == "sol");
        Assert.Contains($"--k-primary:{sol.Primary}", solo);
    }

    [Fact]
    public void Paleta_o_giro_desconocidos_no_rompen_la_tarjeta()
    {
        var (html, css) = ProfessionThemes.Compose(Row("d-foto-portada"), new CardTheme(Palette: "no-existe", Giro: "tampoco"));
        Assert.Empty(Markers(html + css));
        Assert.Contains("--k-primary:", css);
    }

    [Fact]
    public void Una_plantilla_vieja_se_pinta_igual_que_antes()
    {
        var old = new Template { Code = "doctor-formal", Html = "<p>{{nombre}}</p>", Css = "p{color:#123456}" };
        Assert.Equal((old.Html, old.Css), ProfessionThemes.Compose(old, new CardTheme(Palette: "rosa")));
    }

    [Fact]
    public void Sencilla_conserva_paleta_giro_y_foto_pero_no_colores_a_mano()
    {
        var t = ThemeRules.HiddenOnly(new CardTheme(Accent: "#ff0000", Palette: "rosa", Giro: "plomero-agua", Scene: "giros/plomero-a.jpg"), ["nombre"]);
        Assert.NotNull(t);
        Assert.Equal("rosa", t!.Palette);
        Assert.Equal("plomero-agua", t.Giro);
        Assert.Equal("giros/plomero-a.jpg", t.Scene);
        Assert.Null(t.Accent);
    }

    [Theory]
    [InlineData("../secreto.jpg")]
    [InlineData("https://otro.sitio/x.jpg")]
    [InlineData("giros/x.png")]
    public void La_foto_de_ejemplo_solo_acepta_las_de_la_galeria(string scene) =>
        Assert.Null(ThemeRules.CleanScene(scene));

    [Fact]
    public void Cada_giro_trae_fotos_de_ejemplo()
    {
        Assert.NotEmpty(ProfessionThemes.Giros);
        Assert.All(ProfessionThemes.Giros.Where(g => g.Category is "Salud" or "Oficios y servicios" or "Comida"), g => Assert.NotEmpty(g.Scenes));
    }
}
