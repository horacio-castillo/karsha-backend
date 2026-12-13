using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TarjetasPro.Application.Auth;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Infrastructure.Auth;

/// <summary>
/// Manda los correos de la plataforma cuando algo pasa (pago, publicación, vencimiento…).
/// Un correo que falla nunca debe romper el flujo que lo originó: todo se registra en el log y sigue.
/// </summary>
public class NotificationService(AppDbContext db, IEmailSender email, IConfiguration config, ILogger<NotificationService> logger, TarjetasPro.Infrastructure.Logging.SystemLogger syslog)
{
    private string PublicUrl => (config["App:PublicUrl"] ?? "http://localhost:4200").TrimEnd('/');
    private string SupportUrl => config["App:SupportUrl"] ?? $"mailto:{config["Email:From"] ?? "soporte@karsha.mx"}";

    /// <summary>Los clientes de venta asistida sin correo propio usan uno ficticio: a ese no se escribe.</summary>
    private static bool IsReal(string? address) => !string.IsNullOrWhiteSpace(address) && !address.EndsWith("@clientes.karsha.mx", StringComparison.OrdinalIgnoreCase);

    /// <returns>Verdadero si el correo salió.</returns>
    private async Task<bool> SendAsync(Guid userId, Func<string, string> body, string subject)
    {
        try
        {
            var u = await db.Users.AsNoTracking().Where(x => x.Id == userId).Select(x => new { x.Email, x.FullName }).FirstOrDefaultAsync();
            if (u is null || !IsReal(u.Email)) return false;
            await email.SendAsync(u.Email!, subject, body(u.FullName));
            return true;
        }
        catch (Exception ex) { logger.LogError(ex, "No se pudo enviar «{Subject}» al usuario {UserId}", subject, userId); await syslog.ErrorAsync("correo", $"No se pudo enviar «{subject}»: {ex.Message}", ex.ToString(), "SMTP", null, userId); return false; }
    }

    /// <summary>Aviso de que el equipo verificó su correo. El motivo es interno: no va en el mensaje.</summary>
    public Task<bool> EmailVerifiedByTeamAsync(Guid userId) =>
        SendAsync(userId, n => EmailCatalog.VerifiedByTeam(n, $"{PublicUrl}/login", $"{PublicUrl}/olvide-contrasena"), EmailCatalog.VerifiedByTeamSubject);

    /// <summary>Aviso de seguridad de la cuenta (por ejemplo, cuando el equipo le quita la verificación en dos pasos).</summary>
    public Task<bool> SecurityChangedAsync(Guid userId, string what) =>
        SendAsync(userId, n => EmailCatalog.SecurityNotice(n, what, DateTime.UtcNow, $"{PublicUrl}/olvide-contrasena"), EmailCatalog.SecuritySubject);

    /// <summary>Dónde edita el cliente lo que compró (el panel de la invitación, el editor del catálogo, el lienzo…).</summary>
    private string EditUrl(string product, Guid id, bool canvas) => product switch
    {
        Products.Invitations => $"{PublicUrl}/invitaciones/{id}/panel",
        Products.Catalog => canvas ? $"{PublicUrl}/catalogos/{id}/lienzo" : $"{PublicUrl}/catalogos/{id}",
        _ => canvas ? $"{PublicUrl}/tarjetas/{id}/lienzo" : $"{PublicUrl}/tarjetas/{id}",
    };

