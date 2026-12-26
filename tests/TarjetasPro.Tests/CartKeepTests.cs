using TarjetasPro.Application.Templates;

namespace TarjetasPro.Tests;

public class CartKeepTests
{
    [Fact]
    public void El_carrito_avisa_guarda_y_recupera_el_pedido()
    {
        var js = typeof(TemplateRenderer).GetField("CartJs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetRawConstantValue() as string;
        Assert.Contains("karshaOrder", js);
        Assert.Contains("e.source!==parent", js); // solo acepta el pedido de la página que lo contiene
        Assert.Contains("karshaReady", js);
        Assert.Contains("karshaCart:", js);
    }
}
