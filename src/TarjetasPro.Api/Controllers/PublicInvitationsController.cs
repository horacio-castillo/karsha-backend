using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Invitations;
using TarjetasPro.Application.Canvas;
using TarjetasPro.Application.Templates;
using TarjetasPro.Domain.Cards;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Api.Controllers;

public record RespondRequest(string? Token, bool Attending, int Passes = 1, string? Message = null);
public record GiftReserveRequest(string? Token);
public record GiftContributeRequest(string? Token, decimal Amount, string? Note = null);

/// <summary>Lo que ve el invitado: la invitación con su nombre y el formulario para confirmar. Anónimo; el token personal identifica al invitado.</summary>
[ApiController]
[Route("api/public-invitations")]
[EnableRateLimiting("public")]
public class PublicInvitationsController(AppDbContext db) : ControllerBase
{
    private string ApiBase => $"{Request.Scheme}://{Request.Host}";

    [HttpGet("{slug}")]
    [EnableRateLimiting("public-read")]
    public async Task<IActionResult> Get(string slug, [FromQuery(Name = "g")] string? token)
    {
        var inv = await Load(slug);
        if (inv?.Template is null) return NotFound();
        if (!IsOpen(inv)) return Closed(inv);

        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(inv.DataJson) ?? [];
        Guest? guest = null;
        if (!string.IsNullOrWhiteSpace(token))
        {
            guest = await db.Guests.FirstOrDefaultAsync(g => g.InvitationId == inv.Id && g.Token == token);
            if (guest is not null)
            {
                data["invitado"] = guest.Name;
                if (guest.OpenedAt is null) { guest.OpenedAt = DateTime.UtcNow; await db.SaveChangesAsync(); }
            }
        }

        string Get(string k) => data.TryGetValue(k, out var v) ? v.Trim() : "";
        var name = Get("nombre") is { Length: > 0 } n ? n : inv.Title;
        var html = InvitationsController.CanvasOf(inv) is { } canvas
            ? CanvasRules.Render(InvitationsController.WithGuest(canvas, guest?.Name), ApiBase, watermark: false)
            : TemplateRenderer.Render(inv.Template.Html, inv.Template.Css, data, ApiBase);
        // Con secciones, la portada avisa su altura para que la página siga hacia abajo con un solo scroll.
        var sections = SectionRules.Parse(inv.SectionsJson) is { } s ? s with { Sections = s.Sections?.Where(x => x.Visible).ToList() } : null;
        // La mesa de regalos se publica solo con su extra (pagado, heredado o incluido en Pro y Premium).
        var extras = await ExtraAccess.OfAsync(db, inv);
        sections = ExtraAccess.Filter(sections, extras);
        if (sections?.Sections is { Count: > 0 }) html = CoverHeight.Inject(html);
        // Con portada rápida el front dibuja la portada; no hace falta mandar la plantilla vieja.
        if (sections?.Cover is not null) html = "";
        return Ok(new
        {
            inv.Slug, Title = name, Html = html, inv.EventDate,
            Sections = sections,
            Gifts = SectionRules.RegistryItems(sections).Count > 0 ? await GiftState(inv.Id, guest?.Id) : null,
            EventPassed = InvitationPlans.EventPassed(inv.EventDate, DateTime.UtcNow),
            // Con el álbum pagado, el día del evento la invitación lleva a subir fotos (además del QR de las mesas).
            Album = extras.Contains(InvitationExtras.Album) && InvitationPlans.AlbumTime(inv.EventDate, DateTime.UtcNow),
            Guest = guest is null ? null : new
            {
                guest.Name, guest.MaxPasses, Status = guest.Status.ToString(), guest.ConfirmedPasses, guest.Message,
                Table = SeatingRules.TableNames(SeatingRules.Parse(inv.SeatingJson)).GetValueOrDefault(guest.Id.ToString()),
            },
        });
    }

