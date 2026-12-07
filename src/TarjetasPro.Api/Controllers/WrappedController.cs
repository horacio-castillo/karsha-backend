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

public record WrappedPick(string? Key, string[]? Photos, string? Bg, string? Text = null);
public record WrappedCreateRequest(string? Kind = null);
public record WrappedUpdateRequest(string? Title, string? SongUrl, WrappedPick[]? Scenes, bool Published);

/// <summary>Wrapped del evento (va con el extra Álbum digital): uno por evento, armado desde las fotos del álbum.
/// Tiene una base fija (portada, «Y lo fue», protagonista, podio y «Gracias.») y en medio escenas libres de foto + frase.
/// Se publica en /w/{token}. La historia se guarda como datos y la anima el front.</summary>
[ApiController]
[Route("api/wrapped")]
public class WrappedController(AppDbContext db, IConfiguration config) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    /// <summary>Cuántas fotos del álbum caen en la lluvia de recuerdos del cierre (el front usa el mismo tope).</summary>
    private const int BurstMax = 24;
    private string PublicUrl => (config["App:PublicUrl"] ?? $"{Request.Scheme}://{Request.Host}").TrimEnd('/');

    // ---------- Público ----------

    /// <summary>Lo que ve quien abre el enlace: escenas, fotos, canción, el podio y las fotos para la lluvia del cierre.</summary>
    [HttpGet("{token}")]
    [EnableRateLimiting("public")]
    public async Task<IActionResult> Public(string token)
    {
        var w = await db.Wrappeds.AsNoTracking().FirstOrDefaultAsync(x => x.Token == token && x.IsPublished);
        if (w is null) return NotFound();
        var inv = await db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == w.InvitationId);
        if (inv is null || !(await ExtraAccess.OfAsync(db, inv)).Contains(InvitationExtras.Album)) return NotFound();
        // Lluvia de recuerdos: solo aprobadas (es público), las favoritas primero.
        var album = await db.AlbumPhotos.AsNoTracking().Where(p => p.InvitationId == inv.Id && p.Status == AlbumPhotoStatus.Approved)
            .OrderByDescending(p => p.IsFavorite).ThenBy(p => p.CreatedAt).Select(p => p.Url).Take(BurstMax).ToListAsync();
        return Ok(new { w.Title, w.SongUrl, Scenes = Picks(w.ScenesJson), Podium = await PodiumAsync(inv.Id), Event = inv.Title, Album = album });
    }

    // ---------- Anfitriones ----------

    [HttpGet("mine/{invId:guid}")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> List(Guid invId)
    {
        var inv = await Own(invId);
        if (inv is null) return NotFound();
        var list = await db.Wrappeds.AsNoTracking().Where(w => w.InvitationId == invId).OrderBy(w => w.CreatedAt)
            .Select(w => new { w.Id, w.Token, w.Title, Published = w.IsPublished, w.UpdatedAt }).ToListAsync();
        return Ok(new { Enabled = await AlbumOn(inv), Items = list.Select(w => new { w.Id, w.Title, w.Published, w.UpdatedAt, Link = $"{PublicUrl}/w/{w.Token}" }) });
    }

    /// <summary>Arma el Wrapped del evento con sus fotos (favoritas primero) sobre la base fija. Uno por evento: si ya existe, lo regresa.</summary>
    [HttpPost("mine/{invId:guid}")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> Create(Guid invId, WrappedCreateRequest r)
    {
        var inv = await Own(invId);
        if (inv is null) return NotFound();
        if (!await AlbumOn(inv)) return Bad("El Wrapped viene con el Álbum digital.");
        var existing = await db.Wrappeds.AsNoTracking().FirstOrDefaultAsync(w => w.InvitationId == invId);
        if (existing is not null) return Ok(Full(existing, await PodiumAsync(invId)));

        var pool = await db.AlbumPhotos.AsNoTracking().Where(p => p.InvitationId == invId && p.Status == AlbumPhotoStatus.Approved)
            .OrderByDescending(p => p.IsFavorite).ThenBy(p => p.CreatedAt).Select(p => p.Url).ToListAsync();
        if (pool.Count == 0) return Bad("Aprueba algunas fotos de tu álbum y armamos tu Wrapped con ellas.");

        var w = new Wrapped
        {
            InvitationId = invId, Who = "ambos", Token = NewToken(), Title = Cut(inv.Title, 80),
            ScenesJson = JsonSerializer.Serialize(Starter(r.Kind, pool), Json),
        };
        db.Wrappeds.Add(w);
        await db.SaveChangesAsync();
        return Ok(Full(w, await PodiumAsync(invId)));
    }

    /// <summary>El Wrapped inicial: la base llena con fotos (se repiten si hay pocas, para que nunca se vea cojo)
    /// y hasta 3 escenas libres con fotos que no se usaron y frases que le quedan a cualquier foto.</summary>
    public static List<WrappedPick> Starter(string? kind, IReadOnlyList<string> pool)
    {
        string P(int i) => pool[i % pool.Count];
        var protagonist = WrappedCatalog.Protagonist.GetValueOrDefault(kind ?? "", WrappedCatalog.Protagonist["boda"]);
        var list = new List<WrappedPick>
        {
            new("inicio", [P(0)], null),
            new("tres-fotos", Enumerable.Range(1, 3).Select(P).Distinct().ToArray(), null),
            new(protagonist, [P(4)], null),
        };
        for (var k = 0; k < WrappedCatalog.StarterPhrases.Length && 5 + k < pool.Count; k++)
            list.Add(new(WrappedCatalog.Custom, [pool[5 + k]], null, WrappedCatalog.StarterPhrases[k]));
        list.Add(new("fotografos", [], null));
        list.Add(new("gracias", [pool.Count > 8 ? pool[8] : pool[^1]], null));
        return list;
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
        if (scenes.Length > Wrapped.MaxScenes) return Bad($"El Wrapped admite hasta {Wrapped.MaxScenes} escenas.");
        if (scenes.Any(s => !WrappedCatalog.IsKnown(s.Key))) return Bad("Hay una escena que no existe.");
        // La base no se quita ni se mueve: una mala decisión dejaría el Wrapped cojo frente a todos.
        if (WrappedCatalog.CheckOrder(scenes.Select(s => s.Key).ToList()) is { } orderError) return Bad(orderError);

        // Solo fotos del álbum de este evento (y no escondidas): nada de enlaces de fuera.
        var allowed = (await db.AlbumPhotos.AsNoTracking().Where(p => p.InvitationId == invId && p.Status != AlbumPhotoStatus.Hidden)
            .Select(p => p.Url).ToListAsync()).ToHashSet();
        var clean = new List<WrappedPick>();
        foreach (var s in scenes)
        {
            if (s.Bg is not null && !WrappedCatalog.Backgrounds.Contains(s.Bg)) return Bad("Hay un fondo que no existe.");
            var photos = (s.Photos ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
            if (photos.Length > Wrapped.MaxPhotosPerScene) return Bad($"Cada escena lleva hasta {Wrapped.MaxPhotosPerScene} fotos.");
            if (photos.Any(p => !allowed.Contains(p))) return Bad("Usa fotos de tu álbum (aprobadas o por revisar).");
            // Solo las escenas libres llevan frase (el front la muestra como texto, nunca como HTML).
            string? text = null;
            if (s.Key == WrappedCatalog.Custom)
            {
                text = (s.Text ?? "").Replace("\r", "").Trim();
                if (text.Length > WrappedCatalog.CustomTextMax) return Bad($"La frase de una escena admite hasta {WrappedCatalog.CustomTextMax} caracteres.");
            }
            clean.Add(new WrappedPick(s.Key, photos, s.Bg, text));
        }

        w.Title = Cut(r.Title, 80);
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
        w.Id, w.Title, w.SongUrl, Published = w.IsPublished, w.UpdatedAt,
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
