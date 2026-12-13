namespace TarjetasPro.Infrastructure.Payments;

public record CheckoutRequest(Guid PaymentId, string CardTitle, int AmountCents, string Currency, string CustomerEmail,
    string SuccessUrl, string CancelUrl);

public record CheckoutSession(string Id, string Url);

/// <summary>Ficha OXXO generada sin que el cliente pase por la pantalla de cobro (venta asistida).</summary>
public record OxxoRequest(Guid PaymentId, string Description, int AmountCents, string Currency, string Name, string Email);

public record OxxoVoucher(string Id, string Reference, string VoucherUrl, DateTime ExpiresAt);

/// <summary>Cómo se está pagando o se pagó: tarjeta (marca y últimos 4) u OXXO (referencia y ficha).</summary>
public record PaymentDetails(string Type, string Label, string? OxxoReference = null, string? VoucherUrl = null, DateTime? VoucherExpiresAt = null);

public interface IPaymentProvider
{
    string Name { get; }
    Task<CheckoutSession> CreateCheckoutAsync(CheckoutRequest request, CancellationToken ct = default);
    /// <summary>Consulta al proveedor si la sesión ya está pagada (no se confía en la redirección del navegador).</summary>
    Task<bool> IsPaidAsync(string sessionId, CancellationToken ct = default);
    /// <summary>Método elegido por el cliente, si el proveedor ya lo conoce.</summary>
    Task<PaymentDetails?> GetDetailsAsync(string sessionId, CancellationToken ct = default);
    /// <summary>Genera la ficha OXXO directamente; el Id que regresa se guarda como ProviderSessionId y llega en el webhook.</summary>
    Task<OxxoVoucher> CreateOxxoAsync(OxxoRequest request, CancellationToken ct = default);
}
