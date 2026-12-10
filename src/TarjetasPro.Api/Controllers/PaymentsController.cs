using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Domain.Security;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Api.Controllers;

/// <param name="Monthly">Pagar un mes al precio mensual en lugar del año.</param>
public record CheckoutRequestDto(Guid CardId, CardPlan? Plan = null, string? Coupon = null, bool Monthly = false);
public record ExtraRequestDto(Guid InvitationId, string? Key, string? Coupon = null);
public record QuoteRequestDto(Guid CardId, CardPlan? Plan = null, string? Coupon = null, bool Monthly = false);

[ApiController]
[Route("api/payments")]
public class PaymentsController(PaymentService service, AppDbContext db, IOptions<PaymentOptions> options,
    ILogger<PaymentsController> logger) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue("sub")!);
    /// <summary>Administradores pueden usar el mismo cupón varias veces; un cliente, una sola vez.</summary>
    private bool CanReuseCoupons => User.IsInRole(Roles.Admin) || User.IsInRole(Roles.SuperAdmin);

    /// <summary>Crea el pago y devuelve la URL a la que hay que llevar al cliente.</summary>
    [HttpPost("checkout")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Checkout(CheckoutRequestDto r, CancellationToken ct)
    {
        try
        {
            var email = User.FindFirstValue("email") ?? "";
            var result = await service.CreateCheckoutAsync(UserId, email, r.CardId, r.Plan, r.Coupon, ct, CanReuseCoupons, r.Monthly);
            return result.Error is not null ? BadRequest(new { errors = new[] { result.Error } }) : Ok(new { url = result.Url });
        }
        catch (Exception ex) when (ex is StripeException or InvalidOperationException)
        {
            logger.LogError(ex, "Error al crear el checkout");
            return StatusCode(502, new { errors = new[] { "No se pudo iniciar el pago. Intenta de nuevo más tarde." } });
        }
    }

    /// <summary>
    /// Precios de los extras de invitación (mesa de regalos, álbum) para mostrarlos en la landing, sin sesión.
    /// Solo se publica el nombre, el precio y si está a la venta; el cobro real se calcula siempre en el servidor.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("extras")]
    public async Task<IActionResult> ExtrasPrices(CancellationToken ct)
    {
        var rows = await db.PlanSettings.AsNoTracking()
            .Where(p => p.Product == InvitationExtras.Product && p.Code != null && InvitationExtras.Keys.Contains(p.Code))
            .OrderBy(p => p.SortOrder).ToListAsync(ct);
        return Ok(new
        {
            currency = options.Value.Currency,
            extras = rows.Select(p => new { key = p.Code, name = p.Name, tagline = p.Tagline, priceCents = p.PriceCents, onSale = p.IsActive && p.PriceCents > 0 }),
        });
    }

    /// <summary>Compra un extra de una invitación (mesa de regalos, álbum): pago único que no cambia el plan.</summary>
    [HttpPost("extra/checkout")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> ExtraCheckout(ExtraRequestDto r, CancellationToken ct)
    {
        try
        {
            var email = User.FindFirstValue("email") ?? "";
            var result = await service.CreateExtraCheckoutAsync(UserId, email, r.InvitationId, r.Key, r.Coupon, ct, CanReuseCoupons);
            return result.Error is not null ? BadRequest(new { errors = new[] { result.Error } }) : Ok(new { url = result.Url });
        }
        catch (Exception ex) when (ex is StripeException or InvalidOperationException)
        {
            logger.LogError(ex, "Error al crear el checkout del extra");
            return StatusCode(502, new { errors = new[] { "No se pudo iniciar el pago. Intenta de nuevo más tarde." } });
        }
    }

    [HttpPost("extra/quote")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> ExtraQuote(ExtraRequestDto r, CancellationToken ct)
    {
        var q = await service.QuoteExtraAsync(UserId, r.InvitationId, r.Key, r.Coupon, ct, CanReuseCoupons);
        if (q.Error is not null) return BadRequest(new { errors = new[] { q.Error } });
        return Ok(new { key = q.Key, name = InvitationExtras.Name(q.Key), listPriceCents = q.ListCents, finalPriceCents = q.FinalCents, discountCents = q.DiscountCents, free = q.FinalCents == 0, currency = options.Value.Currency });
    }

    /// <summary>Muestra cuánto pagaría el cliente con un cupón, sin crear ningún pago.</summary>
    [HttpPost("quote")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Quote(QuoteRequestDto r, CancellationToken ct)
    {
        var q = await service.QuoteAsync(UserId, r.CardId, r.Plan, r.Coupon, ct, CanReuseCoupons, r.Monthly);
        if (q.Error is not null) return BadRequest(new { errors = new[] { q.Error } });
        return Ok(new
        {
            listPriceCents = q.PromoCents,
            finalPriceCents = q.FinalCents,
            discountCents = q.DiscountCents,
            percent = q.Coupon?.Percent,
            free = q.FinalCents == 0,
            monthly = q.Monthly,
            currency = options.Value.Currency,
        });
    }

    /// <summary>La página de resultado la llama al volver del proveedor; no confía en la redirección, consulta el pago real.</summary>
    [HttpPost("{id:guid}/confirm")]
    [Authorize]
    public async Task<IActionResult> Confirm(Guid id, CancellationToken ct)
    {
        var result = await service.ConfirmAsync(id, UserId, ct);
        return result is null ? NotFound() : Ok(new { status = result.Status.ToString(), cardId = result.CardId, product = result.Product });
    }

    [HttpGet]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Mine([FromQuery] int? page = null, [FromQuery] int pageSize = 10, [FromQuery] string? product = null)
    {
        var uid = UserId;
        // Con "product" solo salen los pagos de ese producto (cada panel muestra los suyos).
        var mine = db.Payments.AsNoTracking().Where(p => p.UserId == uid);
        if (!string.IsNullOrWhiteSpace(product)) mine = mine.Where(p => p.Product == product);
        var q = mine.OrderByDescending(p => p.CreatedAt);
        var proj = q.Select(p => new PayRow(p.Id, p.Status.ToString(), p.AmountCents, p.Currency, p.CreatedAt, p.PaidAt, p.PeriodEnd, p.CardTitle, p.Extra == InvitationExtras.Gifts ? "Mesa de regalos" : p.Extra == InvitationExtras.Album ? "Álbum digital" : p.Plan.ToString(), p.ReceiptNumber, p.MethodLabel, p.MethodType, p.OxxoReference, p.VoucherUrl, p.VoucherExpiresAt, p.Product));
        // Sin "page" se conserva la lista simple (la usa la pantalla de pago simulado).
        if (page is null) return Ok((await proj.Take(100).ToListAsync()).Select(Shape));
        pageSize = Math.Clamp(pageSize, 1, 50);
        var total = await q.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        var pg = Math.Clamp(page.Value, 1, pages);
        var items = (await proj.Skip((pg - 1) * pageSize).Take(pageSize).ToListAsync()).Select(Shape);
        return Ok(new { items, total, page = pg, pageSize, pages });
    }

    private record PayRow(Guid Id, string Status, int AmountCents, string Currency, DateTime CreatedAt, DateTime? PaidAt, DateTime? PeriodEnd, string Card, string Plan, int? ReceiptNumber, string? Method, string? MethodType, string? OxxoReference, string? VoucherUrl, DateTime? VoucherExpiresAt, string Product);

    private static object Shape(PayRow p) => new
    {
        p.Id, p.Status, p.AmountCents, p.Currency, p.CreatedAt, p.PaidAt, p.PeriodEnd, p.Card, p.Plan, p.Method, p.MethodType, p.OxxoReference, p.VoucherUrl, p.VoucherExpiresAt, p.Product,
        Folio = Payment.Folio(p.ReceiptNumber, p.PaidAt),
    };

    /// <summary>Recibo de un pago cobrado. Solo lo ve su dueño.</summary>
    [HttpGet("{id:guid}/receipt")]
    [Authorize]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken ct)
    {
        var uid = UserId;
        var admin = User.HasClaim(TarjetasPro.Domain.Security.Permissions.ClaimType, TarjetasPro.Domain.Security.Permissions.CardsManageAll);
        var p = await db.Payments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && (x.UserId == uid || admin) && x.Status == PaymentStatus.Paid, ct);
        if (p is null) return NotFound();
        var u = await db.Users.AsNoTracking().Where(x => x.Id == p.UserId).Select(x => new { x.FullName, x.Email }).FirstOrDefaultAsync(ct);
        var months = p.Months;
        return Ok(new
        {
            folio = Payment.Folio(p.ReceiptNumber, p.PaidAt),
            paymentId = p.Id,
            paidAt = p.PaidAt,
            customerName = u?.FullName ?? "",
            customerEmail = u?.Email ?? "",
            card = p.CardTitle,
            plan = p.Extra is { } x ? InvitationExtras.Name(x) : p.Plan.ToString(),
            product = p.Product,
            periodStart = p.PaidAt,
            periodEnd = p.PeriodEnd,
            months,
            subtotalCents = p.AmountCents + p.DiscountCents,
            discountCents = p.DiscountCents,
            couponCode = p.CouponCode,
            totalCents = p.AmountCents,
            currency = p.Currency,
            method = p.MethodName(),
        });
    }

    /// <summary>Webhook de Stripe: anónimo, pero solo se acepta con firma válida.</summary>
    [HttpPost("webhook/stripe")]
    [AllowAnonymous]
    public async Task<IActionResult> StripeWebhookEndpoint(CancellationToken ct)
    {
        var secret = options.Value.Stripe.WebhookSecret;
        if (string.IsNullOrWhiteSpace(secret)) return NotFound();

        string json;
        using (var reader = new StreamReader(Request.Body)) json = await reader.ReadToEndAsync(ct);

        WebhookResult parsed;
        try
        {
            parsed = StripeWebhook.Parse(json, Request.Headers["Stripe-Signature"].ToString(), secret);
        }
        catch (StripeException)
        {
            return BadRequest();
        }

        await service.HandleWebhookAsync(parsed, ct);
        return Ok();
    }
}
