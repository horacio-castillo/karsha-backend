using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Domain.Cards;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Domain.Security;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Auth;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Api.Controllers;

/// <summary>
/// Link de pago de venta asistida: «karsha.mx/pagar/{token}». El token va firmado (no se puede inventar ni cambiar el plan)
/// y dura 60 días; el precio siempre se calcula en el servidor al momento de pagar.
/// </summary>
public class PayLinks(IDataProtectionProvider dp)
{
    private static readonly TimeSpan Life = TimeSpan.FromDays(60);
    private ITimeLimitedDataProtector P => dp.CreateProtector("KARSHA.PayLink.v1").ToTimeLimitedDataProtector();

    public string Make(Guid cardId, CardPlan plan) => P.Protect($"{cardId:N}|{(int)plan}|{DateTime.UtcNow.Ticks}", Life);

    public (Guid CardId, CardPlan Plan, DateTime Issued)? Read(string token)
    {
        try
        {
            var parts = P.Unprotect(token).Split('|');
            return (Guid.ParseExact(parts[0], "N"), (CardPlan)int.Parse(parts[1]), new DateTime(long.Parse(parts[2]), DateTimeKind.Utc));
        }
        catch (Exception) { return null; }
    }
}

[ApiController]
[Route("api/pay")]
[AllowAnonymous]
[EnableRateLimiting("public")]
public class PayLinkController(AppDbContext db, PaymentService pay, IConfiguration config) : ControllerBase
{
    private PayLinks Links => new(HttpContext.RequestServices.GetRequiredService<IDataProtectionProvider>());
    private string PublicUrl => (config["App:PublicUrl"] ?? "http://localhost:4200").TrimEnd('/');
    private static object Gone => new { errors = new[] { "Este link de pago ya no es válido. Pide uno nuevo a tu asesor." } };

    /// <summary>Lo que ve el cliente antes de pagar. <paramref name="listo"/>: regresa de la pantalla de cobro (se confirma con el proveedor).</summary>
    [HttpGet("{token}")]
    public async Task<IActionResult> Get(string token, bool listo = false, CancellationToken ct = default)
    {
        if (Links.Read(token) is not { } link) return NotFound(Gone);
        var card = await db.Cards.AsNoTracking().FirstOrDefaultAsync(c => c.Id == link.CardId, ct);
        if (card is null) return NotFound(Gone);
        if (listo) await pay.ConfirmPendingAsync(card.Id, ct);

        var paid = await db.Payments.AsNoTracking().AnyAsync(p => p.CardId == card.Id && p.Status == PaymentStatus.Paid && p.PaidAt >= link.Issued, ct);
        var owner = await db.Users.AsNoTracking().Where(u => u.Id == card.UserId).Select(u => u.FullName).FirstOrDefaultAsync(ct) ?? "";
        var quote = paid ? null : await pay.QuoteAsync(card.UserId, card.Id, link.Plan, null, ct);
        var planName = await db.PlanSettings.AsNoTracking().Where(p => p.Product == card.Product && p.Plan == link.Plan).Select(p => p.Name).FirstOrDefaultAsync(ct) ?? link.Plan.ToString();
        var now = DateTime.UtcNow;
        var oxxo = paid ? null : await db.Payments.AsNoTracking()
            .Where(p => p.CardId == card.Id && p.Status == PaymentStatus.Pending && p.VoucherUrl != null && p.VoucherExpiresAt > now)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new { reference = p.OxxoReference, voucherUrl = p.VoucherUrl, expiresAt = p.VoucherExpiresAt, amountCents = p.AmountCents })
            .FirstOrDefaultAsync(ct);
        return Ok(new
        {
            title = card.Title,
            product = card.Product,
            productLabel = ProductKind.Of(card.Product).Label,
            // Solo el nombre de pila: la página no pide sesión.
            customer = owner.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
            plan = link.Plan.ToString(),
            planName,
            amountCents = quote?.FinalCents ?? 0,
            currency = "mxn",
            status = paid ? "paid" : quote?.Error is null ? "pending" : "unavailable",
            error = paid ? null : quote?.Error,
            slug = paid ? card.Slug : null,
            oxxo,
        });
    }

    /// <summary>Abre la pantalla de cobro del proveedor (tarjeta u OXXO) y regresa a esta misma página.</summary>
    [HttpPost("{token}/checkout")]
    public async Task<IActionResult> Checkout(string token, CancellationToken ct = default)
    {
        if (Links.Read(token) is not { } link) return NotFound(Gone);
        var card = await db.Cards.AsNoTracking().FirstOrDefaultAsync(c => c.Id == link.CardId, ct);
        if (card is null) return NotFound(Gone);
        var email = await db.Users.AsNoTracking().Where(u => u.Id == card.UserId).Select(u => u.Email).FirstOrDefaultAsync(ct) ?? "";
        if (email.EndsWith("@clientes.karsha.mx", StringComparison.OrdinalIgnoreCase)) email = "";
        var back = $"{PublicUrl}/pagar/{Uri.EscapeDataString(token)}";
        var r = await pay.CreateCheckoutAsync(card.UserId, email, card.Id, link.Plan, ct: ct, successUrl: back + "?listo=1", cancelUrl: back);
        return r.Error is not null ? BadRequest(new { errors = new[] { r.Error } }) : Ok(new { url = r.Url });
    }
}

