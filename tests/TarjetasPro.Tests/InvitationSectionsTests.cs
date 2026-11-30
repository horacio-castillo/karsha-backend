using TarjetasPro.Application.Invitations;

namespace TarjetasPro.Tests;

/// <summary>Las secciones de la invitación llegan del navegador: se limpian antes de guardarse.</summary>
public class InvitationSectionsTests
{
    private static Dictionary<string, string> F(params (string k, string v)[] kv) => kv.ToDictionary(x => x.k, x => x.v);

    [Fact]
    public void Quita_tipos_que_no_existen()
    {
        var r = SectionRules.Sanitize(new(null, [new("a", "countdown"), new("b", "script"), new("c", null)]));
        Assert.Equal(["countdown"], r.Sections!.Select(s => s.Type));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hola")]
    [InlineData("/uploads/../secreto")]
    [InlineData("ftp://ejemplo.mx")]
    public void Descarta_enlaces_peligrosos(string link)
    {
        var r = SectionRules.Sanitize(new(null, [new("a", "gifts", Items: [F(("store", "Liverpool"), ("url", link))])]));
        var item = Assert.Single(r.Sections![0].Items!);
        Assert.False(item.ContainsKey("url"));
        Assert.Equal("Liverpool", item["store"]);
    }

    [Theory]
    [InlineData("https://mesaderegalos.liverpool.com.mx/123")]
    [InlineData("/uploads/fotos/a.jpg")]
    [InlineData("tel:5512345678")]
    public void Acepta_enlaces_validos(string link)
    {
        var r = SectionRules.Sanitize(new(null, [new("a", "places", Fields: F(("mapUrl", link)))]));
        Assert.Equal(link, r.Sections![0].Fields!["mapUrl"]);
    }

    [Fact]
    public void Pone_topes_de_tamano()
    {
        var many = Enumerable.Range(0, 50).Select(i => new Section($"s{i}", "notes", Fields: F(("text", new string('x', 5000))))).ToList();
        var r = SectionRules.Sanitize(new(null, many));
        Assert.Equal(SectionRules.MaxSections, r.Sections!.Count);
        Assert.Equal(SectionRules.MaxText, r.Sections[0].Fields!["text"].Length);
    }

    [Fact]
    public void Ids_repetidos_o_raros_se_reemplazan()
    {
        var r = SectionRules.Sanitize(new(null, [new("x1", "faq"), new("x1", "faq"), new("<b>", "faq")]));
        Assert.Equal(3, r.Sections!.Select(s => s.Id).Distinct().Count());
        Assert.Equal("x1", r.Sections![0].Id);
    }

    [Fact]
    public void Tema_solo_acepta_claves_simples()
    {
        var r = SectionRules.Sanitize(new(new("rosa-oro", "url(x)"), []));
        Assert.Equal("rosa-oro", r.Theme!.Palette);
        Assert.Null(r.Theme.Font);
    }
}

/// <summary>La portada con secciones avisa su altura; su script debe quedar permitido por la CSP.</summary>
public class CoverHeightTests
{
    [Fact]
    public void Agrega_el_script_y_su_huella_a_la_csp_existente()
    {
        const string html = "<html><head><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; script-src 'sha256-abc'\"></head><body>hola</body></html>";
        var r = CoverHeight.Inject(html);
        Assert.Contains("script-src 'sha256-", r);
        Assert.Contains("'sha256-abc'", r);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(r, "sha256-").Count);
        Assert.Contains("<script>" + CoverHeight.Js + "</script></body>", r);
    }

    [Fact]
    public void Sin_script_src_lo_crea()
    {
        const string html = "<html><head><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'\"></head><body></body></html>";
        Assert.Contains("default-src 'none'; script-src 'sha256-", CoverHeight.Inject(html));
    }
}

public class InvitationCoverTests
{
    [Fact]
    public void Portada_limpia_su_clave_y_sus_enlaces()
    {
        var bad = SectionRules.Sanitize(new(null, [], new("x", "<script>", Fields: new() { ["names"] = "Ana" })));
        Assert.Null(bad.Cover);
        var ok = SectionRules.Sanitize(new(null, [], new("x", "cumple-globos", Fields: new() { ["names"] = "Ana", ["photo"] = "javascript:1" })));
        Assert.Equal("cumple-globos", ok.Cover!.Type);
        Assert.Equal("Ana", ok.Cover.Fields!["names"]);
        Assert.False(ok.Cover.Fields.ContainsKey("photo"));
    }
}
