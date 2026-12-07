using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Domain.Security;
using TarjetasPro.Infrastructure;

namespace TarjetasPro.Api.Controllers;

public record TestimonialRequest(string? Quote, string? Name, string? Business, string? City, string? PhotoUrl, int Rating, bool Consent);
public record TestimonialReviewRequest(TestimonialStatus Status, int? SortOrder);

/// <summary>Opiniones de clientes: el cliente deja la suya en /opinion, el Admin la aprueba y aparece en la portada.</summary>
[ApiController]
[Route("api/testimonials")]
public class TestimonialsController(AppDbContext db) : ControllerBase
{
    /// <summary>Las aprobadas, para la portada (sin datos de la cuenta).</summary>
    [HttpGet]
    [AllowAnonymous]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Approved() =>
        Ok(await db.Testimonials.AsNoTracking()
            .Where(t => t.Status == TestimonialStatus.Approved)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.ReviewedAt)
            .Select(t => new { t.Id, t.Quote, t.Name, t.Business, t.City, t.PhotoUrl })
            .ToListAsync());

    /// <summary>La opinión de quien entra (o 204 si aún no deja una), con su nombre para precargar el formulario.</summary>
    [HttpGet("mine")]
    [Authorize]
    public async Task<IActionResult> Mine()
    {
        if (UserId() is not { } uid) return Unauthorized();
        var t = await db.Testimonials.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == uid);
        if (t is not null) return Ok(Shape(t));
        var name = await db.Users.AsNoTracking().Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync();
        return Ok(new { id = (Guid?)null, quote = "", name = name ?? "", business = "", city = "", photoUrl = "", rating = 5, consent = false, status = (string?)null });
    }

    /// <summary>Crea o actualiza la opinión. Cualquier cambio la regresa a revisión.</summary>
    [HttpPut("mine")]
    [Authorize]
    public async Task<IActionResult> SaveMine(TestimonialRequest r)
    {
        if (UserId() is not { } uid) return Unauthorized();
        var quote = Clean(r.Quote, Testimonial.QuoteMax);
        var name = Clean(r.Name, Testimonial.NameMax);
        var business = Clean(r.Business, Testimonial.BusinessMax);
        var city = Clean(r.City, Testimonial.CityMax);
        var photo = (r.PhotoUrl ?? "").Trim();
        var errors = new List<string>();
        if (quote.Length < 20) errors.Add("Cuéntanos un poco más: al menos 20 caracteres.");
        if (name.Length < 2) errors.Add("Escribe tu nombre.");
        if (business.Length < 2) errors.Add("Escribe el nombre de tu negocio.");
        if (city.Length < 2) errors.Add("Escribe tu ciudad.");
        if (r.Rating is < 1 or > 5) errors.Add("Elige de 1 a 5 estrellas.");
        if (!r.Consent) errors.Add("Necesitamos tu permiso para publicarla.");
        if (photo.Length > 0 && (!photo.StartsWith("/uploads/", StringComparison.Ordinal) || photo.Contains("..") || photo.Length > 300)) errors.Add("La foto no es válida.");
        if (errors.Count > 0) return BadRequest(new { errors });

        var t = await db.Testimonials.FirstOrDefaultAsync(x => x.UserId == uid);
        if (t is null) { t = new Testimonial { UserId = uid }; db.Testimonials.Add(t); }
        t.Quote = quote; t.Name = name; t.Business = business; t.City = city; t.PhotoUrl = photo; t.Rating = r.Rating;
        t.ConsentAt = DateTime.UtcNow;
        t.Status = TestimonialStatus.Pending;
        t.ReviewedAt = null;
        t.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(Shape(t));
    }

    /// <summary>Retira su opinión (deja de mostrarse y se borra).</summary>
    [HttpDelete("mine")]
    [Authorize]
    public async Task<IActionResult> DeleteMine()
    {
        if (UserId() is not { } uid) return Unauthorized();
        await db.Testimonials.Where(x => x.UserId == uid).ExecuteDeleteAsync();
        return NoContent();
    }

    // --- Admin ---

    [HttpGet("/api/admin/testimonials")]
    [Authorize(Policy = Permissions.CardsManageAll)]
    public async Task<IActionResult> All()
    {
        var rows = await (from t in db.Testimonials.AsNoTracking()
                          join u in db.Users.AsNoTracking() on t.UserId equals u.Id
                          orderby t.Status, t.SortOrder, t.CreatedAt descending
                          select new { t, u.Email }).ToListAsync();
        return Ok(rows.Select(x => new
        {
            x.t.Id, x.t.Quote, x.t.Name, x.t.Business, x.t.City, x.t.PhotoUrl, x.t.Rating, x.t.ConsentAt,
            Status = x.t.Status.ToString(), x.t.SortOrder, x.t.CreatedAt, x.t.UpdatedAt, x.t.ReviewedAt, x.Email,
        }));
    }

    [HttpPut("/api/admin/testimonials/{id:guid}")]
    [Authorize(Policy = Permissions.CardsManageAll)]
    public async Task<IActionResult> Review(Guid id, TestimonialReviewRequest r)
    {
        if (!Enum.IsDefined(r.Status)) return BadRequest(new { errors = new[] { "Estado no válido." } });
        var t = await db.Testimonials.FirstOrDefaultAsync(x => x.Id == id);
        if (t is null) return NotFound();
        if (r.Status == TestimonialStatus.Approved && t.ConsentAt == default)
            return BadRequest(new { errors = new[] { "No hay permiso del cliente para publicarla." } });
        if (t.Status != r.Status) { t.Status = r.Status; t.ReviewedAt = DateTime.UtcNow; }
        if (r.SortOrder is { } o) t.SortOrder = Math.Clamp(o, 0, 999);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("/api/admin/testimonials/{id:guid}")]
    [Authorize(Policy = Permissions.CardsManageAll)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await db.Testimonials.Where(x => x.Id == id).ExecuteDeleteAsync();
        return NoContent();
    }

    private Guid? UserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : null;

    private static string Clean(string? s, int max)
    {
        var v = string.Join(' ', (s ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return v.Length > max ? v[..max] : v;
    }

    private static object Shape(Testimonial t) => new
    {
        id = (Guid?)t.Id, t.Quote, t.Name, t.Business, t.City, t.PhotoUrl, t.Rating,
        consent = t.ConsentAt != default, status = t.Status.ToString(),
    };
}
