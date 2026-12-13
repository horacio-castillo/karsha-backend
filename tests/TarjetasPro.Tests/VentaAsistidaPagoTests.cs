using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using TarjetasPro.Api.Controllers;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Tests;

/// <summary>Venta asistida: el Admin manda link de pago o ficha OXXO y la tarjeta se publica sola al pagar.</summary>
public class VentaAsistidaPagoTests
{
    [Fact]
    public async Task La_ficha_OXXO_queda_pendiente_con_referencia_y_al_pagarla_publica_la_tarjeta()
    {
        using var f = new Fixture();
        var card = f.NewCard(plan: CardPlan.Media);
        var svc = f.Service();

        var (p, error) = await svc.CreateOxxoAsync(card.Id, CardPlan.Media);

        Assert.Null(error);
        var pay = f.ReloadPayment(p!.Id);
        Assert.Equal(PaymentStatus.Pending, pay.Status);
        Assert.Equal(10000, pay.AmountCents);
        Assert.Equal("93001234567890", pay.OxxoReference);
        Assert.StartsWith("pi_", pay.ProviderSessionId);
        Assert.Equal(CardStatus.Draft, f.Reload(card.Id).Status);

        // El webhook de Stripe llega con el id del PaymentIntent.
        await svc.HandleWebhookAsync(new WebhookResult(WebhookOutcome.Paid, pay.ProviderSessionId));

        Assert.Equal(PaymentStatus.Paid, f.ReloadPayment(p.Id).Status);
        Assert.Equal(CardStatus.Published, f.Reload(card.Id).Status);
    }

    [Fact]
    public async Task OXXO_no_acepta_montos_menores_a_10_pesos()
    {
        using var f = new Fixture();
        f.Db.PlanSettings.Where(x => x.Plan == CardPlan.Sencilla).ToList().ForEach(x => x.PriceCents = 500);
        f.Db.SaveChanges();
        var card = f.NewCard();

        var (p, error) = await f.Service().CreateOxxoAsync(card.Id, CardPlan.Sencilla);

        Assert.Null(p);
        Assert.Contains("mínimo", error);
    }

    [Fact]
    public async Task El_link_de_pago_cobra_con_regreso_a_su_pagina_y_confirma_al_volver()
    {
        using var f = new Fixture();
        var card = f.NewCard();
        var svc = f.Service();

        var r = await svc.CreateCheckoutAsync(f.UserId, "", card.Id, CardPlan.Pro, successUrl: "https://karsha.test/pagar/x?listo=1", cancelUrl: "https://karsha.test/pagar/x");
        Assert.Null(r.Error);

        f.Provider.Paid = true;
        await svc.ConfirmPendingAsync(card.Id);

        Assert.Equal(CardStatus.Published, f.Reload(card.Id).Status);
        Assert.Equal(CardPlan.Pro, f.Reload(card.Id).Plan);
    }

    [Fact]
    public void El_token_del_link_no_se_puede_alterar()
    {
        var links = new PayLinks(new EphemeralDataProtectionProvider());
        var id = Guid.NewGuid();
        var token = links.Make(id, CardPlan.Pro);

        Assert.Equal((id, CardPlan.Pro), links.Read(token) is { } t ? (t.CardId, t.Plan) : default);
        Assert.Null(links.Read(token[..^2] + (token[^1] == 'A' ? "BB" : "AA")));
        Assert.Null(links.Read("inventado"));
    }

    [Theory]
    [InlineData("payment_intent.succeeded", WebhookOutcome.Paid)]
    [InlineData("payment_intent.payment_failed", WebhookOutcome.Failed)]
    [InlineData("payment_intent.canceled", WebhookOutcome.Expired)]
    public void El_webhook_entiende_las_fichas_OXXO_del_admin(string type, WebhookOutcome esperado)
    {
        const string secret = "whsec_prueba";
        var json = "{\"id\":\"evt_1\",\"object\":\"event\",\"api_version\":\"2020-01-01\",\"created\":1,\"livemode\":false,\"type\":\"" + type +
                   "\",\"data\":{\"object\":{\"id\":\"pi_123\",\"object\":\"payment_intent\",\"status\":\"succeeded\"}}}";
        var t = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var sig = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{t}.{json}"))).ToLowerInvariant();

        var r = StripeWebhook.Parse(json, $"t={t},v1={sig}", secret);

        Assert.Equal(esperado, r.Outcome);
        Assert.Equal("pi_123", r.SessionId);
    }
}
