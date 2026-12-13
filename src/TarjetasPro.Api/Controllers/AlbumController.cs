using System.IO.Compression;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using TarjetasPro.Api.Security;
using TarjetasPro.Domain.Cards;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Domain.Security;
using TarjetasPro.Infrastructure;
using TarjetasPro.Infrastructure.Payments;
using TarjetasPro.Infrastructure.Storage;

namespace TarjetasPro.Api.Controllers;

public record AlbumStatusRequest(AlbumPhotoStatus Status);
public record AlbumFavoriteRequest(bool Favorite);
public record TopUploader(string Name, int Count, string Photo);

/// <summary>Álbum digital (extra de la invitación): los invitados suben fotos desde un QR, sin cuenta;
/// los anfitriones aprueban o esconden cada una y descargan las aprobadas. Las fotos se guardan como el resto («/uploads/…», local o Drive).</summary>
[ApiController]
[Route("api/album")]
public class AlbumController(AppDbContext db, IConfiguration config, IWebHostEnvironment env, DriveLinkService drive, TarjetasPro.Api.Storage.UploadStore store) : ControllerBase
{
    private const long MaxBytes = 12 * 1024 * 1024;
    private string PublicUrl => (config["App:PublicUrl"] ?? $"{Request.Scheme}://{Request.Host}").TrimEnd('/');

    // ---------- Invitados (sin cuenta) ----------

    /// <summary>Lo que ve el invitado al escanear: el nombre del evento y si el álbum recibe fotos.</summary>
    [HttpGet("{slug}")]
    [EnableRateLimiting("public-read")]
    public async Task<IActionResult> Info(string slug, [FromQuery(Name = "g")] string? token)
    {
        var inv = await LoadPublic(slug);
        if (inv is null) return NotFound();
        var guest = await GuestOf(inv, token);
        return Ok(new { inv.Title, Open = await IsOpenAsync(inv), GuestName = guest?.Name });
    }

