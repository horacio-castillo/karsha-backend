using Microsoft.EntityFrameworkCore;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Infrastructure.Payments;

/// <summary>Planes de cada producto tal como los define el Admin en la base de datos.</summary>
public static class PlanCatalog
{
    public static async Task<Dictionary<CardPlan, PlanSetting>> CardPlansAsync(AppDbContext db, string product = Products.Cards, CancellationToken ct = default) =>
        (await db.PlanSettings.AsNoTracking().Where(p => p.Product == product && p.Plan != null).ToListAsync(ct))
            .ToDictionary(p => p.Plan!.Value);

    public static async Task<int> PriceAsync(AppDbContext db, CardPlan plan, string product = Products.Cards, CancellationToken ct = default) =>
        (await db.PlanSettings.AsNoTracking().Where(p => p.Product == product && p.Plan == plan).Select(p => (int?)p.PriceCents).FirstOrDefaultAsync(ct)) ?? 0;

    /// <summary>Precio de un mes del plan, calculado con el % de ahorro de su producto; null si el producto no se vende por mes.</summary>
    public static async Task<int?> MonthlyPriceAsync(AppDbContext db, CardPlan plan, string product = Products.Cards, CancellationToken ct = default)
    {
        var prod = await db.ProductSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Key == product, ct);
        var ps = await db.PlanSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Product == product && p.Plan == plan, ct);
        return prod is null || ps is null ? null : prod.MonthlyCents(ps.PriceCents, ps.Months);
    }

    /// <summary>¿Se puede vender hoy a clientes nuevos? Un producto apagado deja de ofrecerse, pero el servicio activo sigue.</summary>
    public static async Task<bool> IsSellableAsync(AppDbContext db, string product, CancellationToken ct = default) =>
        await db.ProductSettings.AsNoTracking().AnyAsync(p => p.Key == product && p.IsActive && !p.ComingSoon, ct);
}
