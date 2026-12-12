using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Common;
using TarjetasPro.Application.Templates;
using TarjetasPro.Domain.Cards;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Domain.Security;
using TarjetasPro.Api.Security;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Auth;

namespace TarjetasPro.Api.Controllers;

[ApiController]
[Route("api/templates")]
[Authorize]
public class TemplatesController(AppDbContext db, IWebHostEnvironment env, TarjetasPro.Api.Storage.UploadStore store) : ControllerBase
{
    private bool IsAdmin => User.HasClaim(Permissions.ClaimType, Permissions.TemplatesManage);

    [HttpGet("categories")]
    public async Task<IActionResult> Categories() =>
        Ok(await db.TemplateCategories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Name).Select(c => c.Name).ToListAsync());

    [HttpGet("fields")]
    public IActionResult Fields() =>
        Ok(CardFields.All.Select(f => new { f.Key, f.Label, Type = f.Type.ToString() }));

    /// <summary>Ejemplo de cada profesión (negocio, frase y servicios): vista previa del editor y servicios sugeridos.</summary>
    [HttpGet("samples")]
    [AllowAnonymous]
    public IActionResult Samples() => Ok(ProfessionSamples.All.ToDictionary(kv => kv.Key, kv => kv.Value));

    /// <summary>Piezas de arte (arriba, abajo, mascota) de cada pack, para armar una plantilla propia.</summary>
    [HttpGet("art")]
    public IActionResult Art() => Ok(ArtCatalog.Packs(env, $"{Request.Scheme}://{Request.Host}").ToList());

    /// <summary>
    /// Galería de tarjetas: diseños (con su plantilla), paletas y giros con sus fotos de ejemplo y su botón.
    /// Un diseño se ve con cualquier paleta y giro: el editor los manda en el tema (palette, giro, scene).
    /// </summary>
    [HttpGet("designs")]
    public async Task<IActionResult> Designs()
    {
        var ids = await db.Templates.AsNoTracking().Where(t => t.Code.StartsWith(ProfessionThemes.DesignPrefix) && t.IsActive)
            .Select(t => new { t.Id, t.Code }).ToDictionaryAsync(t => t.Code, t => t.Id);
        static object Pal(ProfessionThemes.Palette p) =>
            new { p.Code, p.Name, p.Bg, p.Surface, p.Text, p.Primary, p.Accent, p.Head };
        Response.Headers.CacheControl = "private, max-age=300";
        return Ok(new
        {
            styles = ProfessionThemes.Styles,
            designs = ProfessionThemes.Designs.Where(d => ids.ContainsKey(d.Code))
                .Select(d => new { id = ids[d.Code], d.Code, d.Name, d.Style, d.Desc, palette = d.DefaultPalette, d.Photo, scene = d.DefaultScene }),
            palettes = ProfessionThemes.Palettes.Select(Pal),
            giros = ProfessionThemes.Giros.Select(g => new { g.Code, g.Name, g.Category, g.Profession, colors = Pal(g.Colors), g.Cta, g.Scenes }),
        });
    }

    /// <summary>Clientes ven solo las activas; el Admin ve todas.</summary>
    [HttpGet]
    public async Task<IActionResult> List(string? product)
    {
        var prod = string.IsNullOrWhiteSpace(product) ? Products.Cards : product.Trim().ToLowerInvariant();
        var query = db.Templates.AsNoTracking().Where(t => t.Product == prod && t.Code != TarjetasPro.Application.Canvas.CanvasTemplate.Code);
        if (!IsAdmin) query = query.Where(t => t.IsActive);
        var list = await query.OrderBy(t => t.Category).ThenBy(t => t.Profession).ThenBy(t => t.Name).ToListAsync();
        return Ok(list.Select(Summary));
    }

    /// <summary>Listado paginado para el panel del Admin, con búsqueda por nombre, código, giro o profesión.</summary>
    [HttpGet("paged")]
    [Authorize(Policy = Permissions.TemplatesManage)]
    public async Task<IActionResult> ListPaged(string? search, int? page, int? pageSize, string? product)
    {
        var (pg, size) = Paged<object>.Normalize(page, pageSize ?? 12);
        var q = db.Templates.AsNoTracking().Where(t => t.Code != TarjetasPro.Application.Canvas.CanvasTemplate.Code);
        if (!string.IsNullOrWhiteSpace(product)) { var pr = product.Trim().ToLowerInvariant(); q = q.Where(t => t.Product == pr); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            q = q.Where(t => t.Name.Contains(s) || t.Code.Contains(s) || t.Category.Contains(s) || t.Profession.Contains(s));
        }
        var total = await q.CountAsync();
        var list = await q.OrderBy(t => t.Category).ThenBy(t => t.Profession).ThenBy(t => t.Name).ThenBy(t => t.Id)
            .Skip((pg - 1) * size).Take(size).ToListAsync();
        return Ok(new Paged<object>(list.Select(t => (object)Summary(t)).ToList(), total, pg, size));
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permissions.TemplatesManage)]
    public async Task<IActionResult> Get(Guid id)
    {
        var t = await db.Templates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return t is null ? NotFound() : Ok(Detail(t));
    }

    /// <summary>Datos de ejemplo con el puesto de la plantilla: la de Dentista dice «Dentista», no «Diseñadora UX».</summary>
    private static IReadOnlyDictionary<string, string> SampleFor(TarjetasPro.Domain.Entities.Template t, CardTheme? theme = null)
    {
        var (profession, category) = ProfessionThemes.SampleKey(t, theme);
        var sample = SampleFor(profession, category);
        // Con foto de ejemplo del oficio: cada diseño se ve completo y el cliente decide si pone la suya.
        return ProfessionThemes.SamplePhoto(t, theme) is { } photo ? new Dictionary<string, string>(sample) { ["foto"] = "/gfx/" + photo } : sample;
    }

    /// <summary>Tema de la galería que llega en la URL de una vista previa (?giro=&amp;palette=&amp;scene=).</summary>
    private static CardTheme? GalleryTheme(string? giro, string? palette, string? scene) =>
        giro is null && palette is null && scene is null ? null
            : new CardTheme(Giro: ThemeRules.Code(giro), Palette: ThemeRules.Code(palette), Scene: ThemeRules.CleanScene(scene));

    /// <summary>Plantilla lista para pintar con datos de ejemplo, arte y el tema de la galería.</summary>
    private string RenderSample(TarjetasPro.Domain.Entities.Template t, string apiBase, CardTheme? theme, IReadOnlyDictionary<string, string>? data = null)
    {
        var (html, css) = ProfessionThemes.Compose(t, theme);
        return TemplateRenderer.Render(html, css, data ?? SampleFor(t, theme), apiBase, false,
            new TemplateRenderer.Extras(theme, Art: ArtCatalog.Find(env, ProfessionThemes.ArtCode(t.Code, theme), apiBase)));
    }

    /// <summary>Ejemplo genérico más el de la profesión (nombre, negocio, frase y servicios del oficio).</summary>
    internal static IReadOnlyDictionary<string, string> SampleFor(string? profession, string? category)
    {
        if (string.IsNullOrWhiteSpace(profession)) return CardFields.Sample;
        var d = new Dictionary<string, string>(CardFields.Sample) { ["puesto"] = profession.Split('/')[0].Trim() };
        if (ProfessionSamples.Fields(profession, category) is { } extra)
            foreach (var (k, v) in extra) d[k] = v;
        return d;
    }

    /// <summary>Vista previa de una plantilla guardada con datos de ejemplo.</summary>
    [HttpGet("{id:guid}/preview")]
    public async Task<IActionResult> PreviewSaved(Guid id, string? giro = null, string? palette = null, string? scene = null)
    {
        var t = await db.Templates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (t is null || (!t.IsActive && !IsAdmin)) return NotFound();
        return Ok(new { html = RenderSample(t, $"{Request.Scheme}://{Request.Host}", GalleryTheme(giro, palette, scene)) });
    }

    /// <summary>Vistas previas de varias plantillas guardadas en una sola petición (panel del Admin).</summary>
    [HttpGet("previews")]
    [Authorize(Policy = Permissions.TemplatesManage)]
    public async Task<IActionResult> PreviewsBatch([FromQuery] string ids)
    {
        var wanted = (ids ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty).Distinct().Take(48).ToList();
        var items = await db.Templates.AsNoTracking().Where(t => wanted.Contains(t.Id)).ToListAsync();
        var apiBase = $"{Request.Scheme}://{Request.Host}";
        var result = items.ToDictionary(t => t.Id, t => RenderSample(t, apiBase, null));
        Response.Headers.CacheControl = "private, max-age=120";
        return Ok(result);
    }

    /// <summary>Solo en Development: códigos de plantilla para que tools/make-thumbs.sh genere las miniaturas.</summary>
    [HttpGet("dev-render")]
    [AllowAnonymous]
    public async Task<IActionResult> DevRenderList() =>
        !env.IsDevelopment() ? NotFound() : Ok(await db.Templates.AsNoTracking().Select(t => t.Code).ToListAsync());

    /// <summary>Solo en Development: HTML de una plantilla con datos de ejemplo, para capturarlo con Chrome.</summary>
    [HttpGet("dev-render/{code}")]
    [AllowAnonymous]
    public async Task<IActionResult> DevRender(string code, bool wrap = false, string? foto = null, string? giro = null, string? palette = null, string? scene = null, string? catalogo = null, string? nombre = null, string? eslogan = null, string? descripcion = null)
    {
        if (!env.IsDevelopment()) return NotFound();
        // Chrome headless no baja de ~500px de ancho: se encuadra la tarjeta en un iframe de 390px.
        if (wrap)
            return Content($"<!doctype html><body style=\"margin:0;background:#fff\"><iframe src=\"/api/templates/dev-render/{Uri.EscapeDataString(code)}\" style=\"display:block;margin:0 auto;width:390px;height:780px;border:0\"></iframe>", "text/html; charset=utf-8");
        var t = await db.Templates.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code);
        if (t is null) return NotFound();
        var apiBase = $"{Request.Scheme}://{Request.Host}";
        // ?foto=https://… prueba el diseño con un retrato real (la foto de ejemplo es un data: que no pasa el filtro).
        var theme = GalleryTheme(giro, palette, scene);
        var data = foto is null ? SampleFor(t, theme) : new Dictionary<string, string>(SampleFor(t, theme)) { ["foto"] = foto };
        // ?catalogo=… cambia los productos de ejemplo (miniaturas de diseños de catálogo con fotos acordes).
        if (catalogo is not null || nombre is not null || eslogan is not null || descripcion is not null)
        {
            var d = new Dictionary<string, string>(data);
            if (catalogo is not null) d["catalogo"] = catalogo;
            if (nombre is not null) d["nombre"] = nombre;
            if (eslogan is not null) d["eslogan"] = eslogan;
            if (descripcion is not null) d["descripcion"] = descripcion;
            data = d;
        }
        return Content(RenderSample(t, apiBase, theme, data), "text/html; charset=utf-8");
    }

    /// <summary>Vista previa en vivo del editor (borrador sin guardar).</summary>
    [HttpPost("preview")]
    [Authorize(Policy = Permissions.TemplatesManage)]
    public IActionResult Preview(PreviewRequest r) =>
        Ok(new PreviewResponse(
            TemplateRenderer.Render(r.Html ?? "", r.Css ?? "", r.Data is { Count: > 0 } ? r.Data : CardFields.Sample),
            TemplateRenderer.ExtractFields(r.Html ?? ""),
            TemplateRenderer.UnknownFields(r.Html ?? "")));

    /// <summary>Imágenes de diseño (fondos, adornos) que el Admin usa dentro del HTML/CSS de una plantilla.</summary>
    [HttpPost("assets")]
    [Authorize(Policy = Permissions.TemplatesManage)]
    [RequestSizeLimit(4 * 1024 * 1024 + 64 * 1024)]
    public async Task<IActionResult> UploadAsset(IFormFile file)
    {
        var saved = await ImageSniffer.SaveAsync(file, Path.Combine(env.WebRootPath, "uploads", "templates"), 4 * 1024 * 1024);
        if (saved.Error is not null) return BadRequest(new { errors = new[] { saved.Error } });
        await store.PushAsync("templates/" + saved.FileName);
        return Ok(new { url = $"{Request.Scheme}://{Request.Host}/uploads/templates/{saved.FileName}" });
    }

    [HttpPost]
    [Authorize(Policy = Permissions.TemplatesManage)]
    public async Task<IActionResult> Create(TemplateRequest r)
    {
        if (await Validate(r) is { } error) return error;
        if (await db.Templates.AnyAsync(t => t.Code == r.Code))
            return BadRequest(new { errors = new[] { "Ya existe una plantilla con ese código." } });

        var t = new Template();
        Apply(t, r);
        db.Templates.Add(t);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = t.Id }, Detail(t));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.TemplatesManage)]
    public async Task<IActionResult> Update(Guid id, TemplateRequest r)
    {
        var t = await db.Templates.FirstOrDefaultAsync(x => x.Id == id);
        if (t is null) return NotFound();
        if (await Validate(r) is { } error) return error;
        if (await db.Templates.AnyAsync(x => x.Code == r.Code && x.Id != id))
            return BadRequest(new { errors = new[] { "Ya existe una plantilla con ese código." } });

        Apply(t, r);
        await db.SaveChangesAsync();
        return Ok(Detail(t));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.TemplatesManage)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var t = await db.Templates.FirstOrDefaultAsync(x => x.Id == id);
        if (t is null) return NotFound();
        if (await db.Cards.AnyAsync(c => c.TemplateId == id))
            return BadRequest(new { errors = new[] { "Hay tarjetas usando esta plantilla. Desactívala en lugar de borrarla." } });
        db.Templates.Remove(t);
        await db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<IActionResult?> Validate(TemplateRequest r)
    {
        if (!string.IsNullOrWhiteSpace(r.Product) && !await db.ProductSettings.AnyAsync(p => p.Key == r.Product.Trim().ToLower()))
            return BadRequest(new { errors = new[] { "Producto no válido." } });
        if (!await db.TemplateCategories.AnyAsync(c => c.Name == r.Category))
            return BadRequest(new { errors = new[] { "Categoría no válida." } });
        var unknown = TemplateRenderer.UnknownFields(r.Html);
        return unknown.Length == 0
            ? null
            : BadRequest(new { errors = new[] { "Campos desconocidos en el HTML: " + string.Join(", ", unknown) } });
    }

    private static void Apply(Template t, TemplateRequest r)
    {
        t.Name = r.Name.Trim();
        t.Code = r.Code;
        if (!string.IsNullOrWhiteSpace(r.Product)) t.Product = r.Product.Trim().ToLowerInvariant();
        t.Description = r.Description?.Trim() ?? "";
        t.Category = r.Category;
        t.Profession = r.Profession?.Trim() ?? "";
        t.Html = r.Html;
        t.Css = r.Css ?? "";
        t.IsActive = r.IsActive;
        t.FieldKeys = string.Join(',', TemplateRenderer.ExtractFields(r.Html));
        t.UpdatedAt = DateTime.UtcNow;
    }

    private static string[] Keys(Template t) =>
        t.FieldKeys.Split(',', StringSplitOptions.RemoveEmptyEntries);

    private static TemplateSummary Summary(Template t) =>
        new(t.Id, t.Name, t.Code, t.Description, t.Category, t.Profession, Keys(t), t.IsActive, ThemeRules.Detect(ProfessionThemes.Compose(t, null).Css), TemplateRenderer.SectionKeys(t.Html), TemplateCategories.KindOf(t.Category), ProfessionThemes.IconsFor(t.Code), t.Product);

    private static TemplateDetail Detail(Template t) =>
        new(t.Id, t.Name, t.Code, t.Description, t.Category, t.Profession, t.Html, t.Css, Keys(t), t.IsActive, t.Product);
}
