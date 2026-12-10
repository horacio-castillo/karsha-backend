using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Logging;

namespace TarjetasPro.Tests;

/// <summary>El registro de errores guarda la excepción y agrupa las repetidas; nunca lanza.</summary>
public class SystemLoggerTests
{
    private static (SystemLogger log, AppDbContext db, SqliteConnection conn) Build()
    {
        var conn = new SqliteConnection("DataSource=:memory:"); conn.Open();
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseSqlite(conn));
        var sp = services.BuildServiceProvider();
        var db = sp.GetRequiredService<AppDbContext>(); db.Database.EnsureCreated();
        return (new SystemLogger(sp.GetRequiredService<IServiceScopeFactory>(), NullLogger<SystemLogger>.Instance), db, conn);
    }

    [Fact]
    public async Task Guarda_una_excepcion_y_agrupa_las_iguales()
    {
        var (log, db, conn) = Build();
        using var _ = conn;
        Exception ex;
        try { throw new InvalidOperationException("falló algo 123"); } catch (Exception e) { ex = e; }

        await log.ErrorAsync("api", ex, "/api/cards/5", "GET");
        await log.ErrorAsync("api", ex, "/api/cards/9", "GET");

        var row = await db.ErrorLogs.AsNoTracking().SingleAsync();
        Assert.Equal("InvalidOperationException: falló algo 123", row.Message);
        Assert.Equal(2, row.Count);
        Assert.Contains("SystemLoggerTests", row.Stack);
    }
}