    /// <summary>Recibo del pago y, si es la primera vez que se publica, el aviso de «ya está publicada».</summary>
    public async Task PaymentPaidAsync(Guid paymentId, bool firstPublish)
    {
        try
        {
            var p = await db.Payments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == paymentId);
            if (p is null) return;
            var k = ProductKind.Of(p.Product);
            var folio = Payment.Folio(p.ReceiptNumber, p.PaidAt) ?? "—";
            await SendAsync(p.UserId, n => EmailCatalog.Receipt(n, folio, p.CardTitle, p.Extra is { } x ? InvitationExtras.Name(x) : p.Plan.ToString(), p.AmountCents, p.MethodName(), p.PaidAt ?? DateTime.UtcNow, p.PeriodEnd, $"{PublicUrl}/recibo/{p.Id}", p.Product), $"Recibo {folio} · KARSHA");
            if (!firstPublish) return;
            // Lo que se ve al publicar: la página pública de la tarjeta, o el panel de la invitación (ahí están los enlaces de cada invitado).
            string? title = null, url = null;
            if (p.Product == Products.Invitations)
            {
                var inv = await db.Invitations.IgnoreQueryFilters().AsNoTracking().Where(i => i.Id == p.CardId).Select(i => new { i.Id, i.Title }).FirstOrDefaultAsync();
                if (inv is not null) { title = inv.Title; url = EditUrl(Products.Invitations, inv.Id, false); }
            }
            else
            {
                var card = await db.Cards.IgnoreQueryFilters().AsNoTracking().Where(c => c.Id == p.CardId).Select(c => new { c.Slug, c.Title }).FirstOrDefaultAsync();
                if (card is not null) { title = card.Title; url = $"{PublicUrl}/{card.Slug}"; }
            }
            if (title is not null && url is not null)
                await SendAsync(p.UserId, n => EmailCatalog.CardPublished(n, title, url, p.Product), $"Tu {k.Noun} ya está {k.Published} · KARSHA");
        }
        catch (Exception ex) { logger.LogError(ex, "Aviso de pago {PaymentId}", paymentId); await syslog.ErrorAsync("correo", ex, "Aviso de pago"); }
    }

    /// <summary>Ficha de OXXO o cobro en efectivo pendiente.</summary>
    public async Task PaymentPendingAsync(Guid paymentId)
    {
        var p = await db.Payments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == paymentId);
        if (p is null || p.Status != PaymentStatus.Pending) return;
        await SendAsync(p.UserId, n => EmailCatalog.CashPending(n, p.CardTitle, p.AmountCents, p.OxxoReference, p.VoucherUrl, p.VoucherExpiresAt, $"{PublicUrl}/pagos", p.Product), "Tu pago está pendiente · KARSHA");
    }

    public async Task PaymentFailedAsync(Guid paymentId)
    {
        var p = await db.Payments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == paymentId);
        if (p is null) return;
        var canvas = p.Product != Products.Invitations && await db.Cards.IgnoreQueryFilters().AsNoTracking().AnyAsync(c => c.Id == p.CardId && c.CanvasJson != null);
        await SendAsync(p.UserId, n => EmailCatalog.PaymentFailed(n, p.CardTitle, p.AmountCents, p.Product == Products.Invitations ? $"{PublicUrl}/invitaciones" : EditUrl(p.Product, p.CardId, canvas)), "No se completó tu pago · KARSHA");
    }

    /// <param name="what">Ej. «tu tarjeta Despacho» o «tu cuenta».</param>
    public Task SuspendedAsync(Guid userId, string what) =>
        SendAsync(userId, n => EmailCatalog.Suspended(n, what, SupportUrl), $"Suspendimos {what} · KARSHA");

    /// <summary>Venta asistida: el link para pagar en línea (tarjeta u OXXO). Verdadero si el correo salió.</summary>
    public Task<bool> PayLinkAsync(Guid userId, string cardTitle, int cents, string payUrl, string product) =>
        SendAsync(userId, n => EmailCatalog.PayLink(n, cardTitle, cents, payUrl, product), $"Tu link de pago · KARSHA");

    /// <summary>Venta asistida: manda la ficha OXXO que generó el Admin. Verdadero si el correo salió.</summary>
    public async Task<bool> OxxoVoucherAsync(Guid paymentId)
    {
        var p = await db.Payments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == paymentId);
        if (p is null) return false;
        return await SendAsync(p.UserId, n => EmailCatalog.CashPending(n, p.CardTitle, p.AmountCents, p.OxxoReference, p.VoucherUrl, p.VoucherExpiresAt, $"{PublicUrl}/pagos", p.Product), "Tu ficha de pago OXXO · KARSHA");
    }

    public Task AssistedSaleAsync(Guid userId, string cardTitle, string slug, bool paid, string? folio) =>
        SendAsync(userId, n => EmailCatalog.AssistedSale(n, cardTitle, $"{PublicUrl}/{slug}", $"{PublicUrl}/login", paid, folio), "Tu tarjeta ya está lista · KARSHA");

    /// <summary>Revisa las tarjetas publicadas: avisa 7 días y 1 día antes de vencer, y cuando vencen. Cada aviso sale una sola vez por vencimiento.</summary>
    public async Task ExpiryNoticesAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        // Por vencer: escalón de 7 días y escalón de 1 día. ExpiryNoticeFor/Days recuerdan el último aviso de este vencimiento.
        var soon = await db.Cards.Where(c => c.Status == CardStatus.Published && c.ExpiresAt != null && c.ExpiresAt > now && c.ExpiresAt <= now.AddDays(7))
            .OrderBy(c => c.ExpiresAt).Take(300).ToListAsync(ct);
        var changed = false;
        foreach (var c in soon)
        {
            var left = Math.Max(1, (int)Math.Ceiling((c.ExpiresAt!.Value - now).TotalDays));
            var stage = left <= 1 ? 1 : 7;
            if (c.ExpiryNoticeFor == c.ExpiresAt && c.ExpiryNoticeDays <= stage) continue;
            var k = ProductKind.Of(c.Product);
            await SendAsync(c.UserId, n => EmailCatalog.ExpiringSoon(n, c.Title, c.ExpiresAt!.Value, left, EditUrl(c.Product, c.Id, c.CanvasJson != null), c.Product),
                $"Tu {k.Noun} vence {(left <= 1 ? "mañana" : $"en {left} días")} · KARSHA");
            c.ExpiryNoticeFor = c.ExpiresAt;
            c.ExpiryNoticeDays = stage;
            changed = true;
        }
        if (changed) await db.SaveChangesAsync(ct);

        // Vencidas: el servicio de vencimiento ya les puso Expired.
        var expired = await db.Cards.Where(c => c.Status == CardStatus.Expired && c.ExpiresAt != null && (c.ExpiredNoticeFor == null || c.ExpiredNoticeFor != c.ExpiresAt))
            .Take(200).ToListAsync(ct);
        foreach (var c in expired)
        {
            // Solo se avisa de las recién vencidas. Las viejas se marcan sin enviar nada: así, al activar este servicio, nadie recibe avisos de tarjetas que vencieron hace meses.
            if (c.ExpiresAt >= now.AddDays(-3))
                await SendAsync(c.UserId, n => EmailCatalog.Expired(n, c.Title, EditUrl(c.Product, c.Id, c.CanvasJson != null), c.Product), $"Tu {ProductKind.Of(c.Product).Noun} venció · KARSHA");
            c.ExpiredNoticeFor = c.ExpiresAt;
        }
        if (expired.Count > 0) await db.SaveChangesAsync(ct);

        await InvitationExpiryNoticesAsync(now, ct);
        await WrappedNoticesAsync(now, ct);
    }

    /// <summary>El día después del evento (a partir de 20 h después de su fecha y hasta 3 días), a quien tiene el Álbum digital:
    /// «ya puedes armar tu Wrapped». Es el momento de más emoción y de compartir. Sale una sola vez por invitación.</summary>
    public async Task WrappedNoticesAsync(DateTime now, CancellationToken ct = default)
    {
        var from = now.AddDays(-3);
        var to = now.AddHours(-20);
        var due = await db.Invitations
            .Where(i => i.WrappedNoticeAt == null && i.EventDate != null && i.EventDate >= from && i.EventDate <= to
                && db.InvitationExtras.Any(x => x.InvitationId == i.Id && x.Key == InvitationExtras.Album))
            .Take(200).ToListAsync(ct);
        foreach (var i in due)
        {
            var photos = await db.AlbumPhotos.CountAsync(p => p.InvitationId == i.Id && p.Status != AlbumPhotoStatus.Hidden, ct);
            await SendAsync(i.UserId, n => EmailCatalog.WrappedReady(n, i.Title, photos, $"{PublicUrl}/invitaciones/{i.Id}/album"), "Ya puedes armar tu Wrapped · KARSHA");
            i.WrappedNoticeAt = now;
        }
        if (due.Count > 0) await db.SaveChangesAsync(ct);
    }

    /// <summary>Lo mismo para las invitaciones: aviso 7 y 1 día antes de que venza el plan y otro cuando se cierra, para que el anfitrión renueve antes de que sus invitados encuentren el enlace cerrado.</summary>
    private async Task InvitationExpiryNoticesAsync(DateTime now, CancellationToken ct)
    {
        var soon = await db.Invitations.Where(i => i.Status == InvitationStatus.Published && i.ExpiresAt != null && i.ExpiresAt > now && i.ExpiresAt <= now.AddDays(7))
            .OrderBy(i => i.ExpiresAt).Take(300).ToListAsync(ct);
        foreach (var i in soon)
        {
            var left = Math.Max(1, (int)Math.Ceiling((i.ExpiresAt!.Value - now).TotalDays));
            var stage = left <= 1 ? 1 : 7;
            if (i.ExpiryNoticeFor == i.ExpiresAt && i.ExpiryNoticeDays <= stage) continue;
            await SendAsync(i.UserId, n => EmailCatalog.ExpiringSoon(n, i.Title, i.ExpiresAt!.Value, left, EditUrl(Products.Invitations, i.Id, false), Products.Invitations),
                $"Tu invitación se cierra {(left <= 1 ? "mañana" : $"en {left} días")} · KARSHA");
            i.ExpiryNoticeFor = i.ExpiresAt;
            i.ExpiryNoticeDays = stage;
        }
        if (soon.Count > 0) await db.SaveChangesAsync(ct);

        var closed = await db.Invitations.Where(i => i.Status == InvitationStatus.Closed && i.ExpiresAt != null && i.ExpiresAt <= now && (i.ExpiredNoticeFor == null || i.ExpiredNoticeFor != i.ExpiresAt))
            .Take(200).ToListAsync(ct);
        foreach (var i in closed)
        {
            // Igual que con las tarjetas: solo se avisa de las recién vencidas.
            if (i.ExpiresAt >= now.AddDays(-3))
                await SendAsync(i.UserId, n => EmailCatalog.Expired(n, i.Title, EditUrl(Products.Invitations, i.Id, false), Products.Invitations), "Tu invitación se cerró · KARSHA");
            i.ExpiredNoticeFor = i.ExpiresAt;
        }
        if (closed.Count > 0) await db.SaveChangesAsync(ct);
    }
}