    [HttpPost("{slug}/respond")]
    public async Task<IActionResult> Respond(string slug, RespondRequest r)
    {
        var inv = await Load(slug);
        if (inv is null) return NotFound();
        if (!IsOpen(inv)) return Closed(inv);
        if (InvitationPlans.EventPassed(inv.EventDate, DateTime.UtcNow))
            return BadRequest(new { errors = new[] { "Este evento ya se realizó, por eso ya no se reciben confirmaciones." } });
        if (string.IsNullOrWhiteSpace(r.Token)) return BadRequest(new { errors = new[] { "Abre tu invitación desde el enlace que te enviaron para poder confirmar." } });
        var guest = await db.Guests.FirstOrDefaultAsync(g => g.InvitationId == inv.Id && g.Token == r.Token);
        if (guest is null) return NotFound();

        if (r.Attending)
        {
            if (r.Passes < 1 || r.Passes > guest.MaxPasses)
                return BadRequest(new { errors = new[] { $"Tienes hasta {guest.MaxPasses} {(guest.MaxPasses == 1 ? "pase" : "pases")}." } });
            guest.Status = GuestStatus.Confirmed;
            guest.ConfirmedPasses = r.Passes;
        }
        else
        {
            guest.Status = GuestStatus.Declined;
            guest.ConfirmedPasses = 0;
        }
        var msg = (r.Message ?? "").Trim();
        guest.Message = msg.Length == 0 ? null : msg[..Math.Min(msg.Length, 300)];
        guest.RespondedAt = DateTime.UtcNow;
        if (guest.OpenedAt is null) guest.OpenedAt = guest.RespondedAt;
        await db.SaveChangesAsync();
        return Ok(new { status = guest.Status.ToString(), guest.ConfirmedPasses });
    }

    // ---------- Lista de regalos ----------

    /// <summary>El invitado aparta un regalo para que nadie más lo compre.</summary>
    [HttpPost("{slug}/gifts/{itemId}/reserve")]
    public async Task<IActionResult> Reserve(string slug, string itemId, GiftReserveRequest r)
    {
        var (inv, guest, item, error) = await GiftContext(slug, itemId, r.Token);
        if (error is not null) return error;
        if (item!.IsFund) return Bad("Este regalo es un fondo: en lugar de apartarlo, puedes aportar.");
        var taken = await db.GiftClaims.Where(c => c.InvitationId == inv!.Id && c.ItemId == item.Id && c.Kind == GiftClaimKind.Reserve).ToListAsync();
        if (taken.Any(c => c.GuestId == guest!.Id)) return Ok(new { gifts = await GiftState(inv!.Id, guest!.Id) });
        if (taken.Count > 0) return Conflict(new { errors = new[] { "Alguien más ya apartó este regalo. Elige otro de la lista." }, gifts = await GiftState(inv!.Id, guest!.Id) });
        db.GiftClaims.Add(new GiftClaim { InvitationId = inv!.Id, GuestId = guest!.Id, ItemId = item.Id, Kind = GiftClaimKind.Reserve });
        await db.SaveChangesAsync();
        return Ok(new { gifts = await GiftState(inv.Id, guest.Id) });
    }

    /// <summary>El invitado suelta un regalo que había apartado.</summary>
    [HttpDelete("{slug}/gifts/{itemId}/reserve")]
    public async Task<IActionResult> Unreserve(string slug, string itemId, [FromQuery(Name = "g")] string? token)
    {
        var (inv, guest, item, error) = await GiftContext(slug, itemId, token);
        if (error is not null) return error;
        var mine = await db.GiftClaims.Where(c => c.InvitationId == inv!.Id && c.ItemId == item!.Id && c.Kind == GiftClaimKind.Reserve && c.GuestId == guest!.Id).ToListAsync();
        db.GiftClaims.RemoveRange(mine);
        await db.SaveChangesAsync();
        return Ok(new { gifts = await GiftState(inv!.Id, guest!.Id) });
    }

    /// <summary>
    /// El invitado avisa que transfirió a un fondo. El dinero no pasa por KARSHA: esto solo deja el aviso
    /// para que los anfitriones lo revisen en su cuenta y lo marquen como recibido.
    /// </summary>
    [HttpPost("{slug}/gifts/{itemId}/contribute")]
    public async Task<IActionResult> Contribute(string slug, string itemId, GiftContributeRequest r)
    {
        var (inv, guest, item, error) = await GiftContext(slug, itemId, r.Token);
        if (error is not null) return error;
        if (!item!.IsFund) return Bad("Este regalo se aparta; las aportaciones son para los fondos.");
        var cents = (int)Math.Round(Math.Clamp(r.Amount, 0, 2_000_000) * 100);
        if (cents < 100 || cents > GiftClaim.MaxAmountCents) return Bad("Escribe cuánto aportaste, entre $1 y $1,000,000.");
        var mine = await db.GiftClaims.CountAsync(c => c.InvitationId == inv!.Id && c.GuestId == guest!.Id && c.Kind == GiftClaimKind.Contribution);
        if (mine >= GiftClaim.MaxNoticesPerGuest) return Bad("Ya enviaste varios avisos. Si hay un error, escríbele directo a los anfitriones.");
        var note = (r.Note ?? "").Trim();
        db.GiftClaims.Add(new GiftClaim
        {
            InvitationId = inv!.Id, GuestId = guest!.Id, ItemId = item.Id, Kind = GiftClaimKind.Contribution, AmountCents = cents,
            Note = note.Length == 0 ? null : note[..Math.Min(note.Length, 200)],
        });
        await db.SaveChangesAsync();
        return Ok(new { gifts = await GiftState(inv.Id, guest.Id) });
    }

