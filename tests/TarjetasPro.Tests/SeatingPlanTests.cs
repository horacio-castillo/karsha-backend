using TarjetasPro.Application.Invitations;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Tests;

/// <summary>El plano de mesas llega del navegador: se limpia antes de guardarse.</summary>
public class SeatingPlanTests
{
    private static readonly Guid G1 = Guid.NewGuid();
    private static readonly Guid G2 = Guid.NewGuid();
    private static HashSet<Guid> Guests => [G1];

    [Fact]
    public void Quita_formas_que_no_existen_y_acota_lugares_y_posicion()
    {
        var r = SeatingRules.Sanitize(new(
        [
            new("a", "Mesa 1", "round", 99, -50, 99999),
            new("b", "x", "triangulo", 4, 10, 10),
            new("c", "Escenario", "stage", 12, 500, 100),
        ], null), Guests);
        Assert.Equal(["a", "c"], r.Tables!.Select(t => t.Id));
        Assert.Equal(SeatingRules.MaxSeats, r.Tables![0].Seats);
        Assert.Equal(0, r.Tables[0].X);
        Assert.Equal(SeatingRules.MapH, r.Tables[0].Y);
        Assert.Equal(0, r.Tables[1].Seats); // el escenario no tiene lugares
    }

    [Fact]
    public void Solo_deja_asignar_invitados_de_la_invitacion_a_mesas_con_lugares()
    {
        var r = SeatingRules.Sanitize(new(
            [new("a", "Mesa 1", "round", 8), new("e", "Escenario", "stage")],
            new() { [G1.ToString()] = "a", [G2.ToString()] = "a", ["no-es-guid"] = "a" }), Guests);
        Assert.Equal([G1.ToString()], r.Assign!.Keys);

        var aEscenario = SeatingRules.Sanitize(new([new("e", "Escenario", "stage")], new() { [G1.ToString()] = "e" }), Guests);
        Assert.Empty(aEscenario.Assign!);

        var aMesaInexistente = SeatingRules.Sanitize(new([new("a", "Mesa 1", "round")], new() { [G1.ToString()] = "zzz" }), Guests);
        Assert.Empty(aMesaInexistente.Assign!);
    }

    [Fact]
    public void Ids_repetidos_o_raros_se_reemplazan_y_el_nombre_tiene_tope()
    {
        var r = SeatingRules.Sanitize(new(
        [
            new("a", new string('x', 100), "rect", 4),
            new("a", "Mesa 2", "rect", 4),
            new("<b>", "Mesa 3", "round", 4),
        ], null), Guests);
        Assert.Equal(3, r.Tables!.Select(t => t.Id).Distinct().Count());
        Assert.All(r.Tables!, t => Assert.Matches("^[a-zA-Z0-9_-]{1,16}$", t.Id!));
        Assert.Equal(40, r.Tables![0].Name!.Length);
    }

    [Fact]
    public void Tiene_tope_de_mesas()
    {
        var many = Enumerable.Range(0, 200).Select(i => new SeatTable($"m{i}", $"Mesa {i}", "round", 8)).ToList();
        Assert.Equal(SeatingRules.MaxTables, SeatingRules.Sanitize(new(many, null), Guests).Tables!.Count);
    }

    [Fact]
    public void Ida_y_vuelta_en_JSON_y_JSON_roto_da_plano_vacio()
    {
        var plan = SeatingRules.Sanitize(new([new("a", "Mesa 1", "round", 8, 100, 200)], new() { [G1.ToString()] = "a" }), Guests);
        var back = SeatingRules.Parse(SeatingRules.Serialize(plan));
        Assert.Equal("Mesa 1", back.Tables![0].Name);
        Assert.Equal("a", back.Assign![G1.ToString()]);
        Assert.Empty(SeatingRules.Parse("{no es json").Tables!);
        Assert.Empty(SeatingRules.Parse(null).Tables!);
    }

    [Fact]
    public void Cada_invitado_sentado_sabe_el_nombre_de_su_mesa()
    {
        var plan = new SeatingPlan(
            [new("e", "Escenario", "stage", 0), new("a", "Familia", "round", 8), new("b", "", "rect", 6)],
            new() { [G1.ToString()] = "a", [G2.ToString()] = "b", ["x"] = "e", ["y"] = "zzz" });
        var names = SeatingRules.TableNames(plan);
        Assert.Equal("Familia", names[G1.ToString()]);
        Assert.Equal("Mesa 2", names[G2.ToString()]); // sin nombre: toma su orden entre las mesas con lugares
        Assert.False(names.ContainsKey("x"));          // el escenario no es mesa
        Assert.False(names.ContainsKey("y"));          // mesa que no existe
        Assert.Empty(SeatingRules.TableNames(new SeatingPlan(null, null)));
    }

    [Theory]
    [InlineData(CardPlan.Sencilla, false)]
    [InlineData(CardPlan.Media, false)]
    [InlineData(CardPlan.Pro, true)]
    public void El_plano_es_del_plan_Pro(CardPlan plan, bool esperado) =>
        Assert.Equal(esperado, InvitationPlans.AllowsSeating(plan));
}
