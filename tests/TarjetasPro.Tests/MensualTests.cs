using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Api.Controllers;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Tests;

/// <summary>Pago por mes: el Admin lo activa por producto con un % de ahorro del pago anual, y el mensual de cada plan se calcula solo.</summary>
public class MensualTests
{
    private static void SetMonthly(Fixture f, string product, bool on, int pct = 80)
    {
        f.Db.ProductSettings.Where(p => p.Key == product).ExecuteUpdate(s => s.SetProperty(p => p.SellsMonthly, on).SetProperty(p => p.MonthlySavePct, pct));
        f.Db.ChangeTracker.Clear();
    }

    private static async Task<Payment> Cobrar(Fixture f, Card card, CardPlan plan, bool monthly, string? coupon = null)
    {
        var res = await f.Service().CreateCheckoutAsync(f.UserId, "c@test.mx", card.Id, plan, coupon, monthly: monthly);
        Assert.Null(res.Error);
        return f.Db.Payments.AsNoTracking().OrderByDescending(p => p.CreatedAt).First(p => p.CardId == card.Id);
    }

    [Theory]
    [InlineData(80000, 12, 80, 33400)]   // $800 al año con 80 % de ahorro → $334 al mes (redondeado al peso hacia arriba)
    [InlineData(12000, 12, 80, 5000)]    // $120 → $50
    [InlineData(8000, 12, 80, 4000)]     // $80 daría $34: nunca menos de $40
    [InlineData(12000, 12, 50, 4000)]   // $120 con 50 % → $20, sube al mínimo de $40
    [InlineData(60000, 6, 70, 33400)]    // plan de 6 meses: $100 al mes ÷ 0.30
    public void El_mensual_sale_del_anual_y_el_ahorro(int price, int months, int pct, int expected)
    {
        var prod = new ProductSetting { Key = Products.Menu, SellsMonthly = true, MonthlySavePct = pct };
        Assert.Equal(expected, prod.MonthlyCents(price, months));
    }

    [Fact]
    public void Sin_interruptor_o_en_invitaciones_no_hay_mensual()
    {
        Assert.Null(new ProductSetting { Key = Products.Menu, SellsMonthly = false }.MonthlyCents(12000, 12));
        Assert.Null(new ProductSetting { Key = Products.Invitations, SellsMonthly = true, PerEvent = true }.MonthlyCents(12000, 12));
    }

    [Theory]
    [InlineData(Products.Invitations, true, 7, true)]
    [InlineData(Products.Invitations, true, 30, true)]
    [InlineData(Products.Invitations, false, 7, false)]   // invitaciones siempre por evento
    [InlineData(Products.Invitations, true, 0, false)]    // días después del evento: 1 a 90
    [InlineData(Products.Invitations, true, 91, false)]
    [InlineData(Products.Catalog, true, 7, false)]        // sin fecha de evento no puede ser por evento
    [InlineData("eventos", true, 15, true)]               // un producto nuevo de eventos sí
    public async Task El_admin_elige_si_se_cobra_por_evento(string key, bool perEvent, int days, bool ok)
    {
        using var f = new Fixture();
        if (!f.Db.ProductSettings.Any(p => p.Key == key)) { f.Db.ProductSettings.Add(new ProductSetting { Key = key, Name = key, IsActive = true }); f.Db.SaveChanges(); }
        var res = await new PlansController(f.Db).UpdateProduct(key, new ProductRequest(key, "Producto " + key, "", true, 1, PerEvent: perEvent, EventGraceDays: days));
        Assert.Equal(ok, res is not BadRequestObjectResult);
        f.Db.ChangeTracker.Clear();
        var saved = f.Db.ProductSettings.AsNoTracking().First(p => p.Key == key);
        if (ok) { Assert.Equal(perEvent, saved.PerEvent); Assert.Equal(days, saved.EventGraceDays); }
    }

    [Fact]
    public async Task Por_evento_no_se_vende_por_mes()
    {
        using var f = new Fixture();
        if (!f.Db.ProductSettings.Any(p => p.Key == Products.Invitations)) { f.Db.ProductSettings.Add(new ProductSetting { Key = Products.Invitations, Name = "Invitaciones", IsActive = true }); f.Db.SaveChanges(); }
        var res = await new PlansController(f.Db).UpdateProduct(Products.Invitations, new ProductRequest(Products.Invitations, "Invitaciones", "", true, 2, SellsMonthly: true, PerEvent: true));
        Assert.IsType<BadRequestObjectResult>(res);
    }

    [Theory]
    [InlineData(7, 2027, 3, 13)]    // evento 6 mar 2027 + 7 días; el plan acaba antes (1 ene 2027)
    [InlineData(30, 2027, 4, 5)]    // con 30 días el Admin le da más tiempo al álbum
    public void La_vigencia_cubre_el_evento_y_los_dias_que_elige_el_admin(int days, int y, int m, int d)
    {
        var end = InvitationPlans.CoverEvent(new DateTime(2027, 1, 1), new DateTime(2027, 3, 6), days);
        Assert.Equal(new DateTime(y, m, d), end);
    }

