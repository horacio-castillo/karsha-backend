using System.Text.Json;
using System.Text.RegularExpressions;

namespace TarjetasPro.Application.Invitations;

/// <summary>
/// Una pieza del plano del salón: una mesa (redonda o rectangular) o un elemento sin lugares (escenario, pista de baile).
/// <paramref name="X"/> y <paramref name="Y"/> son el centro dentro de un plano virtual de <see cref="SeatingRules.MapW"/> × <see cref="SeatingRules.MapH"/>.
/// </summary>
public record SeatTable(string? Id, string? Name, string? Shape, int Seats = 8, double X = 0, double Y = 0);

/// <summary>Plano de mesas de la invitación: las piezas y a qué mesa se sentó cada invitado («Assign»: id del invitado → id de la mesa).</summary>
public record SeatingPlan(List<SeatTable>? Tables, Dictionary<string, string>? Assign);

public static partial class SeatingRules
{
    public const int MapW = 1000;
    public const int MapH = 640;
    public const int MaxTables = 60;
    public const int MaxSeats = 30;

    /// <summary>Formas con lugares y formas decorativas (sin lugares).</summary>
    public static readonly HashSet<string> SeatShapes = ["round", "rect"];
    public static readonly HashSet<string> DecoShapes = ["stage", "dance"];

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [GeneratedRegex("^[a-zA-Z0-9_-]{1,16}$")] private static partial Regex IdRx();

    public static bool IsSeatShape(string? shape) => shape is not null && SeatShapes.Contains(shape);

    /// <summary>
    /// Limpia lo que manda el navegador: formas conocidas, tamaños con tope, piezas dentro del plano
    /// y solo asignaciones de invitados de esta invitación a mesas que existen.
    /// </summary>
    public static SeatingPlan Sanitize(SeatingPlan? input, ISet<Guid> guestIds)
    {
        var tables = new List<SeatTable>();
        var ids = new HashSet<string>();
        foreach (var t in input?.Tables ?? [])
        {
            if (tables.Count >= MaxTables) break;
            if (t?.Shape is not { } shape || !(SeatShapes.Contains(shape) || DecoShapes.Contains(shape))) continue;
            var id = t.Id is { } i && IdRx().IsMatch(i) && ids.Add(i) ? i : NewId(ids);
            var seating = SeatShapes.Contains(shape);
            var name = (t.Name ?? "").Trim();
            if (name.Length > 40) name = name[..40];
            tables.Add(new SeatTable(id, name, shape, seating ? Math.Clamp(t.Seats, 1, MaxSeats) : 0, Clamp(t.X, MapW), Clamp(t.Y, MapH)));
        }

        var seatIds = tables.Where(t => t.Seats > 0).Select(t => t.Id!).ToHashSet();
        var assign = new Dictionary<string, string>();
        foreach (var (g, table) in input?.Assign ?? [])
        {
            if (Guid.TryParse(g, out var gid) && guestIds.Contains(gid) && table is not null && seatIds.Contains(table))
                assign[gid.ToString()] = table;
        }
        return new SeatingPlan(tables, assign);
    }

    public static string Serialize(SeatingPlan p) => JsonSerializer.Serialize(p, Json);

    public static SeatingPlan Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new SeatingPlan([], new());
        try { return JsonSerializer.Deserialize<SeatingPlan>(json, Json) ?? new SeatingPlan([], new()); }
        catch (JsonException) { return new SeatingPlan([], new()); }
    }

    /// <summary>Nombre de la mesa de cada invitado sentado (id del invitado → «Mesa 3»). Una mesa sin nombre se llama «Mesa N» según su orden.</summary>
    public static Dictionary<string, string> TableNames(SeatingPlan plan)
    {
        var names = new Dictionary<string, string>();
        var n = 0;
        foreach (var t in plan.Tables ?? [])
        {
            if (t.Seats <= 0 || t.Id is null) continue;
            n++;
            names[t.Id] = string.IsNullOrWhiteSpace(t.Name) ? $"Mesa {n}" : t.Name.Trim();
        }
        var result = new Dictionary<string, string>();
        foreach (var (guest, table) in plan.Assign ?? [])
            if (names.TryGetValue(table, out var name)) result[guest] = name;
        return result;
    }

    private static double Clamp(double v, int max) => double.IsFinite(v) ? Math.Round(Math.Clamp(v, 0, max), 1) : max / 2.0;

    private static string NewId(ISet<string> used)
    {
        string id;
        do { id = "t" + Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4)).ToLowerInvariant(); } while (!used.Add(id));
        return id;
    }
}
