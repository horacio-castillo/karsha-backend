using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Api.Controllers;
using TarjetasPro.Application.Invitations;
using TarjetasPro.Domain.Entities;
using TarjetasPro.Infrastructure.Payments;

namespace TarjetasPro.Tests;

/// <summary>Extras de la invitación: la mesa de regalos se paga aparte en Sencilla y Media, viene incluida en Pro y Premium; el álbum aún no se vende.</summary>
public class ExtrasTests
{
    [Theory]
    [InlineData(CardPlan.Sencilla, false)]
    [InlineData(CardPlan.Media, false)]
    [InlineData(CardPlan.Pro, true)]
    [InlineData(CardPlan.ProMax, true)]
    public void La_mesa_de_regalos_viene_incluida_desde_Pro(CardPlan plan, bool incluida)
    {
        Assert.Equal(incluida, InvitationExtras.IncludedIn(plan, InvitationExtras.Gifts));
        Assert.False(InvitationExtras.IncludedIn(plan, InvitationExtras.Album));
    }

    [Theory]
    [InlineData("registry", InvitationExtras.Gifts)]
    [InlineData("gifts", InvitationExtras.Gifts)]
    [InlineData("bank", null)]
    [InlineData("rsvp", null)]
    public void Solo_las_secciones_de_regalos_piden_el_extra(string type, string? extra) => Assert.Equal(extra, InvitationExtras.ForSection(type));

    private sealed class Boda : IDisposable
    {
        public Fixture F { get; } = new();
        public Invitation Inv { get; }

        public Boda(CardPlan plan = CardPlan.Sencilla)
        {
            F.Db.ProductSettings.Add(new ProductSetting { Key = InvitationExtras.Product, Name = "Extras", IsActive = true });
            F.Db.PlanSettings.Add(new PlanSetting { Product = InvitationExtras.Product, Code = InvitationExtras.Gifts, Name = "Mesa de regalos", PriceCents = 14900, IsActive = true });
            F.Db.PlanSettings.Add(new PlanSetting { Product = InvitationExtras.Product, Code = InvitationExtras.Album, Name = "Álbum digital", PriceCents = 29900, IsActive = false });
            var sections = new InvitationSections(null,
            [
                new("s1", "welcome", true, new() { ["title"] = "Bienvenidos" }),
                new("r1", SectionRules.RegistryType, true, new() { ["title"] = "Regalos" }, [new() { ["id"] = "cafetera", ["name"] = "Cafetera", ["price"] = "1450" }]),
            ]);
            Inv = new Invitation
            {
                UserId = F.UserId, TemplateId = F.TemplateId, Title = "Boda Ana y Luis", Slug = "boda-extras", Status = InvitationStatus.Published, Plan = plan,
                PaidAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddMonths(6), SectionsJson = SectionRules.Serialize(sections),
            };
            F.Db.Invitations.Add(Inv);
            F.Db.Guests.Add(new Guest { InvitationId = Inv.Id, Name = "Ana", Token = "tok-ana" });
            F.Db.SaveChanges();
        }

