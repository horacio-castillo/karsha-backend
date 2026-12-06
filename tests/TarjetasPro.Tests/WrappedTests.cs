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

/// <summary>Wrapped: se arma con momentos del catálogo y fotos del propio álbum; solo se ve publicado y con el extra activo.</summary>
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
        new("ella", "Sofía", "Andrés", "https://open.spotify.com/track/4uLU6hMCjMI75M1A2tKUQC", scenes, publish);

    [Fact]
    public async Task Sin_album_no_se_puede_crear()
    {
        using var b = new Boda(conAlbum: false);
        Assert.IsType<BadRequestObjectResult>(await b.Api().Create(b.Inv.Id, new("ella")));
    }

    [Fact]
    public async Task Se_crea_con_los_momentos_sugeridos_y_solo_acepta_fotos_del_album()
    {
        using var b = new Boda();
        var nuevo = Json(await b.Api().Create(b.Inv.Id, new("ella")));
        var id = nuevo.GetProperty("id").GetGuid();
        Assert.Equal(WrappedCatalog.Kits["boda"].Length, nuevo.GetProperty("scenes").GetArrayLength());
        var xv = Json(await b.Api().Create(b.Inv.Id, new("ella", "xv")));
        Assert.Contains(xv.GetProperty("scenes").EnumerateArray(), s => s.GetProperty("key").GetString() == "vals");

        // Foto de fuera del álbum, escondida, momento o fondo inventado: no.
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, new WrappedPick("inicio", ["https://otro.com/x.jpg"], null))));
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, new WrappedPick("inicio", ["/uploads/c.jpg"], null))));
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, new WrappedPick("bailazo", [], null))));
        Assert.IsType<BadRequestObjectResult>(await b.Api().Update(b.Inv.Id, id, Req(false, new WrappedPick("inicio", [], "neon"))));

        var ok = Json(await b.Api().Update(b.Inv.Id, id, Req(false, new WrappedPick("inicio", ["/uploads/a.jpg"], "rosa"), new WrappedPick("fotografos", [], null), new WrappedPick("gracias", ["/uploads/b.jpg"], null))));
        Assert.Equal(3, ok.GetProperty("scenes").GetArrayLength());
        // El podio no cuenta la foto escondida de Daniel.
        var podio = ok.GetProperty("podium");
        Assert.Equal(1, podio.GetArrayLength());
        Assert.Equal("Tía Mari", podio[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Solo_se_ve_publicado_y_otro_usuario_no_lo_toca()
    {
        using var b = new Boda();
        var nuevo = Json(await b.Api().Create(b.Inv.Id, new("el")));
        var id = nuevo.GetProperty("id").GetGuid();
        var token = nuevo.GetProperty("link").GetString()!.Split("/w/")[1];

        Assert.IsType<NotFoundResult>(await b.Api().Public(token));
        await b.Api().Update(b.Inv.Id, id, Req(true, new WrappedPick("inicio", ["/uploads/a.jpg"], null), new WrappedPick("gracias", [], null)));
        var pub = Json(await b.Api().Public(token));
        Assert.Equal("Andrés", pub.GetProperty("partner").GetString());
        Assert.Equal(2, pub.GetProperty("scenes").GetArrayLength());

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
