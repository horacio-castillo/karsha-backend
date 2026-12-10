using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Canvas;
using TarjetasPro.Application.Invitations;
using TarjetasPro.Application.Templates;
using TarjetasPro.Domain.Cards;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Domain.Security;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Api.Controllers;

public record InvitationInput(string? Title, Guid TemplateId, string? Slug, Dictionary<string, string>? Data, DateTime? EventDate, CanvasDoc? Canvas = null);
public record InvitationPreviewRequest(Guid TemplateId, Dictionary<string, string>? Data, CanvasDoc? Canvas = null);
public record GuestInput(string? Name, string? Phone, int Passes = 1);
public record AddGuestsRequest(GuestInput[]? Guests);
public record GiftReceivedRequest(bool Received);

/// <summary>Invitaciones del anfitrión: datos del evento, lista de invitados y panel de respuestas.</summary>
[ApiController]
[Route("api/invitations")]
[Authorize]
public class InvitationsController(AppDbContext db) : ControllerBase
{
    /// <summary>Hora de México (sin horario de verano desde 2022). Las fechas de evento se guardan en UTC.</summary>
    private static readonly TimeZoneInfo Mx = FindMx();
    private static TimeZoneInfo FindMx() { try { return TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City"); } catch { return TimeZoneInfo.CreateCustomTimeZone("MX", TimeSpan.FromHours(-6), "México", "México"); } }
    private static DateTime MxDate(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Mx).Date;
    private const int MaxGuests = 500;
    private const int MaxPerRequest = 200;

    private Guid UserId => Guid.Parse(User.FindFirstValue("sub")!);
    private string ApiBase => $"{Request.Scheme}://{Request.Host}";

    // ---------- Invitaciones ----------

    [HttpGet]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> List()
    {
        var uid = UserId;
        // «Respuestas recientes»: lo que llegó en las últimas 48 h, para el aviso de «Mis invitaciones».
        var now = DateTime.UtcNow;
        var since = now.AddHours(-48);
        var rows = await db.Invitations.AsNoTracking().Where(i => i.UserId == uid)
            .OrderByDescending(i => i.UpdatedAt)
            .Select(i => new
            {
                i.Id, i.Title, i.Slug, Status = i.Status.ToString(), i.EventDate, TemplateName = i.Template!.Name,
                Plan = i.Plan.ToString(), i.ExpiresAt, Paid = i.PaidAt != null, PlanLocked = i.PaidAt != null && i.ExpiresAt != null && i.ExpiresAt > now,
                IsCanvas = i.CanvasJson != null,
                // Portada premium (ver InvitationPlans.PremiumPrefix): el diálogo de pago ofrece solo el plan Premium.
                IsPremium = i.SectionsJson != null && i.SectionsJson.Contains("\"premium-"),
                Guests = i.Guests.Count,
                // Lugares (pases) en total: «Confirmed» cuenta lugares, no invitados.
                Passes = i.Guests.Sum(g => g.MaxPasses),
                Confirmed = i.Guests.Where(g => g.Status == GuestStatus.Confirmed).Sum(g => g.ConfirmedPasses),
                Declined = i.Guests.Count(g => g.Status == GuestStatus.Declined),
                Pending = i.Guests.Count(g => g.Status == GuestStatus.Pending),
                Recent = i.Guests.Count(g => g.RespondedAt != null && g.RespondedAt >= since),
            }).ToListAsync();
        return Ok(rows);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Get(Guid id)
    {
        var inv = await Find(id, withTemplate: true);
        return inv is null ? NotFound() : Ok(await DetailAsync(inv));
    }

    [HttpGet("slug-check")]
    [Authorize(Policy = Permissions.CardsCreate)]
    public async Task<IActionResult> SlugCheck(string slug, Guid? excludeId)
    {
        var normalized = SlugRules.Normalize(slug);
        if (SlugRules.Validate(normalized) is { } reason) return Ok(new { available = false, slug = normalized, reason });
        var taken = await db.Invitations.IgnoreQueryFilters().AnyAsync(i => i.Slug == normalized && i.Id != excludeId);
        return Ok(new { available = !taken, slug = normalized, reason = taken ? "Ese enlace ya está en uso." : null });
    }

    [HttpPost]
    [Authorize(Policy = Permissions.CardsCreate)]
    public async Task<IActionResult> Create(InvitationInput r)
    {
        var template = await TemplateFor(r);
        if (template is null) return Bad("Elige una plantilla de invitación válida.");
        var title = (r.Title ?? "").Trim();
        if (title.Length is < 2 or > 100) return Bad("Ponle un nombre a tu invitación (2 a 100 caracteres).");

        var slug = SlugRules.Normalize(string.IsNullOrWhiteSpace(r.Slug) ? title : r.Slug);
        if (string.IsNullOrWhiteSpace(r.Slug)) slug = await UniqueSlug(slug);
        if (SlugRules.Validate(slug) is { } reason) return Bad(reason);
        if (await db.Invitations.IgnoreQueryFilters().AnyAsync(i => i.Slug == slug)) return Bad("Ese enlace ya está en uso.");

        var inv = new Invitation
        {
            UserId = UserId, TemplateId = template.Id, Title = title, Slug = slug,
            DataJson = JsonSerializer.Serialize(CleanData(r.Data)), EventDate = r.EventDate?.ToUniversalTime(),
            CanvasJson = r.Canvas is null ? null : JsonSerializer.Serialize(CanvasRules.Sanitize(r.Canvas), CanvasRules.Json),
        };
        db.Invitations.Add(inv);
        await db.SaveChangesAsync();
        inv.Template = template;
        return Ok(await DetailAsync(inv));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Update(Guid id, InvitationInput r)
    {
        var inv = await Find(id, withTemplate: true);
        if (inv is null) return NotFound();
        var title = (r.Title ?? "").Trim();
        if (title.Length is < 2 or > 100) return Bad("Ponle un nombre a tu invitación (2 a 100 caracteres).");
        if (r.Canvas is not null || r.TemplateId != inv.TemplateId)
        {
            var template = await TemplateFor(r);
            if (template is null) return Bad("Elige una plantilla de invitación válida.");
            inv.TemplateId = template.Id; inv.Template = template;
        }
        if (r.Canvas is not null) inv.CanvasJson = JsonSerializer.Serialize(CanvasRules.Sanitize(r.Canvas), CanvasRules.Json);
        if (!string.IsNullOrWhiteSpace(r.Slug))
        {
            var slug = SlugRules.Normalize(r.Slug);
            if (slug != inv.Slug)
            {
                if (SlugRules.Validate(slug) is { } reason) return Bad(reason);
                if (await db.Invitations.IgnoreQueryFilters().AnyAsync(i => i.Slug == slug && i.Id != id)) return Bad("Ese enlace ya está en uso.");
                inv.Slug = slug;
            }
        }
        inv.Title = title;
        inv.DataJson = JsonSerializer.Serialize(CleanData(r.Data));
        inv.EventDate = r.EventDate?.ToUniversalTime();
        inv.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(await DetailAsync(inv));
    }

    /// <summary>Guarda las secciones de la página del evento (sin tocar el diseño ni los datos).</summary>
    [HttpPut("{id:guid}/sections")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> SaveSections(Guid id, InvitationSections r)
    {
        var inv = await Find(id, withTemplate: false);
        if (inv is null) return NotFound();
        var clean = SectionRules.Sanitize(r);
        // Ya pagada con un plan menor: el diseño premium pide subir a Premium (antes de pagar se puede probar libremente).
        if (InvitationPlans.IsPremiumCover(clean.Cover?.Type) && InvitationPlans.IsActive(inv, DateTime.UtcNow) && !InvitationPlans.AllowsPremium(inv.Plan)
            && !InvitationPlans.IsPremiumCover(SectionRules.Parse(inv.SectionsJson)?.Cover?.Type))
            return Bad("Ese diseño es premium. Mejora tu invitación al plan Premium para usarlo.");
        inv.SectionsJson = SectionRules.Serialize(clean);
        inv.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(clean);
    }

    /// <summary>Publica o pausa el enlace. Publicar exige un plan pagado y vigente; pausar siempre se puede.</summary>
    [HttpPost("{id:guid}/status")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> SetStatus(Guid id, [FromBody] StatusRequestDto r)
    {
        var inv = await Find(id);
        if (inv is null) return NotFound();
        if (r.Status is not (InvitationStatus.Draft or InvitationStatus.Published or InvitationStatus.Closed)) return Bad("Estado no válido.");
        if (r.Status == InvitationStatus.Published && !InvitationPlans.IsActive(inv, DateTime.UtcNow))
            return Bad(inv.PaidAt is null ? "Para publicar tu invitación elige un plan y paga." : "El plan de esta invitación venció. Renuévalo para publicarla de nuevo.");
        if (r.Status == InvitationStatus.Published && PublishRules.Message(inv, "publicar") is { } incomplete)
            return Bad(incomplete);
        inv.Status = r.Status; inv.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(new { status = inv.Status.ToString() });
    }

    /// <summary>Borrado lógico: la invitación se oculta, nunca se elimina de la base.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var inv = await Find(id);
        if (inv is null) return NotFound();
        inv.IsDeleted = true; inv.Status = InvitationStatus.Closed; inv.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Vista previa con un invitado de ejemplo.</summary>
    [HttpGet("{id:guid}/preview")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Preview(Guid id)
    {
        var inv = await Find(id, withTemplate: true);
        if (inv?.Template is null) return NotFound();
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(inv.DataJson) ?? [];
        data["invitado"] = "Familia Pérez";
        if (CanvasOf(inv) is { } doc) return Ok(new { html = CanvasRules.Render(WithGuest(doc, "Familia Pérez"), ApiBase, watermark: false) });
        return Ok(new { html = TemplateRenderer.Render(inv.Template.Html, inv.Template.Css, data, ApiBase) });
    }

    /// <summary>Vista previa en vivo de datos aún sin guardar; lo que falta se rellena con datos de ejemplo.</summary>
    [HttpPost("preview")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> PreviewDraft(InvitationPreviewRequest r)
    {
        if (r.Canvas is not null) return Ok(new { html = CanvasRules.Render(WithGuest(CanvasRules.Sanitize(r.Canvas), "Familia Pérez"), ApiBase, watermark: false) });
        var t = await db.Templates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.TemplateId && x.IsActive);
        if (t is null) return NotFound(new { errors = new[] { "Plantilla no disponible." } });
        var data = new Dictionary<string, string>(CardFields.Sample);
        foreach (var (k, v) in r.Data ?? []) if (!string.IsNullOrWhiteSpace(v)) data[k] = v;
        data["invitado"] = "Familia Pérez";
        return Ok(new { html = TemplateRenderer.Render(t.Html, t.Css, data, ApiBase) });
    }

    // ---------- Panel e invitados ----------

    /// <summary>Todo lo que muestra el panel en una sola llamada (la pantalla la consulta cada pocos segundos).</summary>
    [HttpGet("{id:guid}/panel")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Panel(Guid id)
    {
        var inv = await Find(id, withGuests: true);
        if (inv is null) return NotFound();
        var g = inv.Guests.OrderBy(x => x.Name).ToList();
        var confirmed = g.Where(x => x.Status == GuestStatus.Confirmed).ToList();
        // Días de calendario en hora de México: una boda el 20 a las 18:00 se guarda como 21 a las 00:00 UTC y antes contaba un día de más.
        var daysLeft = inv.EventDate is { } d ? (int?)Math.Max(0, (int)Math.Round((MxDate(d) - MxDate(DateTime.UtcNow)).TotalDays)) : null;
        var tables = SeatingRules.TableNames(SeatingRules.Parse(inv.SeatingJson));
        return Ok(new
        {
            inv.Id, inv.Title, inv.Slug, Status = inv.Status.ToString(), inv.EventDate, DaysLeft = daysLeft,
            Plan = inv.Plan.ToString(), inv.ExpiresAt, PlanLocked = InvitationPlans.IsActive(inv, DateTime.UtcNow), Paid = inv.PaidAt != null,
            GuestLimit = InvitationPlans.GuestLimit(InvitationPlans.IsActive(inv, DateTime.UtcNow) ? inv.Plan : CardPlan.Pro),
            Totals = new
            {
                Guests = g.Count,
                PassesInvited = g.Sum(x => x.MaxPasses),
                ConfirmedGuests = confirmed.Count,
                ConfirmedPasses = confirmed.Sum(x => x.ConfirmedPasses),
                Declined = g.Count(x => x.Status == GuestStatus.Declined),
                Pending = g.Count(x => x.Status == GuestStatus.Pending),
                Sent = g.Count(x => x.SentAt != null),
                Opened = g.Count(x => x.OpenedAt != null),
            },
            Guests = g.Select(x => new
            {
                x.Id, x.Name, x.Phone, x.MaxPasses, x.Token, Status = x.Status.ToString(), x.ConfirmedPasses, x.Message,
                x.SentAt, x.OpenedAt, x.RespondedAt,
                Table = tables.GetValueOrDefault(x.Id.ToString()),
            }),
            Activity = g.Where(x => x.RespondedAt != null).OrderByDescending(x => x.RespondedAt).Take(8)
                .Select(x => new { x.Id, x.Name, Status = x.Status.ToString(), x.ConfirmedPasses, x.Message, At = x.RespondedAt }),
        });
    }

    [HttpPost("{id:guid}/guests")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> AddGuests(Guid id, AddGuestsRequest r)
    {
        var inv = await Find(id);
        if (inv is null) return NotFound();
        var list = (r.Guests ?? []).Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
        if (list.Count == 0) return Bad("Agrega al menos un invitado con nombre.");
        if (list.Count > MaxPerRequest) return Bad($"Máximo {MaxPerRequest} invitados por vez.");
        var current = await db.Guests.CountAsync(x => x.InvitationId == id);
        // Con plan vigente manda el límite de ese plan; antes de pagar se admite el tope más alto para poder armar la lista y elegir plan después.
        var limit = Math.Min(MaxGuests, InvitationPlans.GuestLimit(InvitationPlans.IsActive(inv, DateTime.UtcNow) ? inv.Plan : CardPlan.Pro));
        if (current + list.Count > limit)
            return Bad(InvitationPlans.IsActive(inv, DateTime.UtcNow) && inv.Plan < CardPlan.Pro
                ? $"Tu plan {inv.Plan} admite hasta {limit} invitados. Mejora tu plan para agregar más."
                : $"Una invitación admite hasta {limit} invitados.");

        var added = new List<Guest>();
        foreach (var x in list)
        {
            var phone = NormalizePhone(x.Phone);
            if (phone is null) return Bad($"El teléfono de «{x.Name!.Trim()}» no es válido. Usa 10 dígitos o con lada de país.");
            added.Add(new Guest
            {
                InvitationId = id, Name = Truncate(x.Name!.Trim(), 120), Phone = phone,
                MaxPasses = Math.Clamp(x.Passes, 1, Guest.MaxPassesLimit), Token = NewToken(),
            });
        }
        db.Guests.AddRange(added);
        await db.SaveChangesAsync();
        return Ok(new { added = added.Count });
    }

    [HttpPut("{id:guid}/guests/{guestId:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> UpdateGuest(Guid id, Guid guestId, GuestInput r)
    {
        var guest = await FindGuest(id, guestId);
        if (guest is null) return NotFound();
        if (string.IsNullOrWhiteSpace(r.Name)) return Bad("El invitado necesita un nombre.");
        var phone = NormalizePhone(r.Phone);
        if (phone is null) return Bad("El teléfono no es válido. Usa 10 dígitos o con lada de país.");
        guest.Name = Truncate(r.Name.Trim(), 120);
        guest.Phone = phone;
        guest.MaxPasses = Math.Clamp(r.Passes, 1, Guest.MaxPassesLimit);
        if (guest.Status == GuestStatus.Confirmed && guest.ConfirmedPasses > guest.MaxPasses) guest.ConfirmedPasses = guest.MaxPasses;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id:guid}/guests/{guestId:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> DeleteGuest(Guid id, Guid guestId)
    {
        var guest = await FindGuest(id, guestId);
        if (guest is null) return NotFound();
        db.Guests.Remove(guest);
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Marca que ya se le mandó la invitación por WhatsApp.</summary>
    [HttpPost("{id:guid}/guests/{guestId:guid}/sent")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> MarkSent(Guid id, Guid guestId)
    {
        var guest = await FindGuest(id, guestId);
        if (guest is null) return NotFound();
        guest.SentAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Plano de mesas ----------

    /// <summary>Con plan vigente manda el plan pagado; antes de pagar se permite armarlo, igual que la lista de invitados.</summary>
    private static bool SeatingAllowed(Invitation inv) =>
        InvitationPlans.AllowsSeating(InvitationPlans.IsActive(inv, DateTime.UtcNow) ? inv.Plan : CardPlan.Pro);

    [HttpGet("{id:guid}/seating")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> GetSeating(Guid id)
    {
        var inv = await Find(id);
        if (inv is null) return NotFound();
        var plan = SeatingRules.Parse(inv.SeatingJson);
        return Ok(new { Allowed = SeatingAllowed(inv), plan.Tables, plan.Assign });
    }

    [HttpPut("{id:guid}/seating")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> SaveSeating(Guid id, SeatingPlan r)
    {
        var inv = await Find(id);
        if (inv is null) return NotFound();
        if (!SeatingAllowed(inv)) return Bad("El plano de mesas es parte del plan Pro. Mejora tu plan para usarlo.");
        var guestIds = (await db.Guests.Where(g => g.InvitationId == id).Select(g => g.Id).ToListAsync()).ToHashSet();
        var clean = SeatingRules.Sanitize(r, guestIds);
        inv.SeatingJson = SeatingRules.Serialize(clean);
        await db.SaveChangesAsync();
        return Ok(new { Allowed = true, clean.Tables, clean.Assign });
    }

    // ---------- Lista de regalos ----------

    /// <summary>Lo que apartaron y aportaron los invitados, renglón por renglón, más los avisos por revisar.</summary>
    [HttpGet("{id:guid}/gifts")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Gifts(Guid id)
    {
        var inv = await Find(id);
        if (inv is null) return NotFound();
        var items = SectionRules.RegistryItems(SectionRules.Parse(inv.SectionsJson));
        var names = await db.Guests.AsNoTracking().Where(g => g.InvitationId == id).ToDictionaryAsync(g => g.Id, g => g.Name);
        var claims = await db.GiftClaims.AsNoTracking().Where(c => c.InvitationId == id).OrderByDescending(c => c.CreatedAt).ToListAsync();
        var byItem = items.ToDictionary(i => i.Id);
        object Row(GiftClaim c) => new
        {
            c.Id, c.ItemId, ItemName = byItem.TryGetValue(c.ItemId, out var it) ? it.Name : null, Kind = c.Kind.ToString(),
            Guest = names.GetValueOrDefault(c.GuestId) ?? "Invitado", c.AmountCents, c.Note, c.Received, c.CreatedAt,
        };
        var contributions = claims.Where(c => c.Kind == GiftClaimKind.Contribution).ToList();
        return Ok(new
        {
            Items = items.Select(i => new
            {
                i.Id, i.Name, i.IsFund, i.AmountCents,
                ReservedBy = claims.Where(c => c.ItemId == i.Id && c.Kind == GiftClaimKind.Reserve).Select(Row).FirstOrDefault(),
                RaisedCents = contributions.Where(c => c.ItemId == i.Id && c.Received).Sum(c => c.AmountCents ?? 0),
                PendingCents = contributions.Where(c => c.ItemId == i.Id && !c.Received).Sum(c => c.AmountCents ?? 0),
            }),
            Contributions = contributions.Select(Row),
            Totals = new
            {
                Gifts = items.Count(i => !i.IsFund),
                Reserved = items.Count(i => !i.IsFund && claims.Any(c => c.ItemId == i.Id && c.Kind == GiftClaimKind.Reserve)),
                ReceivedCents = contributions.Where(c => c.Received).Sum(c => c.AmountCents ?? 0),
                ToReview = contributions.Count(c => !c.Received),
            },
        });
    }

    /// <summary>Los anfitriones confirman (o desmarcan) que el dinero de una aportación ya llegó a su cuenta.</summary>
    [HttpPost("{id:guid}/gifts/{claimId:guid}/received")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> GiftReceived(Guid id, Guid claimId, GiftReceivedRequest r)
    {
        if (await Find(id) is null) return NotFound();
        var c = await db.GiftClaims.FirstOrDefaultAsync(x => x.Id == claimId && x.InvitationId == id && x.Kind == GiftClaimKind.Contribution);
        if (c is null) return NotFound();
        c.Received = r.Received;
        c.ReceivedAt = r.Received ? DateTime.UtcNow : null;
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Quita un apartado (el regalo vuelve a estar libre) o un aviso de aportación que no llegó.</summary>
    [HttpDelete("{id:guid}/gifts/{claimId:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> DeleteGiftClaim(Guid id, Guid claimId)
    {
        if (await Find(id) is null) return NotFound();
        var c = await db.GiftClaims.FirstOrDefaultAsync(x => x.Id == claimId && x.InvitationId == id);
        if (c is null) return NotFound();
        db.GiftClaims.Remove(c);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Utilidades ----------

    private async Task<Invitation?> Find(Guid id, bool withTemplate = false, bool withGuests = false)
    {
        var uid = UserId;
        IQueryable<Invitation> q = db.Invitations;
        if (withTemplate) q = q.Include(i => i.Template);
        if (withGuests) q = q.Include(i => i.Guests);
        return await q.FirstOrDefaultAsync(i => i.Id == id && i.UserId == uid);
    }

    private async Task<Guest?> FindGuest(Guid id, Guid guestId)
    {
        var uid = UserId;
        return await db.Guests.FirstOrDefaultAsync(g => g.Id == guestId && g.InvitationId == id
            && db.Invitations.Any(i => i.Id == id && i.UserId == uid));
    }

    private Task<Template?> InvitationTemplate(Guid id) =>
        db.Templates.FirstOrDefaultAsync(t => t.Id == id && t.IsActive && t.Product == Products.Invitations);

    private async Task<string> UniqueSlug(string baseSlug)
    {
        var slug = string.IsNullOrEmpty(baseSlug) ? "evento" : baseSlug;
        if (slug.Length > 24) slug = slug[..24].TrimEnd('-');
        var candidate = slug;
        for (var i = 0; i < 6 && (SlugRules.Validate(candidate) is not null || await db.Invitations.IgnoreQueryFilters().AnyAsync(x => x.Slug == candidate)); i++)
            candidate = $"{slug}-{RandomNumberGenerator.GetInt32(100, 999)}";
        return candidate;
    }

    private static Dictionary<string, string> CleanData(Dictionary<string, string>? data) =>
        (data ?? []).Where(kv => CardFields.ByKey.ContainsKey(kv.Key) && kv.Key != "invitado" && !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key, kv => Truncate(CardFields.ByKey[kv.Key].Type == FieldType.Image ? kv.Value.Trim() : FieldSafety.StripTags(kv.Value), 1000))
            .Where(kv => kv.Value.Length > 0 && (CardFields.ByKey[kv.Key].Type != FieldType.Image || FieldSafety.IsImageRef(kv.Value)))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

    private static string Truncate(string s, int max) => s.Length > max ? s[..max] : s;

    /// <summary>Solo dígitos. 10 dígitos = México (antepone 52). Vacío es válido (se comparte el enlace a mano).</summary>
    public static string? NormalizePhone(string? raw)
    {
        var digits = new string((raw ?? "").Where(char.IsDigit).ToArray());
        if (digits.Length == 0) return "";
        if (digits.Length == 10) return "52" + digits;
        return digits.Length is >= 11 and <= 15 ? digits : null;
    }

    private static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Plantilla de la invitación: la interna del lienzo si viene un diseño libre, o la elegida del catálogo.</summary>
    private Task<Template?> TemplateFor(InvitationInput r) =>
        r.Canvas is not null ? db.Templates.FirstOrDefaultAsync(t => t.Code == CanvasTemplate.Code) : InvitationTemplate(r.TemplateId);

    public static CanvasDoc? CanvasOf(Invitation i) => i.CanvasJson is null ? null : JsonSerializer.Deserialize<CanvasDoc>(i.CanvasJson, CanvasRules.Json);

    /// <summary>
    /// En el lienzo, el texto «{{invitado}}» se cambia por el nombre de quien recibe la invitación.
    /// Con el enlace general (sin invitado) ese renglón no aparece: «Para Invitado especial» se leía como un campo sin llenar.
    /// </summary>
    public static CanvasDoc WithGuest(CanvasDoc d, string? guest) =>
        WithoutSampleGallery(d with { Els = d.Els.Select(e => e.Text is { } t && t.Contains("{{invitado}}")
            ? string.IsNullOrWhiteSpace(guest) ? e with { Text = t.Replace("{{invitado}}", ""), Hidden = true } : e with { Text = t.Replace("{{invitado}}", guest) }
            : e).ToList() });

    /// <summary>
    /// Las fotos de ejemplo de la galería (de /gfx/invitacion/, parejas de banco de imágenes) no llegan a los invitados:
    /// se veían desconocidos en la boda de alguien. La foto principal (la más grande) se queda para no romper la portada;
    /// esa la pide la lista «Lo que te falta» del editor. Si el espacio que dejan queda vacío, lo de abajo sube.
    /// </summary>
    public static CanvasDoc WithoutSampleGallery(CanvasDoc d)
    {
        static bool Sample(CanvasEl e) => e.Type == "image" && !e.Hidden && e.Src is { } s && s.StartsWith("/gfx/invitacion/") && !s.EndsWith(".svg");
        var samples = d.Els.Where(Sample).ToList();
        if (samples.Count < 2) return d;
        var hero = samples.MaxBy(e => e.W * e.H)!;
        var drop = samples.Where(e => e != hero).Select(e => e.Id).ToHashSet();
        var els = d.Els.Select(e => drop.Contains(e.Id) ? e with { Hidden = true } : e).ToList();
        if (d.Pages is { Count: > 0 }) return d with { Els = els };
        var gone = els.Where(e => drop.Contains(e.Id)).ToList();
        double y0 = gone.Min(e => e.Y), y1 = gone.Max(e => e.Y + e.H);
        // Solo se cierra el hueco si nada visible lo cruza (p. ej. un fondo o una tarjeta detrás).
        if (els.Any(e => !e.Hidden && e.Y < y1 && e.Y + e.H > y0)) return d with { Els = els };
        var dy = y1 - y0;
        return d with { Height = Math.Max(1, d.Height - dy), Els = els.Select(e => !e.Hidden && e.Y >= y1 ? e with { Y = e.Y - dy } : e).ToList() };
    }

    /// <summary>Detalle con los extras que tiene (pagados, heredados o incluidos en su plan).</summary>
    private async Task<object> DetailAsync(Invitation i) => Detail(i, await ExtraAccess.OfAsync(db, i));

    private static object Detail(Invitation i, IEnumerable<string> extras) => new
    {
        Extras = extras.OrderBy(x => x).ToArray(),
        i.Id, i.Title, i.Slug, Status = i.Status.ToString(), i.EventDate, i.TemplateId,
        Plan = i.Plan.ToString(), i.PaidAt, i.ExpiresAt, PlanLocked = InvitationPlans.IsActive(i, DateTime.UtcNow),
        GuestLimit = InvitationPlans.GuestLimit(InvitationPlans.IsActive(i, DateTime.UtcNow) ? i.Plan : CardPlan.Pro),
        TemplateName = i.Template?.Name, TemplateFields = i.Template?.FieldKeys.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [],
        Data = JsonSerializer.Deserialize<Dictionary<string, string>>(i.DataJson) ?? [],
        Canvas = CanvasOf(i),
        Sections = SectionRules.Parse(i.SectionsJson),
    };

    private BadRequestObjectResult Bad(string msg) => BadRequest(new { errors = new[] { msg } });
}

public record StatusRequestDto(InvitationStatus Status);