        public PublicInvitationsController Public() => new(F.Db) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } };

        /// <summary>Tipos de las secciones que ve un invitado.</summary>
        public async Task<string[]> SeccionesPublicas()
        {
            var value = Assert.IsAssignableFrom<ObjectResult>(await Public().Get("boda-extras", null)).Value;
            var json = JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return json.GetProperty("sections").GetProperty("sections").EnumerateArray().Select(x => x.GetProperty("type").GetString()!).ToArray();
        }

        public void Dispose() => F.Dispose();
    }

    [Fact]
    public async Task Sin_el_extra_la_mesa_de_regalos_no_se_publica_ni_se_puede_apartar()
    {
        using var b = new Boda();
        Assert.Equal(["welcome"], await b.SeccionesPublicas());
        Assert.IsType<NotFoundObjectResult>(await b.Public().Reserve("boda-extras", "cafetera", new("tok-ana")));
    }

    [Fact]
    public async Task En_Pro_viene_incluida_y_no_se_cobra()
    {
        using var b = new Boda(CardPlan.Pro);
        Assert.Equal(["welcome", "registry"], await b.SeccionesPublicas());
        var q = await b.F.Service().QuoteExtraAsync(b.F.UserId, b.Inv.Id, InvitationExtras.Gifts, null);
        Assert.NotNull(q.Error);
    }

    [Fact]
    public async Task Pagar_el_extra_lo_activa_sin_cambiar_plan_ni_vigencia()
    {
        using var b = new Boda();
        var svc = b.F.Service();
        var q = await svc.QuoteExtraAsync(b.F.UserId, b.Inv.Id, InvitationExtras.Gifts, null);
        Assert.Null(q.Error);
        Assert.Equal(14900, q.FinalCents);

        var expires = b.Inv.ExpiresAt;
        var res = await svc.CreateExtraCheckoutAsync(b.F.UserId, "c@test.mx", b.Inv.Id, InvitationExtras.Gifts);
        Assert.Null(res.Error);
        var pay = await b.F.Db.Payments.AsNoTracking().SingleAsync(p => p.Product == InvitationExtras.Product);
        Assert.Equal(InvitationExtras.Gifts, pay.Extra);
        Assert.Equal(b.Inv.Id, pay.CardId);

        b.F.Provider.Paid = true;
        var ok = await svc.ConfirmAsync(pay.Id, b.F.UserId);
        Assert.Equal(PaymentStatus.Paid, ok!.Status);
        // Confirmar dos veces (webhook + regreso del cliente) no duplica nada.
        await svc.ConfirmAsync(pay.Id, b.F.UserId);

        b.F.Db.ChangeTracker.Clear();
        Assert.Single(b.F.Db.InvitationExtras.Where(x => x.InvitationId == b.Inv.Id));
        var inv = await b.F.Db.Invitations.AsNoTracking().FirstAsync(i => i.Id == b.Inv.Id);
        Assert.Equal(CardPlan.Sencilla, inv.Plan);
        Assert.Equal(expires, inv.ExpiresAt);
        Assert.NotNull(b.F.ReloadPayment(pay.Id).ReceiptNumber);
        Assert.Equal(["welcome", "registry"], await b.SeccionesPublicas());

        // Ya lo tiene: no se vuelve a cobrar.
        Assert.NotNull((await svc.QuoteExtraAsync(b.F.UserId, b.Inv.Id, InvitationExtras.Gifts, null)).Error);
    }

    [Fact]
    public async Task El_album_no_se_vende_mientras_este_apagado_y_otro_usuario_no_puede_comprar()
    {
        using var b = new Boda();
        var svc = b.F.Service();
        Assert.Contains("muy pronto", (await svc.QuoteExtraAsync(b.F.UserId, b.Inv.Id, InvitationExtras.Album, null)).Error);
        Assert.NotNull((await svc.QuoteExtraAsync(Guid.NewGuid(), b.Inv.Id, InvitationExtras.Gifts, null)).Error);
        Assert.NotNull((await svc.QuoteExtraAsync(b.F.UserId, b.Inv.Id, "otro", null)).Error);
    }

    [Fact]
    public void Filtrar_quita_solo_las_secciones_del_extra_que_falta()
    {
        var s = new InvitationSections(null, [new("a", "welcome", true), new("b", "gifts", true), new("c", "bank", true)]);
        Assert.Equal(["welcome", "bank"], ExtraAccess.Filter(s, new HashSet<string>())!.Sections!.Select(x => x.Type));
        Assert.Equal(3, ExtraAccess.Filter(s, new HashSet<string> { InvitationExtras.Gifts })!.Sections!.Count);
    }

    [Fact]
    public async Task Los_precios_de_los_extras_se_ven_sin_sesion_y_el_apagado_no_esta_a_la_venta()
    {
        using var b = new Boda();
        var ctl = new PaymentsController(b.F.Service(), b.F.Db, Microsoft.Extensions.Options.Options.Create(new PaymentOptions { Currency = "mxn" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PaymentsController>.Instance);
        var ok = Assert.IsType<OkObjectResult>(await ctl.ExtrasPrices(default));
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value));
        var ex = doc.RootElement.GetProperty("extras").EnumerateArray().ToDictionary(e => e.GetProperty("key").GetString()!);
        Assert.Equal(14900, ex[InvitationExtras.Gifts].GetProperty("priceCents").GetInt32());
        Assert.True(ex[InvitationExtras.Gifts].GetProperty("onSale").GetBoolean());
        Assert.False(ex[InvitationExtras.Album].GetProperty("onSale").GetBoolean());
    }
}
