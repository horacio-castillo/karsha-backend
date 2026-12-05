using System.IO.Compression;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using TarjetasPro.Api.Controllers;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Storage;

namespace TarjetasPro.Tests;

/// <summary>Álbum digital: los invitados suben fotos sin cuenta (solo con el extra), los anfitriones aprueban y descargan.</summary>
public class AlbumTests
{
    private sealed class Env(string root) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = root;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "test";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Test";
    }

    private sealed class Boda : IDisposable
    {
        public Fixture F { get; } = new();
        public Invitation Inv { get; }
        private readonly string _root = Path.Combine(Path.GetTempPath(), "karsha-album-" + Guid.NewGuid().ToString("N"));

        public Boda(bool conAlbum = true)
        {
            Directory.CreateDirectory(Path.Combine(_root, "uploads"));
            Inv = new Invitation
            {
                UserId = F.UserId, TemplateId = F.TemplateId, Title = "Boda Ana y Luis", Slug = "boda-album", Status = InvitationStatus.Published,
                PaidAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddMonths(6),
            };
            F.Db.Invitations.Add(Inv);
            F.Db.Guests.Add(new Guest { InvitationId = Inv.Id, Name = "Tía Mari", Token = "tok-mari" });
            if (conAlbum) F.Db.InvitationExtras.Add(new InvitationExtra { InvitationId = Inv.Id, Key = InvitationExtras.Album });
            F.Db.SaveChanges();
        }

        public AlbumController Api(bool owner = false)
        {
            var drive = new DriveLinkService(F.Db, new EphemeralDataProtectionProvider(), NullLogger<DriveLinkService>.Instance);
            var user = owner ? new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", F.UserId.ToString())], "test")) : new ClaimsPrincipal();
            return new(F.Db, new ConfigurationBuilder().Build(), new Env(_root), drive)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } },
            };
        }

        public static IFormFile Foto()
        {
            using var surface = SKSurface.Create(new SKImageInfo(64, 48));
            surface.Canvas.Clear(SKColors.Pink);
            using var snap = surface.Snapshot();
            var bytes = snap.Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
            return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", "foto.jpg") { Headers = new HeaderDictionary(), ContentType = "image/jpeg" };
        }

        public void Dispose() { F.Dispose(); try { Directory.Delete(_root, true); } catch { } }
    }

    private static JsonElement Json(IActionResult r) =>
        JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<ObjectResult>(r).Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public async Task Sin_el_extra_el_album_no_recibe_fotos()
    {
        using var b = new Boda(conAlbum: false);
        Assert.False(Json(await b.Api().Info("boda-album", null)).GetProperty("open").GetBoolean());
        Assert.IsType<BadRequestObjectResult>(await b.Api().Upload("boda-album", Boda.Foto(), "Pepe", null));
        Assert.Empty(b.F.Db.AlbumPhotos);
    }

    [Fact]
    public async Task Un_invitado_sube_sin_cuenta_y_la_foto_espera_aprobacion()
    {
        using var b = new Boda();
        Assert.IsType<BadRequestObjectResult>(await b.Api().Upload("boda-album", Boda.Foto(), "  ", null));
        Assert.IsType<OkObjectResult>(await b.Api().Upload("boda-album", Boda.Foto(), "Pepe", null));
        // Con su enlace personal se usa su nombre de la lista, aunque escriba otro.
        Assert.IsType<OkObjectResult>(await b.Api().Upload("boda-album", Boda.Foto(), "Otro", "tok-mari"));

        var fotos = await b.F.Db.AlbumPhotos.AsNoTracking().OrderBy(p => p.CreatedAt).ToListAsync();
        Assert.Equal(["Pepe", "Tía Mari"], fotos.Select(f => f.GuestName));
        Assert.All(fotos, f => Assert.Equal(AlbumPhotoStatus.Pending, f.Status));
        Assert.All(fotos, f => Assert.StartsWith("/uploads/", f.Url));
    }

    [Fact]
    public async Task Los_anfitriones_aprueban_y_descargan_solo_las_aprobadas()
    {
        using var b = new Boda();
        await b.Api().Upload("boda-album", Boda.Foto(), "Pepe", null);
        await b.Api().Upload("boda-album", Boda.Foto(), "Pepe", null);
        await b.Api().Upload("boda-album", Boda.Foto(), "Luz", null);
        var ids = await b.F.Db.AlbumPhotos.AsNoTracking().OrderBy(p => p.CreatedAt).Select(p => p.Id).ToListAsync();

        Assert.IsType<BadRequestObjectResult>(await b.Api(owner: true).Zip(b.Inv.Id, default));
        await b.Api(owner: true).SetStatus(b.Inv.Id, ids[0], new(AlbumPhotoStatus.Approved));
        await b.Api(owner: true).SetStatus(b.Inv.Id, ids[1], new(AlbumPhotoStatus.Approved));
        await b.Api(owner: true).SetStatus(b.Inv.Id, ids[2], new(AlbumPhotoStatus.Hidden));

        var mine = Json(await b.Api(owner: true).Mine(b.Inv.Id));
        Assert.True(mine.GetProperty("enabled").GetBoolean());
        Assert.Equal(3, mine.GetProperty("photos").GetArrayLength());

        var zip = Assert.IsType<FileStreamResult>(await b.Api(owner: true).Zip(b.Inv.Id, default));
        using var archive = new ZipArchive(zip.FileStream);
        Assert.Equal(["Pepe 01.jpg", "Pepe 02.jpg"], archive.Entries.Select(e => e.Name).OrderBy(n => n));
    }

    [Fact]
    public void El_top_3_cuenta_por_persona_sin_las_escondidas()
    {
        var fotos = new[]
        {
            ("Luz", "/u/1", "Pending"), ("pepe", "/u/2", "Approved"), ("Pepe", "/u/3", "Approved"), ("Ana", "/u/4", "Hidden"),
            ("Ana", "/u/5", "Hidden"), ("Ana", "/u/6", "Hidden"), ("Mari", "/u/7", "Approved"), ("Luz", "/u/8", "Approved"), ("Toño", "/u/9", "Approved"),
        };
        var top = AlbumController.TopUploaders(fotos);
        Assert.Equal(3, top.Count);
        Assert.Equal(2, top[0].Count);
        Assert.Contains(top, t => t.Name.Equals("Pepe", StringComparison.OrdinalIgnoreCase) && t.Count == 2);
        Assert.Contains(top, t => t.Name == "Luz" && t.Count == 2);
        Assert.DoesNotContain(top, t => t.Name == "Ana");
    }

    [Fact]
    public async Task Otro_usuario_no_ve_ni_cambia_el_album()
    {
        using var b = new Boda();
        await b.Api().Upload("boda-album", Boda.Foto(), "Pepe", null);
        var id = await b.F.Db.AlbumPhotos.Select(p => p.Id).FirstAsync();
        var otro = b.Api();
        otro.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString())], "test"));
        Assert.IsType<NotFoundResult>(await otro.Mine(b.Inv.Id));
        Assert.IsType<NotFoundResult>(await otro.SetStatus(b.Inv.Id, id, new(AlbumPhotoStatus.Hidden)));
    }
}
