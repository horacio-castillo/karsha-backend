using TarjetasPro.Api.Controllers;
using TarjetasPro.Application.Canvas;

namespace TarjetasPro.Tests;

/// <summary>«Para {{invitado}}» en el lienzo: con nombre se personaliza; con el enlace general el renglón no aparece.</summary>
public class InvitadoEnLienzoTests
{
    private static CanvasDoc Doc() => new(900, "#ffffff", null,
        [new CanvasEl("para", "text", 0, 0, 300, 20, Text: "Para {{invitado}}"), new CanvasEl("nombres", "text", 0, 40, 300, 60, Text: "Ana y Luis")]);

    [Fact]
    public void Con_invitado_pone_su_nombre()
    {
        var d = InvitationsController.WithGuest(Doc(), "Familia Pérez");
        Assert.Equal("Para Familia Pérez", d.Els[0].Text);
        Assert.False(d.Els[0].Hidden);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Sin_invitado_oculta_el_renglon_y_no_dice_invitado_especial(string? guest)
    {
        var d = InvitationsController.WithGuest(Doc(), guest);
        Assert.True(d.Els[0].Hidden);
        Assert.DoesNotContain("Invitado especial", d.Els[0].Text);
        Assert.False(d.Els[1].Hidden);
    }

    private static CanvasEl Img(string id, double y, double w, double h, string src) => new(id, "image", 0, y, w, h, Src: src);

    [Fact]
    public void Fotos_de_ejemplo_de_la_galeria_no_se_publican_y_lo_de_abajo_sube()
    {
        var d = new CanvasDoc(1000, "#fff", null, [
            Img("portada", 0, 390, 580, "/gfx/invitacion/boda-pareja.jpg"),
            Img("g1", 600, 165, 248, "/gfx/invitacion/boda-pareja-4.jpg"),
            Img("g2", 624, 165, 248, "/gfx/invitacion/boda-pareja-7.jpg"),
            new CanvasEl("vest", "text", 0, 900, 300, 40, Text: "Formal")]);
        var r = InvitationsController.WithoutSampleGallery(d);
        Assert.False(r.Els.Single(e => e.Id == "portada").Hidden);
        Assert.True(r.Els.Single(e => e.Id == "g1").Hidden);
        Assert.True(r.Els.Single(e => e.Id == "g2").Hidden);
        Assert.Equal(900 - 272, r.Els.Single(e => e.Id == "vest").Y);
        Assert.Equal(1000 - 272, r.Height);
    }

    [Fact]
    public void Fotos_propias_no_se_tocan()
    {
        var d = new CanvasDoc(1000, "#fff", null, [
            Img("portada", 0, 390, 580, "/uploads/a.jpg"), Img("g1", 600, 165, 248, "/uploads/b.jpg"), Img("g2", 600, 165, 248, "/gfx/invitacion/boda-pareja-4.jpg")]);
        var r = InvitationsController.WithoutSampleGallery(d);
        Assert.All(r.Els, e => Assert.False(e.Hidden));
    }
}
