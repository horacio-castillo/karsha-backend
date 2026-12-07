using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TarjetasPro.Infrastructure.Auth;
using TarjetasPro.Api.Controllers;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Tests;

/// <summary>Wrapped: uno por evento, armado con las fotos del álbum sobre una base fija; solo se ve publicado y con el extra activo.</summary>
public class WrappedTests
{
    private sealed class Boda : IDisposable
    {
        public Fixture F { get; } = new();
        public Invitation Inv { get; }

        public Boda(bool conAlbum = true)
        {
            Inv = new Invitation { UserId = F.UserId, TemplateId = F.TemplateId, Title = "Boda Sofía y Andrés", Slug = "boda-w", Status = InvitationStatus.Published, PaidAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddMonths(6) };
            F.Db.Invitations.Add(Inv);
            if (conAlbum) F.Db.InvitationExtras.Add(new InvitationExtra { InvitationId = Inv.Id, Key = InvitationExtras.Album });
            F.Db.AlbumPhotos.AddRange(
                new AlbumPhoto { InvitationId = Inv.Id, Url = "/uploads/a.jpg", GuestName = "Tía Mari", Status = AlbumPhotoStatus.Approved },
                new AlbumPhoto { InvitationId = Inv.Id, Url = "/uploads/b.jpg", GuestName = "Tía Mari", Status = AlbumPhotoStatus.Pending },
                new AlbumPhoto { InvitationId = Inv.Id, Url = "/uploads/c.jpg", GuestName = "Daniel", Status = AlbumPhotoStatus.Hidden });
            F.Db.SaveChanges();
        }

