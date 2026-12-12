using TarjetasPro.Api.Storage;
using Xunit;

namespace TarjetasPro.Tests;

public class UploadStoreTests
{
    [Theory]
    [InlineData("abc123.jpg", "abc123.jpg")]
    [InlineData("templates/fondo-1.png", "templates/fondo-1.png")]
    [InlineData("../appsettings.json", null)]
    [InlineData("templates/../../x.jpg", null)]
    [InlineData("/etc/passwd", null)]
    [InlineData("foto con espacio.jpg", null)]
    [InlineData("c:\\x.jpg", null)]
    [InlineData("", null)]
    public void SafeName_solo_acepta_nombres_dentro_de_uploads(string name, string? expected) =>
        Assert.Equal(expected, UploadStore.SafeName(name));

    [Theory]
    [InlineData("/uploads/abc.jpg", "abc.jpg")]
    [InlineData("https://api.karsha.mx/uploads/abc.webp?v=3", "abc.webp")]
    [InlineData("/uploads/templates/a.png#x", "templates/a.png")]
    [InlineData("/gfx/abc.jpg", null)]
    [InlineData("/uploads/../secreto", null)]
    [InlineData(null, null)]
    public void NameOf_saca_el_nombre_de_la_direccion(string? url, string? expected) =>
        Assert.Equal(expected, UploadStore.NameOf(url));
}
