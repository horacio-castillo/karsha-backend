using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TarjetasPro.Api.Controllers;
using TarjetasPro.Application.Invitations;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Tests;

/// <summary>Lista de regalos: los invitados apartan regalos y avisan aportaciones; los anfitriones confirman lo recibido.</summary>
public class GiftRegistryTests
{
    private static Section Registry(params Dictionary<string, string>[] items) =>
        new("r1", SectionRules.RegistryType, true, new() { ["title"] = "Lista de regalos" }, items.ToList());

    [Fact]
    public void Cada_renglon_recibe_un_id_estable_y_se_respeta_el_que_ya_trae()
    {
        var clean = SectionRules.Sanitize(new(null,
        [
            Registry(
                new() { ["id"] = "vajilla1", ["name"] = "Vajilla" },
                new() { ["id"] = "vajilla1", ["name"] = "Repetido" },
                new() { ["id"] = "<x>", ["name"] = "Raro" },
                new() { ["name"] = "Sin id" }),
        ]));
        var ids = clean.Sections![0].Items!.Select(i => i["id"]).ToList();
        Assert.Equal("vajilla1", ids[0]);
        Assert.Equal(4, ids.Distinct().Count());
        Assert.All(ids, id => Assert.Matches("^[a-zA-Z0-9_-]{1,24}$", id));
    }

    [Theory]
    [InlineData("$2,890", 289000)]
    [InlineData("2890.50", 289050)]
    [InlineData("30 000", 3000000)]
    [InlineData("", null)]
    [InlineData("gratis", null)]
    [InlineData("0", null)]
    public void Lee_precios_en_pesos(string raw, int? cents) => Assert.Equal(cents, SectionRules.ParsePesos(raw));

    [Fact]
    public void Solo_cuentan_renglones_con_nombre_de_listas_visibles()
    {
        var s = new InvitationSections(null,
        [
            Registry(new() { ["id"] = "a", ["name"] = "Cafetera", ["price"] = "1450" }, new() { ["id"] = "b", ["name"] = "Luna de miel", ["kind"] = "Fondo", ["price"] = "30000" }, new() { ["id"] = "c" }),
            new("r2", SectionRules.RegistryType, false, null, [new() { ["id"] = "d", ["name"] = "Oculto" }]),
        ]);
        var items = SectionRules.RegistryItems(s);
        Assert.Equal(["a", "b"], items.Select(i => i.Id));
        Assert.False(items[0].IsFund);
        Assert.True(items[1].IsFund);
        Assert.Equal(3_000_000, items[1].AmountCents);
    }

    private sealed class Evento : IDisposable
    {
        public Fixture F { get; } = new();
        public Invitation Inv { get; }
        public Guest Ana { get; }
        public Guest Beto { get; }

        public Evento()
        {
            var sections = new InvitationSections(null,
            [
                Registry(new() { ["id"] = "cafetera", ["name"] = "Cafetera", ["price"] = "1450" },
                         new() { ["id"] = "luna", ["name"] = "Luna de miel", ["kind"] = SectionRules.FundKind, ["price"] = "30000" }),
            ]);
            Inv = new Invitation
            {
                UserId = F.UserId, TemplateId = F.TemplateId, Title = "Boda", Slug = "boda-regalos", Status = InvitationStatus.Published, Plan = CardPlan.Pro,
                PaidAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddMonths(6), SectionsJson = SectionRules.Serialize(sections),
            };
            Ana = new Guest { InvitationId = Inv.Id, Name = "Ana", Token = "tok-ana" };
            Beto = new Guest { InvitationId = Inv.Id, Name = "Beto", Token = "tok-beto" };
            F.Db.Invitations.Add(Inv);
            F.Db.Guests.AddRange(Ana, Beto);
            F.Db.SaveChanges();
        }

        public PublicInvitationsController Public() => new(F.Db);

        public InvitationsController Owner() => new(F.Db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", F.UserId.ToString())], "test")) },
            },
        };

