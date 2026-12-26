using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Invitations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Infrastructure.Payments;

public record CheckoutResult(string? Url, string? Error);
public record ConfirmResult(PaymentStatus Status, Guid CardId, string Product);

public class PaymentService(AppDbContext db, IPaymentProvider provider, IOptions<PaymentOptions> options, IConfiguration config, TarjetasPro.Infrastructure.Auth.NotificationService notify)
{
    private readonly PaymentOptions _opt = options.Value;
    private string PublicUrl => (config["App:PublicUrl"] ?? "http://localhost:4200").TrimEnd('/');

    /// <summary>Precio que pagará el cliente. Siempre se calcula en el servidor, nunca viene del cliente.</summary>
    /// <param name="Monthly">Se paga un solo mes al precio mensual del plan, en lugar del periodo normal.</param>
    public record Quote(PayItem? Item, CardPlan Plan, int ListCents, int PromoCents, int FinalCents, Coupon? Coupon, string? Error, bool Monthly = false)
    {
        public int DiscountCents => PromoCents - FinalCents;
    }

    /// <summary>Lo que se está pagando: una tarjeta, menú o catálogo, o una invitación.</summary>
    public record PayItem(Guid Id, string Product, string Title, bool Suspended, CardPlan CurrentPlan, bool Active, bool EverPaid);

