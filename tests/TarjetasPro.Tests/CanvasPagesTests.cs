using TarjetasPro.Application.Canvas;

namespace TarjetasPro.Tests;

/// <summary>Menú de TV con varias páginas: la TV muestra una a la vez y el celular todas, una debajo de otra.</summary>
public class CanvasPagesTests
{
    private static CanvasEl Text(string id, string text) => new(id, "text", 40, 40, 400, 80, Text: text, Size: 48);
    private static CanvasPage Page(string bg, params CanvasEl[] els) => new(bg, null, [.. els]);
    private static CanvasDoc Tv(params CanvasPage[] pages) =>
        new(720, "#000000", null, [Text("a", "TACOS")], Width: 1280, Pages: [.. pages]);

    [Fact]
    public void Tv_guarda_hasta_8_paginas()
    {
        var many = Enumerable.Range(0, 12).Select(i => Page("#111111", Text("p" + i, "P" + i))).ToArray();
        var d = CanvasRules.Sanitize(Tv(many));
        Assert.Equal(CanvasRules.MaxPages - 1, d.Pages!.Count);
        Assert.Equal(CanvasRules.MaxPages, CanvasRules.AllPages(d).Count);
    }

    [Fact]
    public void Celular_no_tiene_paginas()
    {
        var d = CanvasRules.Sanitize(new CanvasDoc(780, "#ffffff", null, [], Pages: [Page("#000000")]));
        Assert.Null(d.Pages);
    }

    [Fact]
    public void Ids_repetidos_entre_paginas_se_cambian()
    {
        var d = CanvasRules.Sanitize(Tv(Page("#222222", Text("a", "BEBIDAS"))));
        Assert.Equal("a", d.Els[0].Id);
        Assert.NotEqual("a", d.Pages![0].Els[0].Id);
    }

    [Fact]
    public void Segundos_por_pagina_se_limitan()
    {
        var d = CanvasRules.Sanitize(Tv(new CanvasPage("#222222", null, [], Secs: 1), new CanvasPage("#333333", null, [], Secs: 999)) with { Secs = 20 });
        Assert.Equal(20, d.Secs);
        Assert.Equal(CanvasRules.MinSecs, d.Pages![0].Secs);
        Assert.Equal(CanvasRules.MaxSecs, d.Pages![1].Secs);
    }

    [Fact]
    public void Render_de_una_pagina_trae_solo_esa()
    {
        var doc = Tv(Page("#222222", Text("b", "BEBIDAS")));
        var p1 = CanvasRules.Render(doc, "https://api.test", false, page: 1);
        Assert.Contains("BEBIDAS", p1);
        Assert.DoesNotContain("TACOS", p1);
        Assert.Contains("overflow:hidden}", p1);
    }

    [Fact]
    public void Render_completo_apila_las_paginas_con_su_fondo()
    {
        var html = CanvasRules.Render(Tv(Page("#222222", Text("b", "BEBIDAS"))), "https://api.test", false);
        Assert.Contains("TACOS", html);
        Assert.Contains("BEBIDAS", html);
        Assert.Contains(".cv.p0{background:#000000}", html);
        Assert.Contains(".cv.p1{background:#222222}", html);
        Assert.Contains("flex-direction:column", html);
    }

    [Fact]
    public void Boton_de_otra_pagina_tiene_destino()
    {
        var btn = new CanvasEl("w1", "button", 40, 400, 300, 60, Text: "Pide", Kind: "whatsapp", Value: "5512345678");
        Assert.NotNull(CanvasRules.ButtonTarget(Tv(Page("#222222", btn)), "w1"));
    }
}