        public void Dispose() => F.Dispose();
    }

    /// <summary>Estado del renglón tal como lo ve el invitado (la respuesta es un objeto anónimo: se lee como JSON).</summary>
    private static JsonElement State(IActionResult res, string itemId)
    {
        var value = Assert.IsAssignableFrom<ObjectResult>(res).Value;
        var json = JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return json.GetProperty("gifts").EnumerateArray().First(g => g.GetProperty("itemId").GetString() == itemId);
    }

    [Fact]
    public async Task Un_regalo_apartado_ya_no_lo_puede_apartar_otro_y_no_se_dice_quien()
    {
        using var e = new Evento();
        var ana = await e.Public().Reserve("boda-regalos", "cafetera", new("tok-ana"));
        Assert.True(State(ana, "cafetera").GetProperty("mine").GetBoolean());

        var beto = await e.Public().Reserve("boda-regalos", "cafetera", new("tok-beto"));
        Assert.IsType<ConflictObjectResult>(beto);
        var visto = State(beto, "cafetera");
        Assert.True(visto.GetProperty("reserved").GetBoolean());
        Assert.False(visto.GetProperty("mine").GetBoolean());

        // Ana lo suelta y Beto ya puede apartarlo.
        await e.Public().Unreserve("boda-regalos", "cafetera", "tok-ana");
        Assert.IsType<OkObjectResult>(await e.Public().Reserve("boda-regalos", "cafetera", new("tok-beto")));
    }

    [Fact]
    public async Task Sin_enlace_personal_o_con_otro_tipo_de_renglon_no_se_puede()
    {
        using var e = new Evento();
        Assert.IsType<BadRequestObjectResult>(await e.Public().Reserve("boda-regalos", "cafetera", new(null)));
        Assert.IsType<NotFoundResult>(await e.Public().Reserve("boda-regalos", "cafetera", new("no-existe")));
        Assert.IsType<NotFoundObjectResult>(await e.Public().Reserve("boda-regalos", "borrado", new("tok-ana")));
        Assert.IsType<BadRequestObjectResult>(await e.Public().Reserve("boda-regalos", "luna", new("tok-ana")));
        Assert.IsType<BadRequestObjectResult>(await e.Public().Contribute("boda-regalos", "cafetera", new("tok-ana", 500)));
        Assert.IsType<BadRequestObjectResult>(await e.Public().Contribute("boda-regalos", "luna", new("tok-ana", 0)));
    }

    [Fact]
    public async Task La_barra_solo_sube_con_lo_que_los_anfitriones_marcan_como_recibido()
    {
        using var e = new Evento();
        var aviso = await e.Public().Contribute("boda-regalos", "luna", new("tok-ana", 500, "Para el hotel"));
        var s = State(aviso, "luna");
        Assert.Equal(0, s.GetProperty("raisedCents").GetInt32());
        Assert.Equal(50_000, s.GetProperty("myPendingCents").GetInt32());

        var claim = e.F.Db.GiftClaims.Single();
        Assert.IsType<NoContentResult>(await e.Owner().GiftReceived(e.Inv.Id, claim.Id, new(true)));

        var despues = await e.Public().Contribute("boda-regalos", "luna", new("tok-beto", 1000));
        var b = State(despues, "luna");
        Assert.Equal(50_000, b.GetProperty("raisedCents").GetInt32());
        Assert.Equal(100_000, b.GetProperty("myPendingCents").GetInt32());
        Assert.Equal(1, b.GetProperty("givers").GetInt32());
    }

    [Fact]
    public async Task Hay_tope_de_avisos_por_invitado()
    {
        using var e = new Evento();
        for (var i = 0; i < GiftClaim.MaxNoticesPerGuest; i++)
            Assert.IsType<OkObjectResult>(await e.Public().Contribute("boda-regalos", "luna", new("tok-ana", 100)));
        Assert.IsType<BadRequestObjectResult>(await e.Public().Contribute("boda-regalos", "luna", new("tok-ana", 100)));
    }

    [Fact]
    public async Task Los_anfitriones_ven_quien_aparto_y_pueden_liberar()
    {
        using var e = new Evento();
        await e.Public().Reserve("boda-regalos", "cafetera", new("tok-ana"));
        var res = Assert.IsType<OkObjectResult>(await e.Owner().Gifts(e.Inv.Id));
        var json = JsonSerializer.SerializeToElement(res.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var cafetera = json.GetProperty("items").EnumerateArray().First(i => i.GetProperty("id").GetString() == "cafetera");
        Assert.Equal("Ana", cafetera.GetProperty("reservedBy").GetProperty("guest").GetString());
        Assert.Equal(1, json.GetProperty("totals").GetProperty("reserved").GetInt32());

        var claim = e.F.Db.GiftClaims.Single();
        Assert.IsType<NoContentResult>(await e.Owner().DeleteGiftClaim(e.Inv.Id, claim.Id));
        Assert.Empty(e.F.Db.GiftClaims);
    }
}