public record PayLinkRequest(CardPlan? Plan, bool Email);

/// <summary>Venta asistida: el Admin arma la tarjeta y le manda al cliente el link de pago o la ficha OXXO.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = Permissions.CardsManageAll)]
public class AdminPayLinkController(AppDbContext db, PaymentService pay, NotificationService notify, IConfiguration config) : ControllerBase
{
    private PayLinks Links => new(HttpContext.RequestServices.GetRequiredService<IDataProtectionProvider>());
    private string PublicUrl => (config["App:PublicUrl"] ?? "http://localhost:4200").TrimEnd('/');

    private async Task<(Card Card, string Name, string? Phone, string? Email)?> LoadAsync(Guid id, CancellationToken ct)
    {
        var card = await db.Cards.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (card is null) return null;
        var u = await db.Users.AsNoTracking().Where(x => x.Id == card.UserId).Select(x => new { x.FullName, x.PhoneNumber, x.Email }).FirstAsync(ct);
        var email = u.Email is { } e && !e.EndsWith("@clientes.karsha.mx", StringComparison.OrdinalIgnoreCase) ? e : null;
        return (card, u.FullName, u.PhoneNumber, email);
    }

    /// <summary>Link de pago que no caduca en 60 días. Con <c>Email</c> también se lo manda al cliente.</summary>
    [HttpPost("cards/{id:guid}/pay-link")]
    public async Task<IActionResult> Link(Guid id, PayLinkRequest r, CancellationToken ct)
    {
        if (await LoadAsync(id, ct) is not { } x) return NotFound();
        var plan = r.Plan ?? x.Card.Plan;
        var q = await pay.QuoteAsync(x.Card.UserId, x.Card.Id, plan, null, ct);
        if (q.Error is not null) return BadRequest(new { errors = new[] { q.Error } });
        var url = $"{PublicUrl}/pagar/{Uri.EscapeDataString(Links.Make(x.Card.Id, plan))}";
        var emailed = r.Email && x.Email is not null && await notify.PayLinkAsync(x.Card.UserId, x.Card.Title, q.FinalCents, url, x.Card.Product);
        return Ok(new { url, amountCents = q.FinalCents, plan = plan.ToString(), title = x.Card.Title, customerName = x.Name, phone = x.Phone, email = x.Email, emailed });
    }

    /// <summary>Ficha OXXO con referencia (vence en 3 días). Al pagarla en tienda, la tarjeta se publica sola.</summary>
    [HttpPost("cards/{id:guid}/oxxo")]
    public async Task<IActionResult> Oxxo(Guid id, PayLinkRequest r, CancellationToken ct)
    {
        if (await LoadAsync(id, ct) is not { } x) return NotFound();
        var (p, error) = await pay.CreateOxxoAsync(x.Card.Id, r.Plan ?? x.Card.Plan, ct);
        if (p is null) return BadRequest(new { errors = new[] { error } });
        var emailed = r.Email && x.Email is not null && await notify.OxxoVoucherAsync(p.Id);
        return Ok(new
        {
            paymentId = p.Id, reference = p.OxxoReference, voucherUrl = p.VoucherUrl, expiresAt = p.VoucherExpiresAt, amountCents = p.AmountCents,
            plan = p.Plan.ToString(), title = x.Card.Title, customerName = x.Name, phone = x.Phone, email = x.Email, emailed,
        });
    }

    /// <summary>Vuelve a mandar por correo una ficha OXXO ya generada.</summary>
    [HttpPost("payments/{id:guid}/oxxo/email")]
    public async Task<IActionResult> EmailOxxo(Guid id) =>
        await db.Payments.AsNoTracking().AnyAsync(p => p.Id == id && p.VoucherUrl != null)
            ? Ok(new { emailed = await notify.OxxoVoucherAsync(id) })
            : NotFound();
}
