using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace TarjetasPro.Infrastructure.Payments;

public class StripePaymentProvider(IOptions<PaymentOptions> options) : IPaymentProvider
{
    private readonly StripeOptions _stripe = options.Value.Stripe;

    public string Name => "Stripe";

    private SessionService Sessions()
    {
        if (string.IsNullOrWhiteSpace(_stripe.SecretKey))
            throw new InvalidOperationException("Stripe no está configurado (Payments:Stripe:SecretKey).");
        return new SessionService(new StripeClient(_stripe.SecretKey));
    }

    public async Task<CheckoutSession> CreateCheckoutAsync(CheckoutRequest r, CancellationToken ct = default)
    {
        var options = new SessionCreateOptions
        {
            Mode = "payment",
            Locale = "es",
            // Los métodos de pago (tarjeta, OXXO…) se activan en el Dashboard de Stripe. OXXO es diferido: el webhook llega cuando el cliente paga en tienda.
            PaymentMethodOptions = new SessionPaymentMethodOptionsOptions { Oxxo = new SessionPaymentMethodOptionsOxxoOptions { ExpiresAfterDays = 3 } },
            ClientReferenceId = r.PaymentId.ToString(),
            // Clientes de venta asistida sin correo propio: que lo escriba en la pantalla de cobro si quiere su recibo.
            CustomerEmail = string.IsNullOrWhiteSpace(r.CustomerEmail) ? null : r.CustomerEmail,
            SuccessUrl = r.SuccessUrl,
            CancelUrl = r.CancelUrl,
            Metadata = new Dictionary<string, string> { ["payment_id"] = r.PaymentId.ToString() },
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = r.Currency,
                        UnitAmount = r.AmountCents,
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            // Ya viene con el tipo de producto («Invitación digital: …», «Menú digital: …»).
                            Name = r.CardTitle,
                        },
                    },
                },
            ],
        };
        var session = await Sessions().CreateAsync(options, cancellationToken: ct);

        return new CheckoutSession(session.Id, session.Url);
    }

    private PaymentIntentService Intents() => new(new StripeClient(_stripe.SecretKey));

    /// <summary>Las fichas OXXO de venta asistida se guardan con el id del PaymentIntent («pi_…»); lo demás es sesión de Checkout.</summary>
    private static bool IsIntent(string id) => id.StartsWith("pi_", StringComparison.Ordinal);

    public async Task<OxxoVoucher> CreateOxxoAsync(OxxoRequest r, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_stripe.SecretKey))
            throw new InvalidOperationException("Stripe no está configurado (Payments:Stripe:SecretKey).");
        var pi = await Intents().CreateAsync(new PaymentIntentCreateOptions
        {
            Amount = r.AmountCents,
            Currency = r.Currency,
            Description = r.Description,
            PaymentMethodData = new PaymentIntentPaymentMethodDataOptions
            {
                Type = "oxxo",
                BillingDetails = new PaymentIntentPaymentMethodDataBillingDetailsOptions { Name = r.Name, Email = r.Email },
            },
            PaymentMethodOptions = new PaymentIntentPaymentMethodOptionsOptions { Oxxo = new PaymentIntentPaymentMethodOptionsOxxoOptions { ExpiresAfterDays = 3 } },
            Confirm = true,
            Metadata = new Dictionary<string, string> { ["payment_id"] = r.PaymentId.ToString() },
        }, cancellationToken: ct);
        var ox = pi.NextAction?.OxxoDisplayDetails ?? throw new InvalidOperationException("Stripe no regresó la ficha de OXXO. Revisa que OXXO esté activo en tu cuenta de Stripe.");
        return new OxxoVoucher(pi.Id, ox.Number, ox.HostedVoucherUrl, ox.ExpiresAfter ?? DateTime.UtcNow.AddDays(3));
    }

    public async Task<bool> IsPaidAsync(string sessionId, CancellationToken ct = default)
    {
        if (IsIntent(sessionId)) return (await Intents().GetAsync(sessionId, cancellationToken: ct)).Status == "succeeded";
        var session = await Sessions().GetAsync(sessionId, cancellationToken: ct);
        return session.PaymentStatus == "paid";
    }

    public async Task<PaymentDetails?> GetDetailsAsync(string sessionId, CancellationToken ct = default)
    {
        PaymentIntent? pi;
        if (IsIntent(sessionId)) pi = await Intents().GetAsync(sessionId, new PaymentIntentGetOptions { Expand = ["latest_charge"] }, cancellationToken: ct);
        else pi = (await Sessions().GetAsync(sessionId, new SessionGetOptions { Expand = ["payment_intent", "payment_intent.latest_charge"] }, cancellationToken: ct)).PaymentIntent;
        if (pi is null) return null;

        // OXXO pendiente: la referencia y la ficha viven en la siguiente acción del PaymentIntent.
        if (pi.NextAction?.OxxoDisplayDetails is { } ox)
            return new("oxxo", "OXXO", ox.Number, ox.HostedVoucherUrl, ox.ExpiresAfter);

        var details = (pi.LatestCharge as Charge)?.PaymentMethodDetails;
        if (details?.Card is { } card)
            return new("card", $"{Brand(card.Brand)} ···· {card.Last4}");
        if (details?.Oxxo is not null) return new("oxxo", "OXXO");
        return null;
    }

    private static string Brand(string? b) => (b ?? "").ToLowerInvariant() switch
    {
        "visa" => "Visa", "mastercard" => "Mastercard", "amex" => "American Express", "" => "Tarjeta",
        var x => char.ToUpperInvariant(x[0]) + x[1..],
    };
}