    /// <summary>
    /// Estado de cada renglón para quien mira la invitación. A los demás invitados nunca se les dice quién apartó:
    /// solo «apartado». Los fondos suman lo que los anfitriones ya marcaron como recibido.
    /// </summary>
    private async Task<List<object>> GiftState(Guid invitationId, Guid? guestId)
    {
        var claims = await db.GiftClaims.AsNoTracking().Where(c => c.InvitationId == invitationId).ToListAsync();
        return claims.GroupBy(c => c.ItemId).Select(g => (object)new
        {
            ItemId = g.Key,
            Reserved = g.Any(c => c.Kind == GiftClaimKind.Reserve),
            Mine = guestId is { } me && g.Any(c => c.Kind == GiftClaimKind.Reserve && c.GuestId == me),
            RaisedCents = g.Where(c => c.Kind == GiftClaimKind.Contribution && c.Received).Sum(c => c.AmountCents ?? 0),
            Givers = g.Where(c => c.Kind == GiftClaimKind.Contribution && c.Received).Select(c => c.GuestId).Distinct().Count(),
            MyPendingCents = guestId is { } me2 ? g.Where(c => c.Kind == GiftClaimKind.Contribution && !c.Received && c.GuestId == me2).Sum(c => c.AmountCents ?? 0) : 0,
        }).ToList();
    }

    /// <summary>Invitación abierta, invitado con su enlace personal y un renglón que exista en la lista de regalos.</summary>
    private async Task<(Invitation? Inv, Guest? Guest, SectionRules.RegistryItem? Item, IActionResult? Error)> GiftContext(string slug, string itemId, string? token)
    {
        var inv = await Load(slug);
        if (inv is null) return (null, null, null, NotFound());
        if (!IsOpen(inv)) return (null, null, null, Closed(inv));
        if (string.IsNullOrWhiteSpace(token)) return (null, null, null, Bad("Abre tu invitación desde el enlace que te enviaron para apartar o aportar."));
        var guest = await db.Guests.FirstOrDefaultAsync(g => g.InvitationId == inv.Id && g.Token == token);
        if (guest is null) return (null, null, null, NotFound());
        var item = SectionRules.RegistryItems(SectionRules.Parse(inv.SectionsJson)).FirstOrDefault(i => i.Id == itemId);
        if (item is null || !(await ExtraAccess.OfAsync(db, inv)).Contains(InvitationExtras.Gifts))
            return (null, null, null, NotFound(new { errors = new[] { "Ese regalo ya no está en la lista." } }));
        return (inv, guest, item, null);
    }

    private BadRequestObjectResult Bad(string msg) => BadRequest(new { errors = new[] { msg } });

    /// <summary>Publicada y con plan vigente: la única que recibe visitas y confirmaciones.</summary>
    private static bool IsOpen(Invitation inv) =>
        inv.Status == InvitationStatus.Published && inv.ExpiresAt != null && inv.ExpiresAt > DateTime.UtcNow;

    /// <summary>Una invitación que ya cerró o venció responde 410 con su título, para mostrar un aviso propio en vez de «no existe».</summary>
    private IActionResult Closed(Invitation inv) =>
        StatusCode(StatusCodes.Status410Gone, new { closed = true, title = inv.Title });

    /// <summary>Busca la invitación publicada o cerrada (las borrador no se ven). Si su dueño está inactivo, tampoco.</summary>
    private Task<Invitation?> Load(string slug)
    {
        var normalized = SlugRules.Normalize(slug);
        return db.Invitations.Include(i => i.Template)
            .FirstOrDefaultAsync(i => i.Slug == normalized
                && (i.Status == InvitationStatus.Published || i.Status == InvitationStatus.Closed)
                && db.Users.Any(u => u.Id == i.UserId && u.IsActive));
    }
}
