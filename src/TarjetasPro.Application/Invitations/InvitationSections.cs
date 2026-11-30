using System.Text.Json;
using System.Text.RegularExpressions;

namespace TarjetasPro.Application.Invitations;

/// <summary>
/// Secciones de una invitación (estilo «página de evento»): cuenta regresiva, lugares, itinerario, regalos…
/// Se guardan como JSON en la invitación y las dibuja el front (texto siempre escapado).
/// Cada sección tiene campos sueltos (<see cref="Section.Fields"/>) y, si aplica, una lista de renglones (<see cref="Section.Items"/>).
/// </summary>
public record Section(string? Id, string? Type, bool Visible = true, Dictionary<string, string>? Fields = null, List<Dictionary<string, string>>? Items = null);

/// <summary>Colores y letra de las secciones (claves de las paletas y fuentes que ofrece el front).</summary>
public record SectionsTheme(string? Palette = null, string? Font = null);

/// <param name="Cover">Portada «rápida»: Type = clave del diseño (p. ej. «cumple-globos») y Fields = nombres, fecha, foto… Si existe, sustituye a la plantilla o al lienzo arriba de las secciones.</param>
public record InvitationSections(SectionsTheme? Theme, List<Section>? Sections, Section? Cover = null);

public static partial class SectionRules
{
    /// <summary>Tipos de sección que existen. Agregar uno nuevo aquí y en el catálogo del front.</summary>
    public static readonly HashSet<string> Types =
    [
        "welcome", "countdown", "places", "schedule", "dresscode", "gifts", "bank", "lodging", "gallery", "song", "video",
        "padrinos", "parents", "quote", "story", "faq", "hashtag", "notes", "rsvp", "contact", "calendar", "transport", "menu", "thanks",
    ];

    public const int MaxSections = 30;
    public const int MaxItems = 40;
    public const int MaxFields = 12;
    public const int MaxText = 1000;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [GeneratedRegex("^[a-z][a-zA-Z0-9]{0,23}$")] private static partial Regex KeyRx();
    [GeneratedRegex("^[a-z0-9-]{1,24}$")] private static partial Regex ThemeRx();
    [GeneratedRegex("^[a-zA-Z0-9_-]{1,24}$")] private static partial Regex IdRx();

    /// <summary>Limpia lo que manda el navegador: tipos conocidos, tamaños con tope y enlaces seguros.</summary>
    public static InvitationSections Sanitize(InvitationSections? input)
    {
        var theme = input?.Theme;
        var cleanTheme = new SectionsTheme(
            theme?.Palette is { } p && ThemeRx().IsMatch(p) ? p : null,
            theme?.Font is { } f && ThemeRx().IsMatch(f) ? f : null);

        var list = new List<Section>();
        var ids = new HashSet<string>();
        foreach (var s in input?.Sections ?? [])
        {
            if (list.Count >= MaxSections) break;
            if (s?.Type is not { } type || !Types.Contains(type)) continue;
            var id = s.Id is { } i && IdRx().IsMatch(i) && ids.Add(i) ? i : NewId(ids);
            var items = (s.Items ?? []).Take(MaxItems).Select(CleanFields).Where(d => d.Count > 0).ToList();
            list.Add(new Section(id, type, s.Visible, CleanFields(s.Fields), items));
        }
        var cover = input?.Cover is { Type: { } style } c && ThemeRx().IsMatch(style) ? new Section("cover", style, true, CleanFields(c.Fields)) : null;
        return new InvitationSections(cleanTheme, list, cover);
    }

    public static string Serialize(InvitationSections s) => JsonSerializer.Serialize(s, Json);

    public static InvitationSections? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<InvitationSections>(json, Json); }
        catch (JsonException) { return null; }
    }

    private static Dictionary<string, string> CleanFields(Dictionary<string, string>? fields)
    {
        var o = new Dictionary<string, string>();
        foreach (var (k, raw) in fields ?? [])
        {
            if (o.Count >= MaxFields) break;
            if (!KeyRx().IsMatch(k) || raw is null) continue;
            var v = raw.Trim();
            if (v.Length == 0) continue;
            if (v.Length > MaxText) v = v[..MaxText];
            if (IsLinkKey(k) && !SafeLink(v)) continue;
            o[k] = v;
        }
        return o;
    }

    /// <summary>Campos que se usan como enlace o imagen: «url», «map», «link», «photo»… (y variantes como «mapUrl»).</summary>
    public static bool IsLinkKey(string k) =>
        k is "url" or "map" or "link" or "photo" or "img" || k.EndsWith("Url", StringComparison.Ordinal) || k.EndsWith("Link", StringComparison.Ordinal);

    /// <summary>Solo http(s), tel:, mailto: o archivos subidos a KARSHA («/uploads/…»). Nada de javascript: ni data:.</summary>
    public static bool SafeLink(string v)
    {
        if (v.StartsWith("/uploads/", StringComparison.Ordinal) && !v.Contains("..")) return true;
        if (v.StartsWith("tel:", StringComparison.OrdinalIgnoreCase) || v.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return v.Length < 200;
        return Uri.TryCreate(v, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp);
    }

    private static string NewId(HashSet<string> taken)
    {
        string id;
        do id = Convert.ToHexString(Guid.NewGuid().ToByteArray())[..8].ToLowerInvariant(); while (!taken.Add(id));
        return id;
    }
}
