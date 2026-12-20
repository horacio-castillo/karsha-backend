using TarjetasPro.Infrastructure.Auth;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Cards;
using TarjetasPro.Application.Canvas;
using TarjetasPro.Application.Templates;
using TarjetasPro.Domain.Cards;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Domain.Security;
using Microsoft.Extensions.Options;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Api.Controllers;

public record StatusRequest(CardStatus Status);

[ApiController]
[Route("api/cards")]
[Authorize]
public class CardsController(AppDbContext db, IConfiguration config, IOptions<PaymentOptions> payments, IWebHostEnvironment env, TarjetasPro.Infrastructure.Auth.NotificationService notify) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue("sub")!);
    private bool CanManageAll => User.HasClaim(Permissions.ClaimType, Permissions.CardsManageAll);
    private string AssetBase => $"{Request.Scheme}://{Request.Host}";
    private int MaxCards => config.GetValue("Cards:MaxDraftsPerUser", 10);

    /// <summary>Productos que un cliente puede contratar hoy con el editor de tarjetas (los apagados no aparecen).</summary>
    [AllowAnonymous]
    [HttpGet("products")]
    public async Task<IActionResult> SellableProducts() =>
        Ok(await db.ProductSettings.AsNoTracking()
            .Where(p => p.IsActive && (p.Key == Products.Cards || p.Key == Products.Menu || p.Key == Products.Catalog)).OrderBy(p => p.SortOrder)
            .Select(p => new { p.Key, p.Name, p.Description, p.ComingSoon }).ToListAsync());

    [AllowAnonymous]
    [HttpGet("config")]
    public async Task<IActionResult> Config(string? product)
    {
        var wanted = (product ?? "").Trim().ToLowerInvariant();
        var prod = Products.IsCardLike(wanted) || wanted == Products.Invitations ? wanted : Products.Cards;
        var now = DateTime.UtcNow;
        var promos = (await db.PlanPromotions.AsNoTracking().Where(x => x.Product == prod).ToListAsync()).Where(p => p.AppliesAt(now)).ToDictionary(p => p.Plan);
        var settings = (await db.PlanSettings.AsNoTracking()
            .Where(p => p.Product == prod && p.Plan != null && p.IsActive)
            .OrderBy(p => p.SortOrder).ToListAsync());
        // Precio de un mes si el Admin activó el pago mensual para este producto.
        var sale = await db.ProductSettings.AsNoTracking().FirstOrDefaultAsync(p => p.Key == prod);
        int? Monthly(PlanSetting ps) => sale?.MonthlyCents(ps.PriceCents, ps.Months);
        PlanInfo Plan(PlanSetting ps)
        {
            var plan = ps.Plan!.Value;
            if (!promos.TryGetValue(plan, out var promo))
                return new(plan.ToString(), ps.Name, ps.PriceCents, ps.FeatureList(), ps.PriceCents, null, null, ps.Tagline, ps.IsHighlighted, ps.Months, Monthly(ps));
            return new(plan.ToString(), ps.Name, promo.Apply(ps.PriceCents), ps.FeatureList(), ps.PriceCents,
                string.IsNullOrWhiteSpace(promo.Label) ? "Promoción" : promo.Label, promo.EndsAt, ps.Tagline, ps.IsHighlighted, ps.Months, Monthly(ps));
        }

        return Ok(new CardsConfig(MaxCards, payments.Value.Provider, payments.Value.Currency, settings.Select(s => s.Months).DefaultIfEmpty(payments.Value.Months).Max(),
        settings.Select(Plan).ToArray(), ThemeRules.Fonts.Select(f => new FontInfo(f.Key, f.Value)).ToArray(),
            ThemeRules.Decors.Keys.ToArray(), ThemeRules.ButtonStyles, ThemeRules.PhotoStyles, ThemeRules.ButtonLayouts, ThemeRules.GalleryLayouts));
    }

    [HttpGet]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> List()
    {
        var uid = UserId;
        var rows = await db.Cards.AsNoTracking()
            .Where(c => c.UserId == uid)
            .OrderByDescending(c => c.UpdatedAt)
            .Select(c => new { S = new CardSummary(c.Id, c.Title, c.Slug, c.TemplateId, c.Template!.Name,
                c.Status.ToString(), c.UpdatedAt, db.CardVisits.Count(v => v.CardId == c.Id), c.ExpiresAt, c.Plan.ToString(), c.Product), c.DataJson, c.CanvasJson })
            .ToListAsync();
        return Ok(rows.Select(r => r.S with { Thumb = ThumbOf(r.DataJson, r.CanvasJson), Tv = IsTvCanvas(r.CanvasJson), Canvas = !string.IsNullOrWhiteSpace(r.CanvasJson) }));
    }

    /// <summary>El lienzo es de pantalla de TV (1280×720). Solo esos se pueden transmitir a la tele.</summary>
    private static bool IsTvCanvas(string? canvasJson)
    {
        if (string.IsNullOrWhiteSpace(canvasJson)) return false;
        try
        {
            using var cv = System.Text.Json.JsonDocument.Parse(canvasJson);
            return cv.RootElement.TryGetProperty("width", out var w) && w.TryGetDouble(out var px) && px >= CanvasRules.TvWidth;
        }
        catch (System.Text.Json.JsonException) { return false; }
    }

    /// <summary>La foto de la tarjeta para la miniatura de «Mis tarjetas»: la foto o el logo; en el lienzo, la foto redonda o la primera imagen.</summary>
    private static string? ThumbOf(string? dataJson, string? canvasJson)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(canvasJson))
            {
                using var cv = System.Text.Json.JsonDocument.Parse(canvasJson);
                if (cv.RootElement.TryGetProperty("els", out var els) && els.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    string? first = null;
                    foreach (var e in els.EnumerateArray())
                    {
                        if (!e.TryGetProperty("type", out var t) || t.GetString() != "image") continue;
                        if (!e.TryGetProperty("src", out var src) || src.GetString() is not { Length: > 0 } u) continue;
                        if (e.TryGetProperty("hidden", out var h) && h.ValueKind == System.Text.Json.JsonValueKind.True) continue;
                        if (e.TryGetProperty("shape", out var sh) && sh.GetString() == "circle") return u;
                        first ??= u;
                    }
                    if (first is not null) return first;
                }
            }
            if (!string.IsNullOrWhiteSpace(dataJson))
            {
                using var d = System.Text.Json.JsonDocument.Parse(dataJson);
                foreach (var k in new[] { "foto", "logo" })
                    if (d.RootElement.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String && v.GetString() is { Length: > 0 } u) return u;
            }
        }
        catch (System.Text.Json.JsonException) { }
        return null;
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Get(Guid id)
    {
        var card = await Find(id);
        return card is null ? NotFound() : Ok(ToDetail(card));
    }

    [HttpGet("slug-check")]
    [Authorize(Policy = Permissions.CardsCreate)]
    public async Task<IActionResult> SlugCheckEndpoint(string slug, Guid? excludeId)
    {
        var normalized = SlugRules.Normalize(slug);
        if (SlugRules.Validate(normalized) is { } reason) return Ok(new SlugCheck(false, normalized, reason));
        var taken = await db.Cards.IgnoreQueryFilters().AnyAsync(c => c.Slug == normalized && c.Id != excludeId);
        return Ok(new SlugCheck(!taken, normalized, taken ? "Ese enlace ya está en uso." : null));
    }

    /// <summary>Vista previa (con marca de agua) de datos aún sin guardar.</summary>
    [HttpPost("preview")]
    [Authorize(Policy = Permissions.CardsCreate)]
    public async Task<IActionResult> Preview(CardPreviewRequest r)
    {
        if (r.Canvas is not null)
            return Ok(new { html = CanvasRules.Render(r.Canvas, AssetBase, watermark: true) });
        var t = await db.Templates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == r.TemplateId && x.IsActive);
        if (t is null) return NotFound(new { errors = new[] { "Plantilla no disponible." } });
        var plan = Enum.TryParse<CardPlan>(r.Plan, true, out var pl) ? pl : CardPlan.Sencilla;
        var extras = BuildExtras(plan, t, r.Theme, r.Gallery, r.VideoUrl, null);
        extras = extras! with { Art = ArtCatalog.Compose(env, ProfessionThemes.ArtCode(t.Code, extras.Theme), extras.Theme, AssetBase), Embed = true };
        var (html, css) = ProfessionThemes.Compose(t, extras.Theme);
        return Ok(new { html = TemplateRenderer.Render(html, css, r.Data, AssetBase, watermark: true, extras) });
    }

    [HttpPost]
    [Authorize(Policy = Permissions.CardsCreate)]
    public async Task<IActionResult> Create(CardRequest r, [FromQuery] Guid? para = null)
    {
        var uid = UserId;
        // «Crear para un cliente»: el Admin arma la tarjeta en el mismo recorrido del cliente y queda a nombre de él.
        if (para is { } owner && owner != uid)
        {
            if (!CanManageAll) return Forbid();
            if (!await db.Users.AnyAsync(u => u.Id == owner)) return BadRequest(new { errors = new[] { "Cliente no encontrado." } });
            uid = owner;
        }
        if (!CanManageAll && await db.Cards.CountAsync(c => c.UserId == uid && c.Status == CardStatus.Draft) >= MaxCards)
            return BadRequest(new { errors = new[] { $"Tienes {MaxCards} borradores sin pagar. Publica o elimina alguno para crear otra tarjeta." } });

        var card = new Card { UserId = uid };
        if (await Apply(card, r) is { } error) return error;
        db.Cards.Add(card);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = card.Id }, ToDetail(card));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Update(Guid id, CardRequest r)
    {
        var card = await Find(id);
        if (card is null) return NotFound();
        if (await Apply(card, r) is { } error) return error;
        await db.SaveChangesAsync();
        return Ok(ToDetail(card));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var card = await Find(id);
        if (card is null) return NotFound();
        card.IsDeleted = true;
        card.DeletedAt = DateTime.UtcNow;
        card.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Estadísticas detalladas (plan Pro): visitas por día, clics por botón y totales de los últimos 30 días.</summary>
    [HttpGet("{id:guid}/stats")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Stats(Guid id)
    {
        var card = await Find(id);
        if (card is null) return NotFound();
        if (card.Plan < CardPlan.Pro)
            return StatusCode(403, new { errors = new[] { "Las estadísticas detalladas son del plan Pro." } });

        var from = DateTime.UtcNow.Date.AddDays(-29);
        var visits = await db.CardVisits.AsNoTracking().Where(v => v.CardId == id && v.VisitedAt >= from)
            .GroupBy(v => v.VisitedAt.Date).Select(g => new { Day = g.Key, N = g.Count() }).ToListAsync();
        var clicks = await db.CardClicks.AsNoTracking().Where(c => c.CardId == id && c.ClickedAt >= from)
            .Select(c => new { c.Kind, c.ClickedAt }).ToListAsync();

        var days = Enumerable.Range(0, 30).Select(i => from.AddDays(i)).Select(d => new
        {
            Day = d.ToString("yyyy-MM-dd"),
            Visits = visits.Where(v => v.Day == d).Sum(v => v.N),
            Clicks = clicks.Count(c => c.ClickedAt.Date == d),
        }).ToList();

        var prevFrom = from.AddDays(-30);
        var visitsPrev = await db.CardVisits.CountAsync(v => v.CardId == id && v.VisitedAt >= prevFrom && v.VisitedAt < from);
        var clicksPrev = await db.CardClicks.CountAsync(c => c.CardId == id && c.ClickedAt >= prevFrom && c.ClickedAt < from);

        return Ok(new
        {
            card.Title,
            card.Slug,
            Status = card.Status.ToString(),
            TotalVisits = await db.CardVisits.CountAsync(v => v.CardId == id),
            Visits30 = visits.Sum(v => v.N),
            Clicks30 = clicks.Count,
            VisitsPrev30 = visitsPrev,
            ClicksPrev30 = clicksPrev,
            ByKind = clicks.GroupBy(c => c.Kind).Select(g => new { Kind = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).ToList(),
            Days = days,
        });
    }

    /// <summary>El Admin puede publicar, suspender o regresar a borrador cualquier tarjeta.</summary>
    [HttpPut("{id:guid}/status")]
    [Authorize(Policy = Permissions.CardsManageAll)]
    public async Task<IActionResult> SetStatus(Guid id, StatusRequest request)
    {
        var status = request.Status;
        var card = await db.Cards.FirstOrDefaultAsync(c => c.Id == id);
        if (card is null) return NotFound();
        card.Status = status;
        if (status == CardStatus.Published)
        {
            card.PaidAt ??= DateTime.UtcNow;
            // Publicar a mano una tarjeta vencida es una cortesía del Admin: queda sin vencimiento.
            if (card.ExpiresAt <= DateTime.UtcNow) card.ExpiresAt = null;
        }
        card.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        if (status == CardStatus.Suspended) await notify.SuspendedAsync(card.UserId, $"tu tarjeta {card.Title}");
        return Ok(ToDetail(card));
    }

    private async Task<Card?> Find(Guid id)
    {
        var uid = UserId;
        return await db.Cards.FirstOrDefaultAsync(c => c.Id == id && (c.UserId == uid || CanManageAll));
    }

    private async Task<IActionResult?> Apply(Card card, CardRequest r)
    {
        // El lienzo (Pro Max) no usa una plantilla del catálogo: todas comparten una interna.
        var wantedPlan = !IsActive(card) && Enum.TryParse<CardPlan>(r.Plan, true, out var wp) && Enum.IsDefined(wp) ? wp : card.Plan;
        if (r.Canvas is not null && wantedPlan != CardPlan.ProMax)
            return BadRequest(new { errors = new[] { "El editor de lienzo es del plan Pro Max." } });
        var template = r.Canvas is not null
            ? await db.Templates.AsNoTracking().FirstOrDefaultAsync(t => t.Code == CanvasTemplate.Code)
            : await db.Templates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == r.TemplateId);
        if (template is null || (r.Canvas is null && !template.IsActive && template.Id != card.TemplateId))
            return BadRequest(new { errors = new[] { "Plantilla no disponible." } });

        // El lienzo comparte una plantilla interna: el producto (tarjeta o menú) lo indica el cliente.
        var product = r.Canvas is not null && Products.IsCardLike((r.Product ?? "").Trim().ToLowerInvariant())
            ? r.Product!.Trim().ToLowerInvariant() : template.Product;
        if (!Products.IsCardLike(product))
            return BadRequest(new { errors = new[] { "Esa plantilla es de otro producto." } });
        // Un producto apagado no admite tarjetas nuevas ni cambiar a él; las ya creadas siguen editándose.
        if (card.PaidAt is null && (db.Entry(card).State == EntityState.Detached || card.Product != product)
            && !await PlanCatalog.IsSellableAsync(db, product))
            return BadRequest(new { errors = new[] { "Este producto no está disponible por ahora." } });

        var slug = SlugRules.Normalize(r.Slug);
        if (SlugRules.Validate(slug) is { } reason) return BadRequest(new { errors = new[] { reason } });
        if (await db.Cards.IgnoreQueryFilters().AnyAsync(c => c.Slug == slug && c.Id != card.Id))
            return BadRequest(new { errors = new[] { "Ese enlace ya está en uso." } });

        // Solo se guardan los campos que la plantilla realmente usa.
        var allowed = Phones.WithLadas(template.FieldKeys.Split(',', StringSplitOptions.RemoveEmptyEntries)).ToHashSet();
        if (r.Data is not null && r.Data.TryGetValue("catalogo", out var rawCat) && rawCat?.Length > CatalogItems.MaxRawLength)
            return BadRequest(new { errors = new[] { "Tu catálogo es demasiado grande. Acorta las descripciones o quita productos." } });
        var data = (r.Data ?? [])
            .Where(kv => allowed.Contains(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key, kv => kv.Key == "catalogo" ? kv.Value.Trim() : kv.Value.Trim()[..Math.Min(kv.Value.Trim().Length, 1000)]);
        // Sin etiquetas HTML en los textos y fotos que sean una dirección de imagen de verdad.
        foreach (var key in data.Keys.ToList())
        {
            if (key == "catalogo" || !CardFields.ByKey.TryGetValue(key, out var field)) continue;
            if (field.Type == FieldType.Image)
            {
                if (!FieldSafety.IsImageRef(data[key])) return BadRequest(new { errors = new[] { $"«{field.Label}» no es una imagen válida. Sube una foto o usa un enlace que empiece con https://." } });
            }
            else if (field.Type is FieldType.Text or FieldType.TextArea or FieldType.List)
            {
                var clean = FieldSafety.StripTags(data[key]);
                if (clean.Length == 0) data.Remove(key); else data[key] = clean;
            }
        }

        if (data.TryGetValue("catalogo", out var cat))
        {
            // Se guarda siempre como JSON limpio (también convierte los catálogos del formato viejo de líneas).
            var items = CatalogItems.Parse(cat);
            var max = (!IsActive(card) && Enum.TryParse<CardPlan>(r.Plan, true, out var cp) && Enum.IsDefined(cp) ? cp : card.Plan) switch { CardPlan.Sencilla => 30, CardPlan.Media => 60, _ => 100 };
            if (product is Products.Catalog or Products.Menu && items.Count > max)
                return BadRequest(new { errors = new[] { $"Tu plan admite hasta {max} {(product == Products.Menu ? "platillos" : "productos")}." } });
            if (items.Count == 0) data.Remove("catalogo"); else data["catalogo"] = CatalogItems.Serialize(items);
        }

        card.Title = r.Title.Trim();
        card.TemplateId = template.Id;
        card.Product = product;
        card.Slug = slug;
        card.DataJson = JsonSerializer.Serialize(data);

        // El plan solo se elige mientras la tarjeta no esté vigente; después cambia únicamente pagando.
        if (!IsActive(card) && Enum.TryParse<CardPlan>(r.Plan, true, out var plan) && Enum.IsDefined(plan))
            card.Plan = plan;

        card.CanvasJson = card.Plan == CardPlan.ProMax && r.Canvas is not null
            ? JsonSerializer.Serialize(CanvasRules.Sanitize(r.Canvas), CanvasRules.Json)
            : card.Plan == CardPlan.ProMax ? card.CanvasJson : null;
        var theme = card.Plan >= CardPlan.Media ? ThemeRules.Sanitize(r.Theme, allowed, card.Plan >= CardPlan.Pro) : ThemeRules.HiddenOnly(r.Theme, allowed) ?? new CardTheme();
        card.ThemeJson = JsonSerializer.Serialize(theme);
        if (card.Plan >= CardPlan.Pro)
        {
            card.GalleryJson = JsonSerializer.Serialize(CleanGallery(r.Gallery));
            card.VideoUrl = CleanVideo(r.VideoUrl);
        }
        else
        {
            card.GalleryJson = "[]";
            card.VideoUrl = null;
        }
        card.UpdatedAt = DateTime.UtcNow;
        return null;
    }

    private static bool IsActive(Card c) =>
        c.Status == CardStatus.Published && (c.ExpiresAt is null || c.ExpiresAt > DateTime.UtcNow);

    private static string[] CleanGallery(string[]? g) =>
        (g ?? []).Select(u => u.Trim())
            .Where(u => u.Length is > 0 and <= 500 && (u.StartsWith("/uploads/", StringComparison.Ordinal) && !u.Contains("..")
                || u.StartsWith("https://", StringComparison.Ordinal)))
            .Distinct().Take(8).ToArray();

    private static string? CleanVideo(string? v) =>
        v is { Length: > 0 and <= 300 } && Uri.TryCreate(v.Trim(), UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
            ? u.AbsoluteUri : null;

    private static TemplateRenderer.Extras? BuildExtras(CardPlan plan, Template t, CardTheme? theme, string[]? gallery, string? video, TemplateRenderer.ArtPack? art)
    {
        var fields = t.FieldKeys.Split(',', StringSplitOptions.RemoveEmptyEntries);
        return new TemplateRenderer.Extras(
            plan >= CardPlan.Media ? ThemeRules.Sanitize(theme, fields, plan >= CardPlan.Pro) : ThemeRules.HiddenOnly(theme, fields),
            plan >= CardPlan.Pro ? CleanGallery(gallery) : null,
            plan >= CardPlan.Pro ? CleanVideo(video) : null,
            Art: art, Detail: plan >= CardPlan.Pro);
    }

    private static CardDetail ToDetail(Card c) =>
        new(c.Id, c.Title, c.Slug, c.TemplateId, c.Status.ToString(),
            JsonSerializer.Deserialize<Dictionary<string, string>>(c.DataJson) ?? [], c.Plan.ToString(),
            JsonSerializer.Deserialize<CardTheme>(c.ThemeJson) ?? new CardTheme(),
            JsonSerializer.Deserialize<string[]>(c.GalleryJson) ?? [], c.VideoUrl, IsActive(c), c.Product,
            c.CanvasJson is null ? null : JsonSerializer.Deserialize<CanvasDoc>(c.CanvasJson, CanvasRules.Json));
}
