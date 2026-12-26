using Microsoft.EntityFrameworkCore;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Tests;

/// <summary>Dos pagos confirmados a la vez chocan en el folio: se reintenta y lo pagado queda publicado.</summary>
public sealed class ReceiptRetryTests
{
    [Fact]
    public async Task Si_el_folio_choca_se_reintenta_y_se_publica()
    {
        using var f = new Fixture();
        var card = f.NewCard(Products.Catalog);
        // El primer intento de guardar el folio falla, igual que cuando otro pago se llevó ese número.
        f.Db.Database.ExecuteSqlRaw("CREATE TABLE choque (x INTEGER); INSERT INTO choque VALUES (1);");
        f.Db.Database.ExecuteSqlRaw("CREATE TRIGGER choca BEFORE UPDATE OF ReceiptNumber ON Payments WHEN EXISTS (SELECT 1 FROM choque) BEGIN DELETE FROM choque; SELECT RAISE(FAIL, 'UNIQUE constraint failed: Payments.ReceiptNumber'); END;");

        var checkout = await f.Service().CreateCheckoutAsync(f.UserId, "c@test.mx", card.Id, CardPlan.Sencilla);
        Assert.Null(checkout.Error);
        var id = f.Db.Payments.AsNoTracking().Single().Id;
        f.Provider.Paid = true;
        await f.Service().ConfirmAsync(id, f.UserId);

        Assert.Equal(CardStatus.Published, f.Reload(card.Id).Status);
        Assert.NotNull(f.ReloadPayment(id).ReceiptNumber);
    }

    [Theory]
    [InlineData(false, CardStatus.Published)]  // nunca se activó: se recupera
    [InlineData(true, CardStatus.Draft)]       // ya se había activado y el dueño la regresó a borrador: no se toca
    public async Task Un_pago_pagado_sin_publicar_se_recupera_al_confirmar(bool activadaAntes, CardStatus esperado)
    {
        using var f = new Fixture();
        var card = f.NewCard(Products.Catalog, expires: activadaAntes ? DateTime.UtcNow.AddMonths(1) : null);
        await f.Service().CreateCheckoutAsync(f.UserId, "c@test.mx", card.Id, CardPlan.Sencilla);
        var id = f.Db.Payments.AsNoTracking().Single().Id;
        f.Db.Payments.Where(p => p.Id == id).ExecuteUpdate(s => s.SetProperty(p => p.Status, PaymentStatus.Paid).SetProperty(p => p.PaidAt, DateTime.UtcNow));
        f.Db.ChangeTracker.Clear();

        await f.Service().ConfirmAsync(id, f.UserId);

        Assert.Equal(esperado, f.Reload(card.Id).Status);
    }
}
