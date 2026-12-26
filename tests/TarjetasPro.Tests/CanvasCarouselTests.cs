using TarjetasPro.Application.Canvas;

namespace TarjetasPro.Tests;

/// <summary>Carrusel de fotos del lienzo: 3 o 5 huecos, solo fotos válidas y su script permitido en la política de seguridad.</summary>
public class CanvasCarouselTests
{
    private static CanvasDoc Doc(params string[] srcs) =>
        new(800, "#ffffff", null, [new CanvasEl("c1", "carousel", 30, 40, 330, 220, Radius: 16, Srcs: [.. srcs])]);
    private static List<string> Clean(params string[] srcs) => CanvasRules.Sanitize(Doc(srcs)).Els[0].Srcs!;

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 3)]
    [InlineData(4, 5)]
    [InlineData(9, 5)]
    public void Siempre_quedan_3_o_5_huecos(int sent, int expected) =>
        Assert.Equal(expected, Clean([.. Enumerable.Repeat("/uploads/a.jpg", sent)]).Count);

    [Fact]
    public void Descarta_direcciones_que_no_son_fotos() =>
        Assert.Equal(["/uploads/a.jpg", "", ""], Clean("/uploads/a.jpg", "javascript:alert(1)", "/uploads/../x"));

    [Fact]
    public void Las_fotos_solo_se_guardan_en_carruseles()
    {
        var d = new CanvasDoc(800, "#ffffff", null, [new CanvasEl("t1", "text", 0, 0, 100, 40, Text: "Hola", Srcs: ["/uploads/a.jpg"])]);
        Assert.Null(CanvasRules.Sanitize(d).Els[0].Srcs);
    }

    [Fact]
    public void Render_pinta_solo_los_huecos_con_foto_y_permite_su_script()
    {
        var html = CanvasRules.Render(Doc("/uploads/a.jpg", "", "/uploads/b.jpg"), "https://api.karsha.mx", false);
        Assert.Contains("src=\"https://api.karsha.mx/uploads/a.jpg\" alt=\"Foto 1 de 2\"", html);
        Assert.Contains("<i></i><i></i></div>", html);
        Assert.DoesNotContain("<i></i><i></i><i></i>", html);
        var start = html.IndexOf("<script>[].forEach", StringComparison.Ordinal) + "<script>".Length;
        var js = html[start..html.IndexOf("</script>", start, StringComparison.Ordinal)];
        var hash = Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(js)));
        Assert.Contains($"'sha256-{hash}'", html);
    }

    [Fact]
    public void Sin_fotos_no_se_pinta_y_con_una_no_lleva_flechas()
    {
        Assert.DoesNotContain("k-car", CanvasRules.Render(Doc("", "", ""), "", false));
        Assert.DoesNotContain("<button", CanvasRules.Render(Doc("/uploads/a.jpg", "", ""), "", false));
    }
}
