using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TarjetasPro.Application.Auth;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Auth;

namespace TarjetasPro.Tests;

/// <summary>Correo que anota lo que se manda, para comprobar los avisos de vencimiento.</summary>
public class CapturingEmail : IEmailSender
{
    public List<string> Subjects { get; } = [];
    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default) { Subjects.Add(subject); return Task.CompletedTask; }
}

/// <summary>Las invitaciones avisan antes de vencer y al vencer, una sola vez por vencimiento (igual que las tarjetas).</summary>
public class InvitacionAvisosTests
{
    private static (NotificationService notify, CapturingEmail mail) Build(Fixture f)
    {
        var scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        var syslog = new TarjetasPro.Infrastructure.Logging.SystemLogger(scopes, NullLogger<TarjetasPro.Infrastructure.Logging.SystemLogger>.Instance);
        var mail = new CapturingEmail();
        return (new NotificationService(f.Db, mail, new ConfigurationBuilder().Build(), NullLogger<NotificationService>.Instance, syslog), mail);
    }

    private static Invitation Inv(Fixture f, InvitationStatus status, DateTime expires)
    {
        var i = new Invitation { UserId = f.UserId, TemplateId = f.TemplateId, Title = "Boda", Slug = "b" + Guid.NewGuid().ToString("N")[..8], Status = status, PaidAt = DateTime.UtcNow.AddDays(-300), ExpiresAt = expires };
        f.Db.Invitations.Add(i);
        f.Db.SaveChanges();
        return i;
    }

    [Fact]
    public async Task Avisa_una_vez_antes_de_vencer()
    {
        using var f = new Fixture();
        var (notify, mail) = Build(f);
        Inv(f, InvitationStatus.Published, DateTime.UtcNow.AddDays(3));
        await notify.ExpiryNoticesAsync();
        await notify.ExpiryNoticesAsync();
        var s = Assert.Single(mail.Subjects);
        Assert.Contains("invitación se cierra en", s);
    }

    [Fact]
    public async Task Avisa_una_vez_al_vencer()
    {
        using var f = new Fixture();
        var (notify, mail) = Build(f);
        Inv(f, InvitationStatus.Closed, DateTime.UtcNow.AddHours(-2));
        await notify.ExpiryNoticesAsync();
        await notify.ExpiryNoticesAsync();
        var s = Assert.Single(mail.Subjects);
        Assert.Contains("invitación se cerró", s);
    }

    [Fact]
    public async Task Las_muy_viejas_se_marcan_sin_mandar_nada()
    {
        using var f = new Fixture();
        var (notify, mail) = Build(f);
        var i = Inv(f, InvitationStatus.Closed, DateTime.UtcNow.AddDays(-40));
        await notify.ExpiryNoticesAsync();
        Assert.Empty(mail.Subjects);
        f.Db.ChangeTracker.Clear();
        Assert.NotNull((await f.Db.Invitations.AsNoTracking().FirstAsync(x => x.Id == i.Id)).ExpiredNoticeFor);
    }

    [Fact]
    public async Task Las_pausadas_no_avisan()
    {
        using var f = new Fixture();
        var (notify, mail) = Build(f);
        Inv(f, InvitationStatus.Draft, DateTime.UtcNow.AddDays(2));
        await notify.ExpiryNoticesAsync();
        Assert.Empty(mail.Subjects);
    }
}