    [Fact]
    public async Task Pagar_un_mes_cobra_el_precio_mensual_y_da_un_mes()
    {
        using var f = new Fixture();
        SetMonthly(f, Products.Catalog, true);
        var card = f.NewCard(Products.Catalog);
        var p = await Cobrar(f, card, CardPlan.Media, monthly: true);
        Assert.Equal(4200, p.AmountCents);   // $100 al año con 80 % → $41.67 → $42
        Assert.Equal(1, p.Months);

        await f.Service().HandleWebhookAsync(new WebhookResult(WebhookOutcome.Paid, p.ProviderSessionId));
        var c = f.Reload(card.Id);
        Assert.Equal(CardStatus.Published, c.Status);
        Assert.InRange(c.ExpiresAt!.Value, DateTime.UtcNow.AddMonths(1).AddMinutes(-1), DateTime.UtcNow.AddMonths(1).AddMinutes(1));
    }

    [Fact]
    public async Task Producto_sin_mensual_se_vende_solo_por_anio()
    {
        using var f = new Fixture();
        SetMonthly(f, Products.Catalog, true);   // catálogos sí, tarjetas no
        var q = await f.Service().QuoteAsync(f.UserId, f.NewCard(Products.Cards).Id, CardPlan.Pro, null, monthly: true);
        Assert.Equal("Este producto se vende solo por año.", q.Error);
        var anual = await f.Service().QuoteAsync(f.UserId, f.NewCard(Products.Cards).Id, CardPlan.Pro, null);
        Assert.Null(anual.Error);
        Assert.Equal(12000, anual.FinalCents);
    }

    [Fact]
    public async Task La_promocion_es_del_anual_y_el_cupon_aplica_a_los_dos()
    {
        using var f = new Fixture();
        SetMonthly(f, Products.Catalog, true);
        f.Db.PlanPromotions.Add(new PlanPromotion { Product = Products.Catalog, Plan = CardPlan.Pro, Kind = PromotionKind.Percent, Value = 50 });
        f.Db.Coupons.Add(new Coupon { Code = "VEINTE", Percent = 20 });
        f.Db.SaveChanges();

        var anual = await f.Service().QuoteAsync(f.UserId, f.NewCard(Products.Catalog).Id, CardPlan.Pro, null);
        var mes = await f.Service().QuoteAsync(f.UserId, f.NewCard(Products.Catalog).Id, CardPlan.Pro, null, monthly: true);
        var mesCupon = await f.Service().QuoteAsync(f.UserId, f.NewCard(Products.Catalog).Id, CardPlan.Pro, "VEINTE", monthly: true);

        Assert.Equal(6000, anual.FinalCents);     // 50 % de la promoción
        Assert.Equal(5000, mes.FinalCents);       // el mes no lleva la promoción
        Assert.True(mes.Monthly);
        Assert.Equal(4000, mesCupon.FinalCents);  // 20 % del cupón
    }

    [Fact]
    public async Task Un_mes_antes_de_vencer_se_suma_a_lo_que_queda()
    {
        using var f = new Fixture();
        SetMonthly(f, Products.Catalog, true);
        var vence = DateTime.UtcNow.AddDays(10);
        var card = f.NewCard(Products.Catalog, status: CardStatus.Published, plan: CardPlan.Media, expires: vence);
        var p = await Cobrar(f, card, CardPlan.Media, monthly: true);
        await f.Service().HandleWebhookAsync(new WebhookResult(WebhookOutcome.Paid, p.ProviderSessionId));

        var c = f.Reload(card.Id);
        Assert.InRange(c.ExpiresAt!.Value, vence.AddMonths(1).AddSeconds(-5), vence.AddMonths(1).AddSeconds(5));
    }

    [Theory]
    [InlineData(Products.Catalog, true, 80, true)]
    [InlineData(Products.Catalog, true, 0, false)]    // el ahorro va de 1 a 95 %
    [InlineData(Products.Catalog, true, 96, false)]
    [InlineData(Products.Cards, true, 75, true)]      // tú decides también para tarjetas
    [InlineData(Products.Invitations, true, 80, false)]
    public async Task El_admin_elige_por_producto_si_se_vende_por_mes(string key, bool on, int pct, bool ok)
    {
        using var f = new Fixture();
        if (!f.Db.ProductSettings.Any(p => p.Key == key)) { f.Db.ProductSettings.Add(new ProductSetting { Key = key, Name = key, IsActive = true }); f.Db.SaveChanges(); }
        var r = new ProductRequest(key, "Producto " + key, "", true, 1, false, on, pct);
        var res = await new PlansController(f.Db).UpdateProduct(key, r);

        Assert.Equal(ok, res is not BadRequestObjectResult);
        f.Db.ChangeTracker.Clear();
        var saved = f.Db.ProductSettings.AsNoTracking().First(p => p.Key == key);
        Assert.Equal(ok && on, saved.SellsMonthly);
    }
}
