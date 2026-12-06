using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Domain.Security;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Api.Controllers;

public record WrappedPick(string? Key, string[]? Photos, string? Bg);
public record WrappedCreateRequest(string? Who, string? Kind = null);
public record WrappedUpdateRequest(string? Who, string? Title, string? Partner, string? SongUrl, WrappedPick[]? Scenes, bool Published);

/// <summary>Wrapped del evento (va con el extra Álbum digital): los anfitriones eligen momentos, fotos del álbum, fondo y canción,
/// y lo publican en /w/{token} para compartir. La historia se guarda como datos y la anima el front.</summary>
[ApiController]
[Route("api/wrapped")]
public class WrappedController(AppDbContext db, IConfiguration config) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private string PublicUrl => (config["App:PublicUrl"] ?? $"{Request.Scheme}://{Request.Host}").TrimEnd('/');

    // ---------- Público ----------

    /// <summary>Lo que ve quien abre el enlace: momentos, fotos, canción y el podio de quienes más fotos subieron.</summary>
    [HttpGet("{token}")]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Public(string token)
    {
        var w = await db.Wrappeds.AsNoTracking().FirstOrDefaultAsync(x => x.Token == token && x.IsPublished);
        if (w is null) return NotFound();
        var inv = await db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == w.InvitationId);
        if (inv is null || !(await ExtraAccess.OfAsync(db, inv)).Contains(InvitationExtras.Album)) return NotFound();
        return Ok(new { w.Who, w.Title, w.Partner, w.SongUrl, Scenes = Picks(w.ScenesJson), Podium = await PodiumAsync(inv.Id), Event = inv.Title });
    }

    // ---------- Anfitriones ----------

    [HttpGet("mine/{invId:guid}")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> List(Guid invId)
    {
        var inv = await Own(invId);
        if (inv is null) return NotFound();
        var list = await db.Wrappeds.AsNoTracking().Where(w => w.InvitationId == invId).OrderBy(w => w.CreatedAt)
            .Select(w => new { w.Id, w.Token, w.Who, w.Title, Published = w.IsPublished, w.UpdatedAt }).ToListAsync();
        return Ok(new { Enabled = await AlbumOn(inv), Items = list.Select(w => new { w.Id, w.Who, w.Title, w.Published, w.UpdatedAt, Link = $"{PublicUrl}/w/{w.Token}" }) });
    }

    /// <summary>Crea uno nuevo con los momentos sugeridos para su tipo de evento (boda, xv, cumple, bautizo), sin fotos todavía.</summary>
    [HttpPost("mine/{invId:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Create(Guid invId, WrappedCreateRequest r)
    {
        var inv = await Own(invId);
        if (inv is null) return NotFound();
        if (!await AlbumOn(inv)) return Bad("El Wrapped viene con el Álbum digital.");
        if (await db.Wrappeds.CountAsync(w => w.InvitationId == invId) >= 3) return Bad("Ya tienes 3 Wrappeds en este evento.");
        var who = WrappedCatalog.Who.Contains(r.Who) ? r.Who! : "ambos";
        var w = new Wrapped
        {
            InvitationId = invId, Who = who, Token = NewToken(), Title = inv.Title.Length > 80 ? inv.Title[..80] : inv.Title,
            ScenesJson = JsonSerializer.Serialize(WrappedCatalog.Kits.GetValueOrDefault(r.Kind ?? "", WrappedCatalog.Kits["boda"]).Select(k => new WrappedPick(k, [], null)), Json),
        };
        db.Wrappeds.Add(w);
        await db.SaveChangesAsync();
        return Ok(Full(w));
    }

    [HttpGet("mine/{invId:guid}/{id:guid}")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Get(Guid invId, Guid id)
    {
        if (await Own(invId) is null) return NotFound();
        var w = await db.Wrappeds.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invId);
        return w is null ? NotFound() : Ok(Full(w, await PodiumAsync(invId)));
    }

    [HttpPut("mine/{invId:guid}/{id:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Update(Guid invId, Guid id, WrappedUpdateRequest r)
    {
        var inv = await Own(invId);
        if (inv is null) return NotFound();
        var w = await db.Wrappeds.FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invId);
        if (w is null) return NotFound();
        if (!await AlbumOn(inv)) return Bad("El Wrapped viene con el Álbum digital.");

        var song = (r.SongUrl ?? "").Trim();
        if (song.Length > 0 && (song.Length > 300 || !song.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            return Bad("Pega el enlace de la canción de YouTube, Spotify o Apple Music.");
        var scenes = r.Scenes ?? [];
        if (scenes.Length == 0) return Bad("Elige al menos un momento.");
        if (scenes.Length > Wrapped.MaxScenes) return Bad($"El Wrapped admite hasta {Wrapped.MaxScenes} momentos.");

        // Solo fotos del álbum de este evento (y no escondidas): nada de enlaces de fuera.
        var allowed = (await db.AlbumPhotos.AsNoTracking().Where(p => p.InvitationId == invId && p.Status != AlbumPhotoStatus.Hidden)
            .Select(p => p.Url).ToListAsync()).ToHashSet();
        var clean = new List<WrappedPick>();
        foreach (var s in scenes)
        {
            if (!WrappedCatalog.Moments.Contains(s.Key)) return Bad("Hay un momento que no existe.");
            if (s.Bg is not null && !WrappedCatalog.Backgrounds.Contains(s.Bg)) return Bad("Hay un fondo que no existe.");
            var photos = (s.Photos ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
            if (photos.Length > Wrapped.MaxPhotosPerScene) return Bad($"Cada momento lleva hasta {Wrapped.MaxPhotosPerScene} fotos.");
            if (photos.Any(p => !allowed.Contains(p))) return Bad("Usa fotos de tu álbum (aprobadas o por revisar).");
            clean.Add(new WrappedPick(s.Key, photos, s.Bg));
        }

        w.Who = WrappedCatalog.Who.Contains(r.Who) ? r.Who! : w.Who;
        w.Title = Cut(r.Title, 80);
        w.Partner = Cut(r.Partner, 60);
        w.SongUrl = song;
        w.ScenesJson = JsonSerializer.Serialize(clean, Json);
        w.IsPublished = r.Published;
        w.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Ok(Full(w, await PodiumAsync(invId)));
    }

    [HttpDelete("mine/{invId:guid}/{id:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Delete(Guid invId, Guid id)
    {
        if (await Own(invId) is null) return NotFound();
        var n = await db.Wrappeds.Where(x => x.Id == id && x.InvitationId == invId).ExecuteDeleteAsync();
        return n == 0 ? NotFound() : NoContent();
    }

    // ---------- Ayudas ----------

    private object Full(Wrapped w, List<TopUploader>? podium = null) => new
    {
        w.Id, w.Who, w.Title, w.Partner, w.SongUrl, Published = w.IsPublished, w.UpdatedAt,
        Link = $"{PublicUrl}/w/{w.Token}", Scenes = Picks(w.ScenesJson), Podium = podium ?? [],
    };

    private static List<WrappedPick> Picks(string json)
    {
        try { return JsonSerializer.Deserialize<List<WrappedPick>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    private async Task<List<TopUploader>> PodiumAsync(Guid invId)
    {
        var photos = await db.AlbumPhotos.AsNoTracking().Where(p => p.InvitationId == invId).OrderByDescending(p => p.CreatedAt)
            .Select(p => new { p.GuestName, p.Url, p.Status }).ToListAsync();
        return AlbumController.TopUploaders(photos.Select(p => (p.GuestName, p.Url, p.Status.ToString())));
    }

    private async Task<bool> AlbumOn(Invitation inv) => (await ExtraAccess.OfAsync(db, inv)).Contains(InvitationExtras.Album);

    private Task<Invitation?> Own(Guid id)
    {
        var uid = Guid.Parse(User.FindFirstValue("sub")!);
        return db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id && i.UserId == uid);
    }

    private static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(9)).Replace('+', '-').Replace('/', '_');

    private static string Cut(string? v, int max) { var t = (v ?? "").Trim(); return t.Length > max ? t[..max] : t; }

    private BadRequestObjectResult Bad(string msg) => BadRequest(new { errors = new[] { msg } });
}
