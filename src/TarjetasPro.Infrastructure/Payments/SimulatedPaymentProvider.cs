using Microsoft.Extensions.Configuration;

namespace TarjetasPro.Infrastructure.Payments;

/// <summary>Solo para desarrollo: la "pasarela" es una página de la propia app y cualquier confirmación cuenta como pago.</summary>
public class SimulatedPaymentProvider(IConfiguration config) : IPaymentProvider
{
    public string Name => "Simulated";

    public Task<CheckoutSession> CreateCheckoutAsync(CheckoutRequest r, CancellationToken ct = default)
    {
        var baseUrl = (config["App:PublicUrl"] ?? "http://localhost:4200").TrimEnd('/');
        return Task.FromResult(new CheckoutSession($"sim_{r.PaymentId:N}", $"{baseUrl}/pago/simulado/{r.PaymentId}"));
    }

    public Task<PaymentDetails?> GetDetailsAsync(string sessionId, CancellationToken ct = default) => Task.FromResult<PaymentDetails?>(new("card", "Tarjeta (prueba)"));

    public Task<OxxoVoucher> CreateOxxoAsync(OxxoRequest r, CancellationToken ct = default)
    {
        var baseUrl = (config["App:PublicUrl"] ?? "http://localhost:4200").TrimEnd('/');
        var digits = new string(r.PaymentId.ToString("N").Where(char.IsDigit).Concat("0000000000000000").Take(14).ToArray());
        return Task.FromResult(new OxxoVoucher($"sim_{r.PaymentId:N}", "9300" + digits, $"{baseUrl}/pago/simulado/{r.PaymentId}", DateTime.UtcNow.AddDays(3)));
    }

    public Task<bool> IsPaidAsync(string sessionId, CancellationToken ct = default) => Task.FromResult(true);
}