    /// <param name="allowReuse">Solo administradores: pueden usar el mismo cupón en varios pagos. Un cliente, una sola vez.</param>
    /// <param name="monthly">Pagar un mes en lugar del año. Solo si el producto se vende por mes (lo decide el Admin en Productos).</param>
    public async Task<Quote> QuoteAsync(Guid userId, Guid cardId, CardPlan? requested, string? couponCode, CancellationToken ct = default, bool allowReuse = false, bool monthly = false)
    {
        static Quote Fail(string msg) => new(null, CardPlan.Sencilla, 0, 0, 0, null, msg);

        var now = DateTime.UtcNow;
        PayItem item;
        var card = await db.Cards.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cardId && c.UserId == userId, ct);
        if (card is not null)
        {
            item = new(card.Id, card.Product, card.Title, card.Status == CardStatus.Suspended, card.Plan,
                card.Status == CardStatus.Published && (card.ExpiresAt is null || card.ExpiresAt > now), card.PaidAt is not null);
        }
        else
        {
            // Los ids son únicos en todo el sistema: el mismo campo sirve para pagar una invitación.
            var inv = await db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == cardId && i.UserId == userId, ct);
            if (inv is null) return Fail("Tarjeta no encontrada.");
            item = new(inv.Id, Products.Invitations, inv.Title, false, inv.Plan, inv.Status == InvitationStatus.Published && InvitationPlans.IsActive(inv, now), inv.PaidAt is not null);
            // Pagar publica la invitación: antes de cobrar se revisa que no salga en blanco.
            if (PublishRules.Message(inv, "pagar") is { } incomplete) return Fail(incomplete);
            var wanted = requested ?? inv.Plan;
            if (!Enum.IsDefined(wanted) || wanted > InvitationPlans.Premium) return Fail("Plan no válido.");
            if (InvitationPlans.IsPremiumCover(SectionRules.Parse(inv.SectionsJson)?.Cover?.Type) && !InvitationPlans.AllowsPremium(wanted))
                return Fail("Tu invitación usa un diseño premium: viene en el plan Premium.");
            if (inv.CanvasJson is not null && !InvitationPlans.AllowsCanvas(wanted))
                return Fail("El diseño libre en el lienzo viene en el plan Pro.");
            var guests = await db.Guests.CountAsync(g => g.InvitationId == inv.Id, ct);
            if (guests > InvitationPlans.GuestLimit(wanted))
                return Fail($"Tienes {guests} invitados y el plan {wanted} admite {InvitationPlans.GuestLimit(wanted)}. Elige un plan mayor o quita invitados.");
        }
        if (item.Suspended)
            return Fail("Esta tarjeta está suspendida. Contacta al administrador.");
        var plan = requested ?? item.CurrentPlan;
        if (!Enum.IsDefined(plan)) return Fail("Plan no válido.");

        // Mientras siga vigente solo se puede mantener o subir de plan (no bajar).
        if (item.Active && plan < item.CurrentPlan)
            return Fail($"Ya tiene el plan {item.CurrentPlan}. Puedes renovarlo o mejorarlo.");

        var promo = (await db.PlanPromotions.AsNoTracking().FirstOrDefaultAsync(p => p.Product == item.Product && p.Plan == plan, ct)) is { } pr && pr.AppliesAt(now) ? pr : null;
        // Producto apagado: no se venden servicios nuevos. Quien ya pagó alguna vez puede seguir renovando.
        if (!item.EverPaid && !await PlanCatalog.IsSellableAsync(db, item.Product, ct))
            return Fail("Este producto no está disponible por ahora.");
        int listPrice;
        if (monthly)
        {
            listPrice = await PlanCatalog.MonthlyPriceAsync(db, plan, item.Product, ct) ?? 0;
            if (listPrice <= 0) return Fail("Este producto se vende solo por año.");
            // Las promociones son del precio anual; el mes se cobra a su precio.
            promo = null;
        }
        else listPrice = await PlanCatalog.PriceAsync(db, plan, item.Product, ct);
        if (listPrice <= 0) return Fail("Este plan no está disponible.");
        var promoPrice = promo?.Apply(listPrice) ?? listPrice;

        var (final, coupon, error) = await ApplyCouponAsync(userId, item.Product, plan, promoPrice, couponCode, allowReuse, now, ct);
        if (error is not null) return Fail(error);
        return new(item, plan, listPrice, promoPrice, final, coupon, null, monthly);
    }

    /// <summary>Valida el cupón y calcula el precio final. <paramref name="plan"/> null: el cobro no es de un plan (un extra) y un cupón ligado a un plan no aplica.</summary>
    private async Task<(int Final, Coupon? Coupon, string? Error)> ApplyCouponAsync(Guid userId, string product, CardPlan? plan, int promoPrice, string? couponCode, bool allowReuse, DateTime now, CancellationToken ct)
    {
        var code = (couponCode ?? "").Trim().ToUpperInvariant();
        if (code.Length == 0) return (promoPrice, null, null);
        var coupon = await db.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == code, ct);
        // Mismo mensaje para cupón inexistente o apagado: no revela qué códigos existen.
        if (coupon is null || !coupon.IsActive) return (0, null, "Ese cupón no es válido.");
        if (coupon.ExpiresAt is { } exp && exp <= now) return (0, null, "Ese cupón ya venció.");
        // Administradores: sin límite de usos (pruebas, regalos, ventas asistidas). Vencimiento y apagado sí cuentan.
        if (!allowReuse && coupon.MaxUses is { } max && coupon.Uses >= max) return (0, null, "Ese cupón ya se agotó.");
        if (coupon.Product is { } cprod && cprod != product) return (0, null, "Ese cupón no aplica a este producto.");
        if (coupon.Plan is { } cp && cp != plan) return (0, null, plan is null ? "Ese cupón no aplica a este producto." : $"Ese cupón solo aplica al plan {cp}.");
        if (!allowReuse && await db.Payments.AnyAsync(p => p.UserId == userId && p.CouponCode == code && p.Status == PaymentStatus.Paid, ct))
            return (0, null, "Ya usaste ese cupón.");
        var final = coupon.Percent >= 100
            ? 0
            : Math.Min(promoPrice, Math.Max(PlanPromotion.MinFinalCents, (int)Math.Round(promoPrice * (100 - coupon.Percent) / 100.0)));
        return (final, coupon, null);
    }

    /// <summary>Precio de un extra para una invitación (mesa de regalos, álbum). Pago único; no cambia el plan ni la vigencia.</summary>
    public record ExtraQuote(Invitation? Invitation, string Key, int ListCents, int FinalCents, Coupon? Coupon, string? Error)
    {
        public int DiscountCents => ListCents - FinalCents;
    }

    public async Task<ExtraQuote> QuoteExtraAsync(Guid userId, Guid invitationId, string? key, string? couponCode, CancellationToken ct = default, bool allowReuse = false)
    {
        var k = (key ?? "").Trim().ToLowerInvariant();
        ExtraQuote Fail(string msg) => new(null, k, 0, 0, null, msg);
        if (!InvitationExtras.IsKey(k)) return Fail("Extra no válido.");
        var inv = await db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == invitationId && i.UserId == userId, ct);
        if (inv is null) return Fail("Invitación no encontrada.");
        if ((await ExtraAccess.OfAsync(db, inv, ct)).Contains(k)) return Fail($"Tu invitación ya tiene {InvitationExtras.Name(k)}.");
        var ps = await db.PlanSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Product == InvitationExtras.Product && p.Code == k, ct);
        // Apagado en Admin (como el álbum mientras se construye): se muestra como «muy pronto» y no se cobra.
        if (ps is null || !ps.IsActive || ps.PriceCents <= 0) return Fail($"{InvitationExtras.Name(k)} estará disponible muy pronto.");
        var (final, coupon, error) = await ApplyCouponAsync(userId, InvitationExtras.Product, null, ps.PriceCents, couponCode, allowReuse, DateTime.UtcNow, ct);
        return error is not null ? Fail(error) : new(inv, k, ps.PriceCents, final, coupon, null);
    }

    public async Task<CheckoutResult> CreateExtraCheckoutAsync(Guid userId, string email, Guid invitationId, string? key, string? couponCode = null, CancellationToken ct = default, bool allowReuse = false)
    {
        var q = await QuoteExtraAsync(userId, invitationId, key, couponCode, ct, allowReuse);
        if (q.Error is not null) return new(null, q.Error);
        var inv = q.Invitation!;
        var free = q.FinalCents == 0;
        var payment = new Payment
        {
            CardId = inv.Id,
            Product = InvitationExtras.Product,
            Extra = q.Key,
            UserId = userId,
            CardTitle = inv.Title.Length > 100 ? inv.Title[..100] : inv.Title,
            Provider = free ? "Coupon" : provider.Name,
            Plan = inv.Plan,
            AmountCents = q.FinalCents,
            Months = 0,
            CouponCode = q.Coupon?.Code,
            DiscountCents = q.Coupon is null ? 0 : q.DiscountCents,
            Currency = _opt.Currency,
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        if (free)
        {
            await ApplyPaidAsync(payment.Id, ct);
            return new($"{PublicUrl}/pago/exito?payment={payment.Id}", null);
        }
        var session = await provider.CreateCheckoutAsync(new CheckoutRequest(
            payment.Id, $"{InvitationExtras.Name(q.Key)}: {inv.Title}", payment.AmountCents, payment.Currency, email,
            SuccessUrl: $"{PublicUrl}/pago/exito?payment={payment.Id}",
            CancelUrl: $"{PublicUrl}/invitaciones/{inv.Id}"), ct);
        payment.ProviderSessionId = session.Id;
        await db.SaveChangesAsync(ct);
        return new(session.Url, null);
    }

    /// <param name="successUrl">A dónde regresa al pagar (por defecto «/pago/exito», que pide sesión). El link de pago usa su propia página pública.</param>
    public async Task<CheckoutResult> CreateCheckoutAsync(Guid userId, string email, Guid cardId, CardPlan? requested, string? couponCode = null, CancellationToken ct = default, bool allowReuse = false, bool monthly = false,
        string? successUrl = null, string? cancelUrl = null)
    {
        var q = await QuoteAsync(userId, cardId, requested, couponCode, ct, allowReuse, monthly);
        if (q.Error is not null) return new(null, q.Error);
        var item = q.Item!;
        var plan = q.Plan;

        var free = q.FinalCents == 0;
        var payment = new Payment
        {
            CardId = item.Id,
            Product = item.Product,
            UserId = userId,
            CardTitle = item.Title,
            Provider = free ? "Coupon" : provider.Name,
            Plan = plan,
            AmountCents = q.FinalCents,
            Months = q.Monthly ? 1 : await PlanMonthsAsync(item.Product, plan, ct),
            CouponCode = q.Coupon?.Code,
            DiscountCents = q.Coupon is null ? 0 : q.DiscountCents,
            Currency = _opt.Currency,
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);

        // Cupón del 100 %: no hay nada que cobrar, la tarjeta se activa de inmediato sin pasar por la pasarela.
        if (free)
        {
            await ApplyPaidAsync(payment.Id, ct);
            return new(successUrl ?? $"{PublicUrl}/pago/exito?payment={payment.Id}", null);
        }

        // Lo que el cliente ve en la pantalla de cobro: «Invitación digital: XV años Regina · Plan Media».
        var label = item.Product switch
        {
            Products.Invitations => "Invitación digital",
            Products.Menu => "Menú digital",
            Products.Catalog => "Catálogo en línea",
            _ => "Tarjeta digital",
        };
        // El nombre del plan es el que el cliente vio al elegirlo (Admin → Productos y planes), no el nombre interno:
        // en invitaciones ProMax se llama «Premium».
        var planName = await db.PlanSettings.AsNoTracking().Where(p => p.Product == item.Product && p.Plan == plan)
            .Select(p => p.Name).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(planName))
            planName = item.Product == Products.Invitations && plan == InvitationPlans.Premium ? "Premium" : plan.ToString();
        var session = await provider.CreateCheckoutAsync(new CheckoutRequest(
            payment.Id, $"{label}: {item.Title} · Plan {planName}", payment.AmountCents, payment.Currency, email,
            SuccessUrl: successUrl ?? $"{PublicUrl}/pago/exito?payment={payment.Id}",
            CancelUrl: cancelUrl ?? $"{PublicUrl}/{(item.Product == Products.Invitations ? "invitaciones" : "dashboard")}"), ct);

        payment.ProviderSessionId = session.Id;
        await db.SaveChangesAsync(ct);
        return new(session.Url, null);
    }

    private static string Label(string product) => product switch
    {
        Products.Invitations => "Invitación digital",
        Products.Menu => "Menú digital",
        Products.Catalog => "Catálogo en línea",
        _ => "Tarjeta digital",
    };

    /// <summary>
    /// Venta asistida: el Admin genera la ficha OXXO a nombre del dueño de la tarjeta, sin que él pase por la pantalla de cobro.
    /// El precio sale del catálogo (igual que en línea). Al pagar en tienda llega el webhook y la tarjeta se publica sola.
    /// </summary>
    public async Task<(Payment? Payment, string? Error)> CreateOxxoAsync(Guid cardId, CardPlan? requested, CancellationToken ct = default)
    {
        var owner = await db.Cards.AsNoTracking().Where(c => c.Id == cardId).Select(c => (Guid?)c.UserId).FirstOrDefaultAsync(ct)
            ?? await db.Invitations.AsNoTracking().Where(i => i.Id == cardId).Select(i => (Guid?)i.UserId).FirstOrDefaultAsync(ct);
        if (owner is null) return (null, "Tarjeta no encontrada.");
        var q = await QuoteAsync(owner.Value, cardId, requested, null, ct);
        if (q.Error is not null) return (null, q.Error);
        if (q.FinalCents < 1000) return (null, "OXXO cobra mínimo $10 MXN. Registra este cobro a mano.");
        var who = await db.Users.AsNoTracking().Where(u => u.Id == owner).Select(u => new { u.FullName, u.Email }).FirstAsync(ct);

        var payment = new Payment
        {
            CardId = q.Item!.Id, Product = q.Item.Product, UserId = owner.Value, CardTitle = q.Item.Title,
            Provider = provider.Name, Plan = q.Plan, AmountCents = q.FinalCents, Currency = _opt.Currency,
            Months = await PlanMonthsAsync(q.Item.Product, q.Plan, ct),
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        try
        {
            var v = await provider.CreateOxxoAsync(new OxxoRequest(payment.Id, $"{Label(q.Item.Product)}: {q.Item.Title} · Plan {q.Plan}",
                payment.AmountCents, payment.Currency, string.IsNullOrWhiteSpace(who.FullName) ? "Cliente KARSHA" : who.FullName, who.Email ?? ""), ct);
            payment.ProviderSessionId = v.Id; payment.MethodType = "oxxo"; payment.MethodLabel = "OXXO";
            payment.OxxoReference = v.Reference; payment.VoucherUrl = v.VoucherUrl; payment.VoucherExpiresAt = v.ExpiresAt;
            await db.SaveChangesAsync(ct);
            return (payment, null);
        }
        catch (Exception ex)
        {
            payment.Status = PaymentStatus.Failed;
            await db.SaveChangesAsync(ct);
            return (null, "No se pudo generar la ficha de OXXO: " + ex.Message);
        }
    }

    /// <summary>Respaldo del webhook para el link de pago: revisa con el proveedor los cobros pendientes recientes de la tarjeta.</summary>
    public async Task ConfirmPendingAsync(Guid cardId, CancellationToken ct = default)
    {
        var pending = await db.Payments.AsNoTracking()
            .Where(p => p.CardId == cardId && p.Status == PaymentStatus.Pending && p.ProviderSessionId != null && p.Provider == provider.Name)
            .OrderByDescending(p => p.CreatedAt).Take(3).Select(p => new { p.Id, p.ProviderSessionId }).ToListAsync(ct);
        foreach (var p in pending)
        {
            try
            {
                if (!await provider.IsPaidAsync(p.ProviderSessionId!, ct)) continue;
                await ApplyPaidAsync(p.Id, ct);
                await SaveDetailsAsync(p.Id, ct);
            }
            catch (Exception) { /* el webhook lo confirmará después */ }
        }
    }

    /// <summary>Consulta al proveedor y, si ya se pagó, activa la tarjeta. Sirve de respaldo cuando el webhook tarda.</summary>
    public async Task<ConfirmResult?> ConfirmAsync(Guid paymentId, Guid userId, CancellationToken ct = default)
    {
        var payment = await db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == paymentId && p.UserId == userId, ct);
        if (payment is null) return null;

        if (payment.Status == PaymentStatus.Pending && payment.ProviderSessionId is not null
            && await provider.IsPaidAsync(payment.ProviderSessionId, ct))
        {
            await ApplyPaidAsync(payment.Id, ct);
            await SaveDetailsAsync(payment.Id, ct);
        }
        // Pagado pero nunca activado (la activación se cortó a medias): al volver a confirmar, se publica.
        else if (payment.Status == PaymentStatus.Paid) await ApplyPaidAsync(payment.Id, ct, sendEmails: false);

        var status = await db.Payments.Where(p => p.Id == paymentId).Select(p => p.Status).FirstAsync(ct);
        return new(status, payment.CardId, payment.Product);
    }

    public async Task HandleWebhookAsync(WebhookResult result, CancellationToken ct = default)
    {
        if (result.SessionId is null || result.Outcome == WebhookOutcome.Ignored) return;
        var id = await db.Payments.Where(p => p.ProviderSessionId == result.SessionId)
            .Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);
        if (id is null) return;

        switch (result.Outcome)
        {
            case WebhookOutcome.Paid: await ApplyPaidAsync(id.Value, ct); await SaveDetailsAsync(id.Value, ct); break;
            case WebhookOutcome.Awaiting: await SaveDetailsAsync(id.Value, ct); await notify.PaymentPendingAsync(id.Value); break;
            case WebhookOutcome.Failed: if (await SetPendingToAsync(id.Value, PaymentStatus.Failed, ct) > 0) await notify.PaymentFailedAsync(id.Value); break;
            case WebhookOutcome.Expired: if (await SetPendingToAsync(id.Value, PaymentStatus.Expired, ct) > 0) await notify.PaymentFailedAsync(id.Value); break;
        }
    }

    /// <summary>Guarda cómo paga el cliente (tarjeta u OXXO). Si el proveedor falla, no se pierde el cobro: solo queda sin detalle.</summary>
    private async Task SaveDetailsAsync(Guid id, CancellationToken ct)
    {
        try
        {
            var sid = await db.Payments.Where(p => p.Id == id).Select(p => p.ProviderSessionId).FirstOrDefaultAsync(ct);
            if (sid is null || await provider.GetDetailsAsync(sid, ct) is not { } d) return;
            await db.Payments.Where(p => p.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(p => p.MethodType, d.Type).SetProperty(p => p.MethodLabel, d.Label)
                .SetProperty(p => p.OxxoReference, d.OxxoReference).SetProperty(p => p.VoucherUrl, d.VoucherUrl)
                .SetProperty(p => p.VoucherExpiresAt, d.VoucherExpiresAt), ct);
        }
        catch (Exception) { /* es informativo; el pago ya quedó registrado */ }
    }

    private Task<int> SetPendingToAsync(Guid id, PaymentStatus status, CancellationToken ct) =>
        db.Payments.Where(p => p.Id == id && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, status), ct);

    /// <summary>Cobro registrado a mano por el Admin (efectivo, transferencia…). Si <paramref name="paid"/> activa la tarjeta ya; si no, queda pendiente de liquidar.</summary>
    public async Task<Payment> RegisterManualAsync(Card card, CardPlan plan, int amountCents, string method, bool paid, CancellationToken ct = default, bool sendEmails = true)
    {
        var payment = new Payment
        {
            CardId = card.Id, UserId = card.UserId, CardTitle = card.Title, Provider = method, Plan = plan,
            AmountCents = amountCents, Currency = _opt.Currency,
            Months = await PlanMonthsAsync(card.Product, plan, ct),
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        if (paid) await ApplyPaidAsync(payment.Id, ct, sendEmails);
        else if (sendEmails) await notify.PaymentPendingAsync(payment.Id);
        return payment;
    }

    /// <summary>¿La cuenta es Admin o SuperAdmin? (mismo criterio que permite reutilizar cupones al pagar).</summary>
    private Task<bool> IsAdminAsync(Guid userId, CancellationToken ct) =>
        (from ur in db.UserRoles
         join r in db.Roles on ur.RoleId equals r.Id
         where ur.UserId == userId && (r.Name == TarjetasPro.Domain.Security.Roles.Admin || r.Name == TarjetasPro.Domain.Security.Roles.SuperAdmin)
         select ur.UserId).AnyAsync(ct);

    private async Task<int> PlanMonthsAsync(string product, CardPlan plan, CancellationToken ct) =>
        await db.PlanSettings.AsNoTracking().Where(p => p.Product == product && p.Plan == plan).Select(p => (int?)p.Months).FirstOrDefaultAsync(ct) ?? _opt.Months;

    /// <summary>Liquida un cobro manual pendiente: activa la tarjeta y asigna el folio del recibo.</summary>
    public Task MarkPaidManualAsync(Guid paymentId, CancellationToken ct = default) => ApplyPaidAsync(paymentId, ct);

    /// <summary>Idempotente: webhook y confirmación pueden llegar a la vez y solo uno extiende la vigencia.</summary>
    private async Task ApplyPaidAsync(Guid paymentId, CancellationToken ct, bool sendEmails = true)
    {
        var payment = await db.Payments.AsNoTracking().FirstAsync(p => p.Id == paymentId, ct);
        if (payment.Product == InvitationExtras.Product) { await ApplyExtraPaidAsync(payment, ct, sendEmails); return; }
        Card? card = null;
        Invitation? inv = null;
        if (payment.Product == Products.Invitations) inv = await db.Invitations.FirstOrDefaultAsync(i => i.Id == payment.CardId, ct);
        else card = await db.Cards.FirstOrDefaultAsync(c => c.Id == payment.CardId, ct);
        if (card is null && inv is null) return;

        var now = DateTime.UtcNow;
        var currentEnd = card?.ExpiresAt ?? inv?.ExpiresAt;
        var published = card is not null ? card.Status == CardStatus.Published : inv!.Status == InvitationStatus.Published;
        // Renovar antes de vencer suma meses al periodo vigente en lugar de perder los días restantes.
        var start = currentEnd is { } e && e > now ? e : now;
        var renewing = currentEnd is { } cur && cur > now && published;
        var end = start.AddMonths(payment.Months);
        // Una invitación no debe cerrarse antes de su evento: si el plan se queda corto, la vigencia llega hasta unos días después de la fiesta.
        if (inv is not null)
        {
            var grace = await db.ProductSettings.AsNoTracking().Where(p => p.Key == payment.Product && p.PerEvent).Select(p => (int?)p.EventGraceDays).FirstOrDefaultAsync(ct);
            end = InvitationPlans.CoverEvent(end, inv.EventDate, grace ?? InvitationPlans.GraceDaysAfterEvent);
        }

        var claimed = await db.Payments.Where(p => p.Id == paymentId && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, PaymentStatus.Paid)
                .SetProperty(p => p.PaidAt, now)
                .SetProperty(p => p.PeriodEnd, end), ct);
        // Un pago que quedó «Pagado» sin activar nada se termina aquí; lo ya activado no se toca.
        var recover = claimed == 0 && payment.Status == PaymentStatus.Paid && payment.Extra is null && (inv is not null
            ? inv.PaidAt is null && inv.Status == InvitationStatus.Draft
            : card!.PaidAt is null && card.Status == CardStatus.Draft);
        if (claimed == 0 && !recover) return;
        if (recover) sendEmails = false;

        // Los usos de un administrador no cuentan: no le gastan el cupo a los clientes.
        if (payment.CouponCode is { } used && !await IsAdminAsync(payment.UserId, ct))
            await db.Coupons.Where(c => c.Code == used).ExecuteUpdateAsync(s => s.SetProperty(c => c.Uses, c => c.Uses + 1), ct);

        if (inv is not null)
        {
            var firstInv = inv.PaidAt is null;
            inv.PaidAt ??= now;
            inv.ExpiresAt = end;
            inv.Plan = renewing ? (CardPlan)Math.Max((int)inv.Plan, (int)payment.Plan) : payment.Plan;
            inv.Status = InvitationStatus.Published;
            inv.UpdatedAt = now;
            await db.SaveChangesAsync(ct);
            await AssignReceiptAsync(paymentId, ct);
            if (sendEmails) await notify.PaymentPaidAsync(paymentId, firstInv);
            return;
        }

        var firstPublish = card!.PaidAt is null && card.Status != CardStatus.Suspended;
        card.PaidAt ??= now;
        card.ExpiresAt = end;
        // Vigente: nunca baja de plan. Vencida: arranca con el plan que acaba de pagar.
        card.Plan = renewing ? (CardPlan)Math.Max((int)card.Plan, (int)payment.Plan) : payment.Plan;
        // Una tarjeta suspendida por el Admin no se reactiva sola con un pago.
        if (card.Status != CardStatus.Suspended) card.Status = CardStatus.Published;
        card.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await AssignReceiptAsync(paymentId, ct);
        if (sendEmails) await notify.PaymentPaidAsync(paymentId, firstPublish);
    }

    /// <summary>Extra pagado: queda activo en la invitación. No toca el plan, la vigencia ni el estado de publicación.</summary>
    private async Task ApplyExtraPaidAsync(Payment payment, CancellationToken ct, bool sendEmails)
    {
        var now = DateTime.UtcNow;
        var claimed = await db.Payments.Where(p => p.Id == payment.Id && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.Paid).SetProperty(p => p.PaidAt, now), ct);
        if (claimed == 0) return;
        await AssignReceiptAsync(payment.Id, ct);
        if (payment.CouponCode is { } used && !await IsAdminAsync(payment.UserId, ct))
            await db.Coupons.Where(c => c.Code == used).ExecuteUpdateAsync(s => s.SetProperty(c => c.Uses, c => c.Uses + 1), ct);
        var key = payment.Extra ?? "";
        if (InvitationExtras.IsKey(key) && !await db.InvitationExtras.AnyAsync(x => x.InvitationId == payment.CardId && x.Key == key, ct))
        {
            db.InvitationExtras.Add(new InvitationExtra { InvitationId = payment.CardId, Key = key, Source = InvitationExtras.SourcePaid, PaymentId = payment.Id, CreatedAt = now });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { /* el índice único lo protege si webhook y confirmación llegan a la vez */ }
        }
        if (sendEmails) await notify.PaymentPaidAsync(payment.Id, false);
    }

    /// <summary>Folio consecutivo del recibo. Si dos pagos coinciden, el índice único obliga a reintentar con el siguiente número.</summary>
    private async Task AssignReceiptAsync(Guid paymentId, CancellationToken ct)
    {
        if (await db.Payments.AnyAsync(p => p.Id == paymentId && p.ReceiptNumber != null, ct)) return;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var next = (await db.Payments.MaxAsync(p => p.ReceiptNumber, ct) ?? 0) + 1;
            try
            {
                await db.Payments.Where(p => p.Id == paymentId).ExecuteUpdateAsync(s => s.SetProperty(p => p.ReceiptNumber, next), ct);
                break;
            }
            // ExecuteUpdateAsync no envuelve el error: el folio repetido llega como DbException del proveedor.
            catch (Exception ex) when (attempt < 4 && ex is DbException or DbUpdateException) { }
        }
    }
}
