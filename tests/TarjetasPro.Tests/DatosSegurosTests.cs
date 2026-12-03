using System.Text.Json;
using TarjetasPro.Api;
using TarjetasPro.Domain.Cards;

namespace TarjetasPro.Tests;

/// <summary>Lo que escribe el cliente se limpia al guardar, y las fechas viajan siempre con su zona.</summary>
public class DatosSegurosTests
{
    [Theory]
    [InlineData("Hola <script>alert(1)</script> mundo", "Hola alert(1) mundo")]
    [InlineData("<b>Negrita</b>", "Negrita")]
    [InlineData("5 < 7 y 9 > 3", "5 < 7 y 9 > 3")]
    [InlineData("<img src=x onerror=alert(1)>Foto", "Foto")]
    [InlineData("Sin etiquetas", "Sin etiquetas")]
    public void Quita_las_etiquetas_html(string entrada, string esperado) =>
        Assert.Equal(esperado, FieldSafety.StripTags(entrada));

    [Theory]
    [InlineData("/uploads/abc/foto.jpg", true)]
    [InlineData("https://cdn.ejemplo.com/foto.png", true)]
    [InlineData("http://ejemplo.mx/a.jpg", true)]
    [InlineData("Dato foto", false)]
    [InlineData("", false)]
    [InlineData("/uploads/../secreto", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:image/svg+xml;utf8,<svg/>", false)]
    [InlineData("https://localhost/foto.png", false)]
    public void Reconoce_una_foto_valida(string valor, bool esperado) =>
        Assert.Equal(esperado, FieldSafety.IsImageRef(valor));

    [Fact]
    public void Catalogo_descarta_fotos_invalidas_y_etiquetas()
    {
        var items = CatalogItems.Parse("""[{"name":"<b>Taco</b>","photos":["texto suelto","https://cdn.ejemplo.com/t.jpg"]}]""");
        var p = Assert.Single(items);
        Assert.Equal("Taco", p.Name);
        Assert.Equal(["https://cdn.ejemplo.com/t.jpg"], p.Photos);
    }

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    public void Las_fechas_salen_con_Z(DateTimeKind kind)
    {
        var o = new JsonSerializerOptions { Converters = { new UtcDateTimeConverter() } };
        var json = JsonSerializer.Serialize(new { At = new DateTime(2027, 1, 31, 5, 6, 26, kind) }, o);
        Assert.Contains("2027-01-31T05:06:26Z", json);
    }
}

/// <summary>Una invitación no se publica ni se cobra si la página pública saldría en blanco.</summary>
public class PublicarInvitacionTests
{
    private static TarjetasPro.Domain.Entities.Invitation Inv(DateTime? fecha, string data = "{}", string? canvas = null) =>
        new() { Title = "X", Slug = "x", DataJson = data, EventDate = fecha, CanvasJson = canvas };

    [Fact]
    public void Vacia_pide_fecha_y_portada()
    {
        var m = TarjetasPro.Application.Invitations.PublishRules.Missing(Inv(null));
        Assert.Equal(2, m.Count);
        Assert.Contains("fecha", m[0]);
    }

    [Fact]
    public void Con_fecha_y_nombre_esta_lista() =>
        Assert.Empty(TarjetasPro.Application.Invitations.PublishRules.Missing(Inv(DateTime.UtcNow.AddDays(30), """{"nombre":"Ana"}""")));

    [Fact]
    public void Con_lienzo_basta_la_fecha() =>
        Assert.Empty(TarjetasPro.Application.Invitations.PublishRules.Missing(Inv(DateTime.UtcNow.AddDays(30), "{}", "{}")));
}

/// <summary>La invitación no se cierra antes de su evento y deja de recibir confirmaciones cuando pasó.</summary>
public class VigenciaInvitacionTests
{
    private static readonly DateTime Hoy = new(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Plan_que_alcanza_no_cambia() =>
        Assert.Equal(Hoy.AddMonths(12), TarjetasPro.Domain.Entities.InvitationPlans.CoverEvent(Hoy.AddMonths(12), Hoy.AddMonths(3)));

    [Fact]
    public void Plan_corto_se_extiende_hasta_despues_del_evento()
    {
        var evento = Hoy.AddMonths(14);
        Assert.Equal(evento.AddDays(7), TarjetasPro.Domain.Entities.InvitationPlans.CoverEvent(Hoy.AddMonths(12), evento));
    }

    [Fact]
    public void Sin_fecha_no_se_toca() =>
        Assert.Equal(Hoy.AddMonths(12), TarjetasPro.Domain.Entities.InvitationPlans.CoverEvent(Hoy.AddMonths(12), null));

    [Theory]
    [InlineData(-3, true)]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(5, false)]
    public void El_evento_pasado_cierra_confirmaciones(int dias, bool pasado) =>
        Assert.Equal(pasado, TarjetasPro.Domain.Entities.InvitationPlans.EventPassed(Hoy.AddDays(dias), Hoy.AddHours(1)));
}

/// <summary>Correos y recibos hablan del producto que compró el cliente.</summary>
public class ProductoEnCorreosTests
{
    [Theory]
    [InlineData("tarjetas", "tarjeta", "publicada")]
    [InlineData("menu", "menú", "publicado")]
    [InlineData("catalogo", "catálogo", "publicado")]
    [InlineData("invitaciones", "invitación", "publicada")]
    public void Nombra_cada_producto(string producto, string nombre, string publicado)
    {
        var k = TarjetasPro.Infrastructure.Auth.ProductKind.Of(producto);
        Assert.Equal(nombre, k.Noun);
        Assert.Equal(publicado, k.Published);
    }

    [Fact]
    public void El_recibo_de_un_menu_dice_menu()
    {
        var html = TarjetasPro.Infrastructure.Auth.EmailCatalog.Receipt("Ana", "KR-1", "Mi menú", "Pro", 12000, "Tarjeta", DateTime.UtcNow, null, "http://x", "menu");
        var decoded = System.Net.WebUtility.HtmlDecode(html);
        Assert.Contains("Menú", decoded);
        Assert.Contains("Mi menú", decoded);
    }

    [Fact]
    public void Aviso_de_vencimiento_de_invitacion_habla_de_invitados()
    {
        var html = TarjetasPro.Infrastructure.Auth.EmailCatalog.ExpiringSoon("Ana", "Boda", DateTime.UtcNow.AddDays(7), 7, "http://x", "invitaciones");
        Assert.Contains("invitación", html);
        Assert.Contains("invitados", html);
    }
}
