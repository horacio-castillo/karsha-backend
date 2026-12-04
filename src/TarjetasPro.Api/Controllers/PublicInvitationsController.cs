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

namespace TarjetasPro.Api.Controllers;

public record RespondRequest(string? Token, bool Attending, int Passes = 1, string? Message = null);

/// <summary>Lo que ve el invitado: la invitación con su nombre y el formulario para confirmar. Anónimo; el token personal identifica al invitado.</summary>
[ApiController]
[Route("api/public-invitations")]
[EnableRateLimiting("public")]
public class PublicInvitationsController(AppDbContext db) : ControllerBase
{
    private string ApiBase => $"{Request.Scheme}://{Request.Host}";

    [HttpGet("{slug}")]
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
        if (sections?.Sections is { Count: > 0 }) html = CoverHeight.Inject(html);
        // Con portada rápida el front dibuja la portada; no hace falta mandar la plantilla vieja.
        if (sections?.Cover is not null) html = "";
        return Ok(new
        {
            inv.Slug, Title = name, Html = html, inv.EventDate,
            Sections = sections,
            EventPassed = InvitationPlans.EventPassed(inv.EventDate, DateTime.UtcNow),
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
