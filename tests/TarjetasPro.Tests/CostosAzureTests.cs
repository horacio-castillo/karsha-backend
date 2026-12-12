using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using TarjetasPro.Api.Controllers;
using TarjetasPro.Api.Costs;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Tests;

/// <summary>Reporte de Azure: el histórico sale de la base aunque Azure no esté configurado o no responda.</summary>
public class CostosAzureTests
{
    private sealed class Env : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "test";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Test";
    }

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("Sin Costs:SubscriptionId no se llama a Azure.");
    }

    [Fact]
    public async Task Historico_desde_la_base_empieza_en_el_primer_mes_con_gasto()
    {
        using var f = new Fixture();
        var nov = new DateOnly(2026, 11, 1);
        f.Db.AzureCostMonths.AddRange(
            new AzureCostMonth { Month = nov.AddMonths(-1), Service = "Datos de salida", Cost = 0 },
            new AzureCostMonth { Month = nov, Service = "API (App Service)", Cost = 3.52m },
            new AzureCostMonth { Month = nov, Service = "Base de datos (SQL)", Cost = 1.53m });
        await f.Db.SaveChangesAsync();

        var services = new ServiceCollection().AddSingleton(f.Db).BuildServiceProvider();
        var costs = new AzureCostService(new ConfigurationBuilder().Build(), new NoHttp(), new Env(),
            services.GetRequiredService<IServiceScopeFactory>(), NullLogger<AzureCostService>.Instance);
        var res = await new ReportsController(f.Db, costs).Azure(false, default);

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(((OkObjectResult)res).Value));
        var root = doc.RootElement;
        var kpis = root.GetProperty("kpis").EnumerateArray().ToDictionary(k => k.GetProperty("Label").GetString()!, k => k.GetProperty("Value").GetInt64());
        Assert.Equal(505, kpis["Azure desde siempre"]);
        Assert.Equal(505, kpis["Promedio por mes"]);
        // Octubre (todo en cero) no cuenta: la serie empieza en noviembre.
        Assert.StartsWith("nov", root.GetProperty("series")[0].GetProperty("Label").GetString());
        Assert.DoesNotContain(root.GetProperty("groups")[0].GetProperty("Rows").EnumerateArray(), r => r.GetProperty("Label").GetString() == "Datos de salida");
        Assert.Contains("Costs:SubscriptionId", root.GetProperty("note").GetString());
    }
}
