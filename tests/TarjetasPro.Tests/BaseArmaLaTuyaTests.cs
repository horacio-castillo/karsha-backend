using TarjetasPro.Infrastructure.Auth;
using Xunit;

namespace TarjetasPro.Tests;

/// <summary>«Arma la tuya en blanco» usa las plantillas de Servicios generales: se siembran solas y el borrado de las viejas no las toca.</summary>
public class BaseArmaLaTuyaTests
{
    [Fact]
    public void La_base_trae_servicios_generales_con_cada_diseno()
    {
        var base_ = ProfessionThemes.BuilderTemplates().ToList();
        Assert.True(base_.Count > 1);
        Assert.Contains(base_, t => t.Code == "servicios-generales");
        Assert.All(base_, t => Assert.StartsWith("servicios-generales", t.Code));
        Assert.All(base_, t => Assert.False(string.IsNullOrWhiteSpace(t.Html)));
        Assert.Equal(base_.Count, base_.Select(t => t.Code).Distinct().Count());
    }

    [Fact]
    public async Task Sembrar_y_borrar_viejas_deja_la_base_activa()
    {
        using var f = new Fixture();
        await ProfessionThemes.SeedDesignsAsync(f.Db);
        await ProfessionThemes.SeedBuilderAsync(f.Db);
        await ProfessionThemes.PurgeOldAsync(f.Db);
        var codes = f.Db.Templates.Where(t => t.IsActive).Select(t => t.Code).ToList();
        foreach (var t in ProfessionThemes.BuilderTemplates()) Assert.Contains(t.Code, codes);
    }
}
