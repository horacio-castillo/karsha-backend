using TarjetasPro.Application.Canvas;
using TarjetasPro.Application.Cards;

namespace TarjetasPro.Tests;

/// <summary>Componentes del lienzo: video de YouTube y botón «Guardar contacto».</summary>
public class CanvasComponentsTests
{
    private const string Track = "https://api.karsha.mx/api/public/ana/go-c";
    private static CanvasDoc Doc(params CanvasEl[] els) => new(800, "#ffffff", null, [.. els]);
    private static CanvasEl Video(string url) => new("v1", "video", 40, 40, 310, 174, Value: url, Radius: 16);
    private static CanvasEl Btn(string id, string kind, string? value, string? lada = null) => new(id, "button", 40, 300, 310, 50, Text: "Botón", Kind: kind, Value: value, Lada: lada);

    [Theory]
    [InlineData("https://youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=5s")]
    [InlineData("https://youtube.com/shorts/dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ?si=x")]
    public void Video_publicado_abre_el_reproductor_y_permite_su_script(string url)
    {
        var html = CanvasRules.Render(Doc(Video(url)), "", false, Track);
        Assert.Contains("class=\"e k-vid\" data-yt=\"dQw4w9WgXcQ\"", html);
        var start = html.IndexOf("<script>document.addEventListener('click',function(e){var a=", StringComparison.Ordinal) + "<script>".Length;
        var js = html[start..html.IndexOf("</script>", start, StringComparison.Ordinal)];
        Assert.Contains($"'sha256-{Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(js)))}'", html);
    }

    [Fact]
    public void En_vista_previa_el_video_es_un_enlace_a_YouTube()
    {
        var html = CanvasRules.Render(Doc(Video("https://youtu.be/dQw4w9WgXcQ")), "", false);
        Assert.Contains("href=\"https://www.youtube.com/watch?v=dQw4w9WgXcQ\"", html);
        Assert.DoesNotContain("data-yt=\"", html);
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://vimeo.com/123")]
    [InlineData("javascript:alert(1)//youtu.be/dQw4w9WgXcQ")]
    [InlineData("https://malo.com/?u=youtu.be/dQw4w9WgXcQ")]
    public void Un_enlace_que_no_es_de_YouTube_no_se_pinta(string url) =>
        Assert.DoesNotContain("<a class=\"e k-vid", CanvasRules.Render(Doc(Video(url)), "", false, Track));

    [Fact]
    public void Guardar_contacto_enlaza_solo_en_la_tarjeta_publicada()
    {
        var d = Doc(Btn("c1", "contacto", null));
        Assert.Contains($"href=\"{Track}/c1\"", CanvasRules.Render(d, "", false, Track));
        Assert.DoesNotContain("<a class=\"e\"", CanvasRules.Render(d, "", false));
        Assert.Equal("contacto", CanvasRules.ButtonTarget(d, "c1")!.Value.Kind);
    }

    [Fact]
    public void El_contacto_se_arma_con_los_botones()
    {
        var c = CanvasRules.ContactData(Doc(
            Btn("a", "whatsapp", "5512345678", "52"), Btn("b", "whatsapp", "5599999999", "52"), Btn("d", "telefono", ""),
            Btn("e", "email", "ana@correo.com"), Btn("f", "web", "karsha.mx"), Btn("g", "instagram", "@ana"),
            Btn("h", "mapa", "https://www.google.com/maps/search/?api=1&query=Av.+Ju%C3%A1rez+10%2C+Puebla")));
        Assert.Equal("+525512345678", c["whatsapp"]);
        Assert.Equal("Av. Juárez 10, Puebla", c["ubicacion"]);
        Assert.False(c.ContainsKey("telefono") || c.ContainsKey("instagram"));
        c["nombre"] = "Ana Morales";
        var v = VCardBuilder.Build(c);
        Assert.Contains("FN:Ana Morales", v);
        Assert.Contains("TEL;TYPE=CELL:+525512345678", v);
        Assert.Contains("EMAIL;TYPE=INTERNET:ana@correo.com", v);
        Assert.Contains("URL:https://karsha.mx", v);
    }

    private static CanvasEl Logo(string icon, string color, string? kind = null, string? value = null) =>
        new("l1", "icon", 10, 10, 40, 40, Icon: icon, Color: color, Kind: kind, Value: value);

    [Fact]
    public void Los_logos_se_pintan_rellenos_y_los_demas_iconos_en_linea()
    {
        Assert.Contains("fill=\"#25d366\" stroke=\"none\"", CanvasRules.Render(Doc(Logo("logo-whatsapp", "#25d366")), "", false));
        Assert.Contains("fill=\"none\" stroke=\"#111111\"", CanvasRules.Render(Doc(Logo("whatsapp", "#111111")), "", false));
    }

    [Fact]
    public void El_enlace_de_YouTube_no_se_guarda_como_sitio_web() =>
        Assert.False(CanvasRules.ContactData(Doc(Logo("logo-youtube", "#ff0000", "web", "https://youtube.com/@ana"))).ContainsKey("web"));

    private static CanvasEl Wa(string? msg, string kind = "whatsapp") => Btn("w1", kind, "5512345678", "52") with { Msg = msg };

    [Fact]
    public void WhatsApp_abre_con_el_mensaje_del_dueno()
    {
        var d = Doc(Wa("Hola Dr. Peña, vi su tarjeta & quiero más información 😊"));
        var t = CanvasRules.ButtonTarget(d, "w1")!.Value.Target;
        Assert.Equal("https://wa.me/525512345678?text=" + Uri.EscapeDataString("Hola Dr. Peña, vi su tarjeta & quiero más información 😊"), t);
        Assert.All(t, c => Assert.True(c < 128));
        Assert.Contains("https://wa.me/525512345678?text=Hola%20Dr.", CanvasRules.Render(d, "", false));
        Assert.Equal("+525512345678", CanvasRules.ContactData(d)["whatsapp"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Sin_mensaje_WhatsApp_abre_el_chat_vacio(string? msg) =>
        Assert.Equal("https://wa.me/525512345678", CanvasRules.ButtonTarget(Doc(Wa(msg)), "w1")!.Value.Target);

    [Fact]
    public void El_mensaje_se_limita_y_solo_aplica_a_WhatsApp()
    {
        Assert.Equal(CanvasRules.MaxMsg, CanvasRules.Sanitize(Doc(Wa(new string('a', 900)))).Els[0].Msg!.Length);
        Assert.Null(CanvasRules.Sanitize(Doc(Wa("Hola", "telefono"))).Els[0].Msg);
    }
}