        public WrappedController Api(Guid? user = null) => new(F.Db, new ConfigurationBuilder().Build())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", (user ?? F.UserId).ToString())], "test")) },
            },
        };

        public void Dispose() => F.Dispose();
    }

    private static JsonElement Json(IActionResult r) =>
        JsonSerializer.SerializeToElement(Assert.IsAssignableFrom<ObjectResult>(r).Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static WrappedUpdateRequest Req(bool publish, params WrappedPick[] scenes) =>
        new("Sofía y Andrés", "https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC", scenes, publish);

    /// <summary>La base fija con escenas libres en medio.</summary>
    private static WrappedPick[] Base(params WrappedPick[] middle) =>
    [
        new("inicio", ["/uploads/a.jpg"], null), new("tres-fotos", ["/uploads/a.jpg"], null), new("unieron", [], null),
        .. middle,
        new("fotografos", [], null), new("gracias", ["/uploads/b.jpg"], null),
    ];

    [Fact]
    public async Task Sin_album_no_se_puede_crear()
    {
        using var b = new Boda(conAlbum: false);
        Assert.IsType<BadRequestObjectResult>(await b.Api().Create(b.Inv.Id, new()));
    }

    [Fact]
    public async Task Se_arma_con_las_fotos_favoritas_primero_y_es_uno_por_evento()
    {
        using var b = new Boda();
        var fav = new AlbumPhoto { InvitationId = b.Inv.Id, Url = "/uploads/fav.jpg", GuestName = "Daniel", Status = AlbumPhotoStatus.Approved, IsFavorite = true, CreatedAt = DateTime.UtcNow.AddHours(2) };
        b.F.Db.AlbumPhotos.Add(fav);
        b.F.Db.SaveChanges();

        var nuevo = Json(await b.Api().Create(b.Inv.Id, new("xv")));
        var keys = nuevo.GetProperty("scenes").EnumerateArray().Select(s => s.GetProperty("key").GetString()).ToArray();
        Assert.Equal(["inicio", "tres-fotos", "tu-noche", "fotografos", "gracias"], keys);
        Assert.Equal("/uploads/fav.jpg", nuevo.GetProperty("scenes")[0].GetProperty("photos")[0].GetString());

        // Un solo Wrapped por evento: pedirlo otra vez regresa el mismo.
        var otra = Json(await b.Api().Create(b.Inv.Id, new("boda")));
        Assert.Equal(nuevo.GetProperty("id").GetGuid(), otra.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Sin_fotos_aprobadas_no_se_arma()
    {
        using var b = new Boda();
        b.F.Db.AlbumPhotos.RemoveRange(b.F.Db.AlbumPhotos.Where(p => p.Status == AlbumPhotoStatus.Approved));
        b.F.Db.SaveChanges();
        Assert.IsType<BadRequestObjectResult>(await b.Api().Create(b.Inv.Id, new()));
    }

    [Fact]
    public void Con_muchas_fotos_agrega_escenas_libres_con_frase()
    {
        var pool = Enumerable.Range(0, 12).Select(i => $"/uploads/{i}.jpg").ToList();
        var s = WrappedController.Starter("boda", pool);
        Assert.Equal(["inicio", "tres-fotos", "unieron", "propio", "propio", "propio", "fotografos", "gracias"], s.Select(x => x.Key).ToArray());
        Assert.All(s.Where(x => x.Key == "propio"), x => Assert.False(string.IsNullOrWhiteSpace(x.Text)));
        // Con una sola foto, la base se llena repitiéndola: nunca queda coja.
        var una = WrappedController.Starter("boda", ["/uploads/x.jpg"]);
        Assert.Equal(5, una.Count);
        Assert.All(una.Where(x => x.Key != "fotografos"), x => Assert.Single(x.Photos!));
    }

    [Fact]
    public async Task La_base_no_se_quita_ni_se_mueve_y_solo_acepta_fotos_del_album()
    {
        using var b = new Boda();
        var id = Json(await b.Api().Create(b.Inv.Id, new())).GetProperty("id").GetGuid();

        // Quitar o mover la base: no.
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, new WrappedPick("inicio", ["/uploads/a.jpg"], null), new WrappedPick("gracias", [], null))));
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, Base().Reverse().ToArray())));
        // Foto de fuera del álbum, escondida, escena o fondo inventado, frase larga: no.
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, Base(new WrappedPick("propio", ["https://otro.com/x.jpg"], null, "Hola")))));
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, Base(new WrappedPick("propio", ["/uploads/c.jpg"], null, "Hola")))));
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, Base(new WrappedPick("bailazo", [], null)))));
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, Base(new WrappedPick("propio", [], "neon", "Hola")))));
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, Base(new WrappedPick("propio", ["/uploads/a.jpg"], null, new string('x', 91))))));

        var ok = Json(await b.Api().Update(b.Inv.Id, id, Req(false, Base(new WrappedPick("propio", ["/uploads/a.jpg"], "rosa", "El primer\n*baile*")))));
        Assert.Equal(6, ok.GetProperty("scenes").GetArrayLength());
        Assert.Equal("El primer\n*baile*", ok.GetProperty("scenes")[3].GetProperty("text").GetString());
        // El podio no cuenta la foto escondida de Daniel.
        var podio = ok.GetProperty("podium");
        Assert.Equal(1, podio.GetArrayLength());
        Assert.Equal("Tía Mari", podio[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Solo_se_ve_publicado_y_otro_usuario_no_lo_toca()
    {
        using var b = new Boda();
        var nuevo = Json(await b.Api().Create(b.Inv.Id, new()));
        var id = nuevo.GetProperty("id").GetGuid();
        var token = nuevo.GetProperty("link").GetString()!.Split("/w/")[1];

        Assert.IsType<NotFoundResult>(await b.Api().Public(token));
        await b.Api().Update(b.Inv.Id, id, Req(true, Base()));
        var pub = Json(await b.Api().Public(token));
        Assert.Equal(5, pub.GetProperty("scenes").GetArrayLength());
        // La lluvia de recuerdos solo usa fotos aprobadas (ni por revisar ni escondidas).
        Assert.Equal(["/uploads/a.jpg"], pub.GetProperty("album").EnumerateArray().Select(x => x.GetString()).ToArray());

        var otro = b.Api(Guid.NewGuid());
        Assert.IsType<NotFoundResult>(await otro.Get(b.Inv.Id, id));
        Assert.IsType<NotFoundResult>(await otro.Delete(b.Inv.Id, id));
    }

    [Fact]
    public async Task El_aviso_de_armar_el_Wrapped_sale_una_vez_el_dia_despues_y_solo_con_album()
    {
        using var b = new Boda();
        var sinAlbum = new Invitation { UserId = b.F.UserId, TemplateId = b.F.TemplateId, Title = "XV sin álbum", Slug = "xv-sin", Status = InvitationStatus.Published, EventDate = DateTime.UtcNow.AddDays(-1) };
        var futuro = new Invitation { UserId = b.F.UserId, TemplateId = b.F.TemplateId, Title = "Boda futura", Slug = "boda-futura", Status = InvitationStatus.Published, EventDate = DateTime.UtcNow.AddDays(10) };
        b.F.Db.Invitations.AddRange(sinAlbum, futuro);
        b.F.Db.InvitationExtras.Add(new InvitationExtra { InvitationId = futuro.Id, Key = InvitationExtras.Album });
        b.F.Db.Invitations.Attach(b.Inv).Entity.EventDate = DateTime.UtcNow.AddDays(-1);
        b.F.Db.SaveChanges();

        var scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        var syslog = new TarjetasPro.Infrastructure.Logging.SystemLogger(scopes, NullLogger<TarjetasPro.Infrastructure.Logging.SystemLogger>.Instance);
        var notify = new NotificationService(b.F.Db, new NoEmail(), new ConfigurationBuilder().Build(), NullLogger<NotificationService>.Instance, syslog);
        await notify.WrappedNoticesAsync(DateTime.UtcNow);

        b.F.Db.ChangeTracker.Clear();
        var at = (await b.F.Db.Invitations.AsNoTracking().FirstAsync(i => i.Id == b.Inv.Id)).WrappedNoticeAt;
        Assert.NotNull(at);
        Assert.Null((await b.F.Db.Invitations.AsNoTracking().FirstAsync(i => i.Id == sinAlbum.Id)).WrappedNoticeAt);
        Assert.Null((await b.F.Db.Invitations.AsNoTracking().FirstAsync(i => i.Id == futuro.Id)).WrappedNoticeAt);

        // Una segunda vuelta no lo repite.
        await notify.WrappedNoticesAsync(DateTime.UtcNow.AddHours(1));
        b.F.Db.ChangeTracker.Clear();
        Assert.Equal(at, (await b.F.Db.Invitations.AsNoTracking().FirstAsync(i => i.Id == b.Inv.Id)).WrappedNoticeAt);
    }
}