    /// <summary>Un invitado sube una foto. Llega pendiente: los anfitriones deciden si se queda.</summary>
    [HttpPost("{slug}/photos")]
    [EnableRateLimiting("album")]
    [RequestSizeLimit(MaxBytes + 64 * 1024)]
    public async Task<IActionResult> Upload(string slug, IFormFile file, [FromForm] string? name, [FromForm(Name = "g")] string? token)
    {
        var inv = await LoadPublic(slug);
        if (inv is null) return NotFound();
        if (!await IsOpenAsync(inv)) return Bad("Este álbum no está recibiendo fotos.");
        var guest = await GuestOf(inv, token);
        var who = (guest?.Name ?? name ?? "").Trim();
        if (who.Length == 0) return Bad("Escribe tu nombre para que los festejados sepan quién subió la foto.");
        if (who.Length > AlbumPhoto.MaxNameLength) who = who[..AlbumPhoto.MaxNameLength];
        if (await db.AlbumPhotos.CountAsync(p => p.InvitationId == inv.Id) >= AlbumPhoto.MaxPerAlbum)
            return Bad("El álbum ya está lleno. ¡Gracias por compartir!");

        var saved = await ImageSniffer.SaveAsync(file, Path.Combine(env.WebRootPath, "uploads"), MaxBytes);
        if (saved.Error is not null) return Bad(saved.Error);
        var url = $"/uploads/{saved.FileName}";
        // Con Blob configurado, la foto va allá; si no, con Drive vinculado va a la carpeta del anfitrión (como sus demás imágenes) y se borra la copia local.
        if (store.Enabled && await store.PushAsync(saved.FileName!)) { }
        else if (await drive.IsLinkedAsync())
        {
            var owner = await db.Users.AsNoTracking().Where(u => u.Id == inv.UserId).Select(u => u.FullName).FirstOrDefaultAsync() ?? "Cliente";
            var local = Path.Combine(env.WebRootPath, "uploads", saved.FileName!);
            var ext = Path.GetExtension(saved.FileName!).ToLowerInvariant();
            var mime = ext == ".png" ? "image/png" : ext == ".webp" ? "image/webp" : "image/jpeg";
            if (await drive.UploadAsync(inv.UserId, owner, local, saved.FileName!, mime) is { } driveId)
            {
                System.IO.File.Delete(local);
                url = $"/uploads/drive-{driveId}{ext}";
            }
        }
        db.AlbumPhotos.Add(new AlbumPhoto { InvitationId = inv.Id, Url = url, GuestName = who, GuestId = guest?.Id });
        await db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    /// <summary>QR del álbum para imprimir en las mesas. Solo lleva a la página para subir fotos.</summary>
    [HttpGet("{slug}/qr")]
    [EnableRateLimiting("public")]
    public IActionResult Qr(string slug, bool download = false)
    {
        var normalized = SlugRules.Normalize(slug);
        if (normalized.Length == 0) return NotFound();
        using var generator = new QRCodeGenerator();
        using var qr = generator.CreateQrCode($"{PublicUrl}/i/{normalized}/album", QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(qr).GetGraphic(14);
        return download ? File(png, "image/png", $"qr-album-{normalized}.png") : File(png, "image/png");
    }

    // ---------- Anfitriones ----------

    /// <summary>Fotos del álbum (todas, la más nueva primero) y si el extra está activo.</summary>
    [HttpGet("mine/{id:guid}")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Mine(Guid id)
    {
        var inv = await Own(id);
        if (inv is null) return NotFound();
        var photos = await db.AlbumPhotos.AsNoTracking().Where(p => p.InvitationId == id).OrderByDescending(p => p.CreatedAt)
            .Select(p => new { p.Id, p.Url, p.GuestName, Status = p.Status.ToString(), Favorite = p.IsFavorite, p.CreatedAt }).ToListAsync();
        return Ok(new
        {
            Enabled = (await ExtraAccess.OfAsync(db, inv)).Contains(InvitationExtras.Album),
            Published = inv.Status == InvitationStatus.Published,
            inv.Slug,
            Link = $"{PublicUrl}/i/{inv.Slug}/album",
            Max = AlbumPhoto.MaxPerAlbum,
            Photos = photos,
            Top = TopUploaders(photos.Select(p => (p.GuestName, p.Url, p.Status))),
        });
    }

    [HttpPost("mine/{id:guid}/photos/{photoId:guid}/status")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> SetStatus(Guid id, Guid photoId, AlbumStatusRequest r)
    {
        if (await Own(id) is null) return NotFound();
        if (!Enum.IsDefined(r.Status)) return Bad("Estado no válido.");
        // Esconder una foto también le quita el ❤️.
        var n = await db.AlbumPhotos.Where(p => p.Id == photoId && p.InvitationId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, r.Status).SetProperty(p => p.IsFavorite, p => r.Status != AlbumPhotoStatus.Hidden && p.IsFavorite));
        return n == 0 ? NotFound() : NoContent();
    }

    /// <summary>❤️ favorita: el Wrapped se arma primero con estas. Marcarla también la aprueba.</summary>
    [HttpPost("mine/{id:guid}/photos/{photoId:guid}/favorite")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> SetFavorite(Guid id, Guid photoId, AlbumFavoriteRequest r)
    {
        if (await Own(id) is null) return NotFound();
        var q = db.AlbumPhotos.Where(p => p.Id == photoId && p.InvitationId == id);
        var n = r.Favorite
            ? await q.ExecuteUpdateAsync(s => s.SetProperty(p => p.IsFavorite, true).SetProperty(p => p.Status, AlbumPhotoStatus.Approved))
            : await q.ExecuteUpdateAsync(s => s.SetProperty(p => p.IsFavorite, false));
        return n == 0 ? NotFound() : NoContent();
    }

    /// <summary>«Aprobar todas»: las que están por revisar pasan a aprobadas en una sola llamada.</summary>
    [HttpPost("mine/{id:guid}/photos/approve-pending")]
    [Authorize(Policy = Permissions.CardsEditOwn)]
    public async Task<IActionResult> ApprovePending(Guid id)
    {
        if (await Own(id) is null) return NotFound();
        var n = await db.AlbumPhotos.Where(p => p.InvitationId == id && p.Status == AlbumPhotoStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, AlbumPhotoStatus.Approved));
        return Ok(new { approved = n });
    }

    /// <summary>Descarga las fotos aprobadas en un .zip («Tía Mari 01.jpg», …).</summary>
    [HttpGet("mine/{id:guid}/zip")]
    [Authorize(Policy = Permissions.CardsViewOwn)]
    public async Task<IActionResult> Zip(Guid id, CancellationToken ct)
    {
        var inv = await Own(id);
        if (inv is null) return NotFound();
        var photos = await db.AlbumPhotos.AsNoTracking().Where(p => p.InvitationId == id && p.Status == AlbumPhotoStatus.Approved)
            .OrderBy(p => p.CreatedAt).ToListAsync(ct);
        if (photos.Count == 0) return Bad("Aún no hay fotos aprobadas para descargar.");

        // Se arma en un archivo temporal (se borra solo al terminar de enviarlo): con 500 fotos no cabe holgado en la memoria del servidor.
        var tmp = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        using (var zip = new ZipArchive(tmp, ZipArchiveMode.Create, leaveOpen: true))
        {
            var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in photos)
            {
                await using var src = await OpenAsync(p.Url, ct);
                if (src is null) continue;
                var who = new string(p.GuestName.Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray()).Trim();
                if (who.Length == 0) who = "Invitado";
                used[who] = used.GetValueOrDefault(who) + 1;
                var entry = zip.CreateEntry($"{who} {used[who]:00}{Path.GetExtension(p.Url.Split('?')[0])}", CompressionLevel.NoCompression);
                await using var dst = entry.Open();
                await src.CopyToAsync(dst, ct);
            }
        }
        tmp.Position = 0;
        var name = new string(inv.Title.Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray()).Trim();
        return File(tmp, "application/zip", $"Álbum {(name.Length > 0 ? name : "KARSHA")}.zip");
    }

    /// <summary>Reconocimiento del Wrapped: las 3 personas que más fotos subieron (sin contar las escondidas), con una de sus fotos.
    /// Empate: gana quien llegó primero a esa cuenta (la lista viene de la más nueva a la más vieja).</summary>
    public static List<TopUploader> TopUploaders(IEnumerable<(string Name, string Url, string Status)> photos) =>
        photos.Where(p => p.Status != nameof(AlbumPhotoStatus.Hidden))
            .GroupBy(p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new TopUploader(g.Last().Name.Trim(), g.Count(), g.First().Url))
            .OrderByDescending(t => t.Count).Take(3).ToList();

    // ---------- Ayudas ----------

    /// <summary>El álbum recibe fotos si la invitación está publicada, vigente y tiene el extra.</summary>
    private async Task<bool> IsOpenAsync(Invitation inv) =>
        inv.Status == InvitationStatus.Published && inv.ExpiresAt > DateTime.UtcNow
        && (await ExtraAccess.OfAsync(db, inv)).Contains(InvitationExtras.Album);

    private Task<Invitation?> LoadPublic(string slug)
    {
        var normalized = SlugRules.Normalize(slug);
        return db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Slug == normalized
            && (i.Status == InvitationStatus.Published || i.Status == InvitationStatus.Closed)
            && db.Users.Any(u => u.Id == i.UserId && u.IsActive));
    }

    private async Task<Guest?> GuestOf(Invitation inv, string? token) =>
        string.IsNullOrWhiteSpace(token) ? null : await db.Guests.AsNoTracking().FirstOrDefaultAsync(g => g.InvitationId == inv.Id && g.Token == token);

    private Task<Invitation?> Own(Guid id)
    {
        var uid = Guid.Parse(User.FindFirstValue("sub")!);
        return db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id && i.UserId == uid);
    }

    /// <summary>Abre una foto guardada: en disco, en Blob o en Drive.</summary>
    private async Task<Stream?> OpenAsync(string url, CancellationToken ct)
    {
        var file = Path.GetFileName(url.Split('?')[0]);
        if (file.StartsWith("drive-", StringComparison.Ordinal))
            return (await drive.OpenAsync(Path.GetFileNameWithoutExtension(file)["drive-".Length..], ct))?.Stream;
        return await store.OpenAsync(file, ct);
    }

    private BadRequestObjectResult Bad(string msg) => BadRequest(new { errors = new[] { msg } });
}
