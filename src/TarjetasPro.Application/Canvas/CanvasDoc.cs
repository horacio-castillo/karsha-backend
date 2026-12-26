using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TarjetasPro.Application.Templates;

namespace TarjetasPro.Application.Canvas;

/// <summary>Un elemento del lienzo (plan Pro Max). Medidas en puntos sobre un lienzo de 390 de ancho.</summary>
public record CanvasEl(
    string Id, string Type, double X, double Y, double W, double H, double Rot = 0,
    string? Text = null, string? Src = null, string? Kind = null, string? Value = null,
    string? Color = null, string? Fill = null, double Size = 16, int Weight = 400, string Align = "left",
    string? Font = null, double Radius = 0, double Opacity = 1, bool Italic = false, string? Shape = null,
    string? Icon = null, double Spacing = 0, double Line = 0, string? Shadow = null, bool Locked = false, bool Hidden = false, string? Mask = null, string? Fx = null, string? Anim = null, string? Sticker = null, double StickerW = 0,
    double ImgZoom = 1, double ImgX = 50, double ImgY = 50, string? ImgFit = null, string? Lada = null, string? Gid = null, bool Overlap = false,
    double Bw = 0, string? Bc = null, double Blur = 0, string? Fill2 = null,
    string? Over = null, string? OverDir = null, double OverAmt = 0.7, string? Filter = null,
    List<string>? Srcs = null, double ImgDx = 0, double ImgDy = 0);

/// <summary>Una página extra del menú de TV (la primera es el propio <see cref="CanvasDoc"/>).
/// Secs: cuánto dura en pantalla; 0 = lo que diga el enlace de la TV.</summary>
public record CanvasPage(string Bg, string? BgImage, List<CanvasEl> Els, string? Bg2 = null, double Angle = 180, double Secs = 0);

/// <summary>Width: 390 (celular, alto libre) o 1280 (pantalla de TV 16:9, alto fijo de 720).
/// Pages: páginas 2, 3… del menú de TV, que la pantalla rota con transición. Secs: duración de la página 1.</summary>
public record CanvasDoc(double Height, string Bg, string? BgImage, List<CanvasEl> Els, string? Bg2 = null, double Angle = 180, string? CartMsg = null, double Width = 390,
    double Secs = 0, List<CanvasPage>? Pages = null);

/// <summary>Código de la plantilla interna que usan todas las tarjetas de lienzo.</summary>
public static class CanvasTemplate
{
    public const string Code = "lienzo-libre";
}

public static partial class CanvasRules
{
    public const double Width = 390;
    /// <summary>Lienzo para pantallas (menú en TV): 1280×720, siempre 16:9.</summary>
    public const double TvWidth = 1280, TvHeight = 720;
    public static bool IsTv(CanvasDoc d) => d.Width >= TvWidth;
    public const int MaxElements = 250;
    /// <summary>Páginas que puede tener un menú de TV (contando la primera).</summary>
    public const int MaxPages = 8;
    public const double MinSecs = 3, MaxSecs = 120;

    /// <summary>Todas las páginas del lienzo, empezando por la principal.</summary>
    public static List<CanvasPage> AllPages(CanvasDoc d) =>
        [new CanvasPage(d.Bg, d.BgImage, d.Els, d.Bg2, d.Angle, d.Secs), .. d.Pages ?? []];
    public static readonly string[] Types = ["text", "image", "button", "shape", "icon", "carousel"];
    /// <summary>Fotos que puede llevar un carrusel (se elige en el editor). Un hueco sin foto va como texto vacío.</summary>
    public static readonly int[] CarouselSizes = [3, 5];
    public static readonly string[] Shadows = ["soft", "strong", "glow"];
    /// <summary>Efectos de texto y animaciones de entrada permitidos.</summary>
    public static readonly string[] TextFx = ["outline", "hard"];
    public static readonly string[] Anims = ["up", "fade", "zoom", "slide", "type", "bounce"];
    /// <summary>Íconos del editor: nombre → trazos SVG (24x24, línea). Solo estos se aceptan; el usuario nunca manda SVG.</summary>
    public static readonly IReadOnlyDictionary<string, string> Icons = new Dictionary<string, string>
    {
        ["telefono"] = "M22 16.9v3a2 2 0 0 1-2.2 2 19.8 19.8 0 0 1-8.6-3.1 19.5 19.5 0 0 1-6-6A19.8 19.8 0 0 1 2.1 4.2 2 2 0 0 1 4.1 2h3a2 2 0 0 1 2 1.7c.1 1 .4 1.9.7 2.8a2 2 0 0 1-.5 2.1L8.1 9.9a16 16 0 0 0 6 6l1.3-1.3a2 2 0 0 1 2.1-.4c.9.3 1.8.6 2.8.7a2 2 0 0 1 1.7 2z",
        ["whatsapp"] = "M21 11.5a8.4 8.4 0 0 1-12.4 7.4L3 20.5l1.6-5.4A8.4 8.4 0 1 1 21 11.5z",
        ["correo"] = "M4 4h16a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM22 6l-10 7L2 6",
        ["mapa"] = "M12 22s8-6.2 8-12a8 8 0 1 0-16 0c0 5.8 8 12 8 12zM12 7a3 3 0 1 1 0 6 3 3 0 0 1 0-6z",
        ["web"] = "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zM2 12h20M12 2a15 15 0 0 1 0 20M12 2a15 15 0 0 0 0 20",
        ["instagram"] = "M7 2h10a5 5 0 0 1 5 5v10a5 5 0 0 1-5 5H7a5 5 0 0 1-5-5V7a5 5 0 0 1 5-5zM12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM17.5 6.5h.01",
        ["facebook"] = "M18 2h-3a5 5 0 0 0-5 5v3H7v4h3v8h4v-8h3l1-4h-4V7a1 1 0 0 1 1-1h3z",
        ["linkedin"] = "M16 8a6 6 0 0 1 6 6v7h-4v-7a2 2 0 0 0-4 0v7h-4v-7a6 6 0 0 1 6-6zM2 9h4v12H2zM4 2a2 2 0 1 1 0 4 2 2 0 0 1 0-4z",
        ["youtube"] = "M22.5 7.2a3 3 0 0 0-2.1-2.1C18.5 4.6 12 4.6 12 4.6s-6.5 0-8.4.5A3 3 0 0 0 1.5 7.2 31 31 0 0 0 1 12a31 31 0 0 0 .5 4.8 3 3 0 0 0 2.1 2.1c1.9.5 8.4.5 8.4.5s6.5 0 8.4-.5a3 3 0 0 0 2.1-2.1A31 31 0 0 0 23 12a31 31 0 0 0-.5-4.8zM10 15V9l5.2 3z",
        ["tiktok"] = "M16 3a5 5 0 0 0 5 5v4a9 9 0 0 1-5-1.5V16a6 6 0 1 1-6-6v4a2 2 0 1 0 2 2V3z",
        ["estrella"] = "M12 2l3.1 6.3 6.9 1-5 4.9 1.2 6.8L12 17.8 5.8 21l1.2-6.8-5-4.9 6.9-1z",
        ["corazon"] = "M20.8 4.6a5.5 5.5 0 0 0-7.8 0L12 5.7l-1-1.1a5.5 5.5 0 0 0-7.8 7.8l1 1.1L12 21l7.8-7.5 1-1.1a5.5 5.5 0 0 0 0-7.8z",
        ["reloj"] = "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zM12 6v6l4 2",
        ["calendario"] = "M5 4h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM16 2v4M8 2v4M3 10h18",
        ["check"] = "M20 6L9 17l-5-5",
        ["flecha"] = "M5 12h14M12 5l7 7-7 7",
        ["usuario"] = "M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2M12 3a4 4 0 1 1 0 8 4 4 0 0 1 0-8z",
        ["camara"] = "M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2zM12 9a4 4 0 1 0 0 8 4 4 0 0 0 0-8z",
        ["maletin"] = "M4 7h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2zM16 21V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16",
        ["casa"] = "M3 9l9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2zM9 22V12h6v10",
        ["carrito"] = "M9 22a1 1 0 1 0 0-2 1 1 0 0 0 0 2zM20 22a1 1 0 1 0 0-2 1 1 0 0 0 0 2zM1 1h4l2.7 13.4a2 2 0 0 0 2 1.6h9.7a2 2 0 0 0 2-1.6L23 6H6",
        ["rayo"] = "M13 2L3 14h9l-1 8 10-12h-9z",
        ["escudo"] = "M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z",
        ["tijeras"] = "M6 3a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM6 15a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM20 4L8.1 15.9M14.5 14.5L20 20M8.1 8.1L12 12",
        ["llave"] = "M21 2l-2 2m-7.6 7.6a5.5 5.5 0 1 1-7.8 7.8 5.5 5.5 0 0 1 7.8-7.8zm0 0L15.5 7.5m0 0l3 3L22 7l-3-3m-3.5 3.5L19 4",
    };
    public static readonly string[] Kinds = ["whatsapp", "telefono", "email", "web", "mapa", "facebook", "instagram", "tiktok", "linkedin", "rsvp"];

    /// <summary>
    /// Botón «Confirmar asistencia» de una invitación: abre el formulario de KARSHA en la página de la invitación
    /// (la invitación escucha <c>#confirmar</c>). Si trae WhatsApp, quien abra el enlace general sin nombre confirma por ahí.
    /// </summary>
    public static string RsvpHref(CanvasEl e)
    {
        var d = new string((e.Value ?? "").Where(char.IsDigit).ToArray());
        if (d.Length == 12 && d.StartsWith("52", StringComparison.Ordinal)) d = d[2..];
        if (d.Length < 7) return "#confirmar";
        var lada = new string((e.Lada ?? "52").Where(char.IsDigit).ToArray());
        return $"#confirmar-{(lada.Length == 0 ? "52" : lada)}{d}";
    }
    /// <summary>Tipografías de Google Fonts disponibles en el editor: clave → familia.</summary>
    public static readonly IReadOnlyDictionary<string, string> Fonts = new Dictionary<string, string>
    {
        ["Inter"] = "Inter:wght@400;600;800", ["Poppins"] = "Poppins:wght@400;600;800", ["Montserrat"] = "Montserrat:wght@400;600;800",
        ["Playfair Display"] = "Playfair+Display:wght@400;600;800", ["Lora"] = "Lora:wght@400;600", ["Bebas Neue"] = "Bebas+Neue",
        ["Pacifico"] = "Pacifico", ["Roboto Mono"] = "Roboto+Mono:wght@400;600", ["Oswald"] = "Oswald:wght@400;600", ["DM Serif Display"] = "DM+Serif+Display",
        ["Dancing Script"] = "Dancing+Script:wght@400;700", ["Great Vibes"] = "Great+Vibes", ["Allura"] = "Allura", ["Parisienne"] = "Parisienne",
        ["Sacramento"] = "Sacramento", ["Satisfy"] = "Satisfy", ["Caveat"] = "Caveat:wght@400;700", ["Cinzel"] = "Cinzel:wght@400;700",
        ["Cormorant Garamond"] = "Cormorant+Garamond:wght@400;600", ["Abril Fatface"] = "Abril+Fatface", ["Josefin Sans"] = "Josefin+Sans:wght@400;600",
        ["Raleway"] = "Raleway:wght@400;600;800", ["Lobster"] = "Lobster", ["Permanent Marker"] = "Permanent+Marker", ["Fredoka"] = "Fredoka:wght@400;600",
    };

    /// <summary>Recortes de foto (CSS clip-path): nombre → forma. «polaroid» es un marco, no un recorte.</summary>
    public static readonly IReadOnlyDictionary<string, string> Masks = new Dictionary<string, string>
    {
        ["oval"] = "ellipse(50% 50% at 50% 50%)",
        ["arco"] = "inset(0 round 999px 999px 0 0)",
        ["pildora"] = "inset(0 round 999px)",
        ["suave"] = "inset(0 round 12%)",
        ["corazon"] = "polygon(50.0% 23.9%, 50.1% 22.7%, 50.9% 19.4%, 52.8% 14.6%, 56.2% 9.2%, 61.3% 4.4%, 67.7% 1.1%, 75.0% 0.0%, 82.5% 1.5%, 89.4% 5.4%, 95.1% 11.5%, 98.7% 19.0%, 100.0% 27.4%, 98.7% 36.0%, 95.1% 44.5%, 89.4% 52.6%, 82.5% 60.2%, 75.0% 67.5%, 67.7% 74.4%, 61.3% 81.0%, 56.2% 87.1%, 52.8% 92.3%, 50.9% 96.4%, 50.1% 99.1%, 50.0% 100.0%, 49.9% 99.1%, 49.1% 96.4%, 47.2% 92.3%, 43.8% 87.1%, 38.7% 81.0%, 32.3% 74.4%, 25.0% 67.5%, 17.5% 60.2%, 10.6% 52.6%, 4.9% 44.5%, 1.3% 36.0%, 0.0% 27.4%, 1.3% 19.0%, 4.9% 11.5%, 10.6% 5.4%, 17.5% 1.5%, 25.0% 0.0%, 32.3% 1.1%, 38.7% 4.4%, 43.7% 9.2%, 47.2% 14.6%, 49.1% 19.4%, 49.9% 22.7%)",
        ["estrella"] = "polygon(50.0% 0.0%, 62.3% 33.0%, 97.6% 34.5%, 70.0% 56.5%, 79.4% 90.5%, 50.0% 71.0%, 20.6% 90.5%, 30.0% 56.5%, 2.4% 34.5%, 37.7% 33.0%)",
        ["hexagono"] = "polygon(100.0% 50.0%, 75.0% 93.3%, 25.0% 93.3%, 0.0% 50.0%, 25.0% 6.7%, 75.0% 6.7%)",
        ["rombo"] = "polygon(50% 0,100% 50%,50% 100%,0 50%)",
    };
    public static readonly string[] MaskNames = [.. Masks.Keys, "polaroid"];

    /// <summary>Filtros de foto de un clic: nombre → CSS filter.</summary>
    public static readonly IReadOnlyDictionary<string, string> Filters = new Dictionary<string, string>
    {
        ["vivo"] = "saturate(1.35) contrast(1.08)",
        ["calido"] = "sepia(.25) saturate(1.25) hue-rotate(-8deg) brightness(1.03)",
        ["frio"] = "saturate(1.1) hue-rotate(12deg) brightness(1.02) contrast(1.05)",
        ["bn"] = "grayscale(1) contrast(1.1)",
        ["sepia"] = "sepia(.75) contrast(1.05)",
        ["drama"] = "contrast(1.35) saturate(1.15) brightness(.92)",
        ["suave"] = "contrast(.88) brightness(1.08) saturate(.85)",
        ["noche"] = "brightness(.8) contrast(1.15) saturate(.9) hue-rotate(10deg)",
        ["oro"] = "sepia(.45) saturate(1.6) hue-rotate(-12deg) contrast(1.05)",
    };
    /// <summary>Direcciones del degradado sobre foto.</summary>
    public static readonly string[] OverDirs = ["abajo", "arriba", "fundir", "todo", "diagonal", "centro"];

    /// <summary>CSS del degradado sobre una foto (null si no tiene).</summary>
    public static string? OverlayCss(string? color, string? dir, double amt)
    {
        if (color is null || color == "transparent" || dir is null || !OverDirs.Contains(dir)) return null;
        var c = color.Length == 4 ? $"#{color[1]}{color[1]}{color[2]}{color[2]}{color[3]}{color[3]}" : color[..7];
        string A(double a) => c + ((int)Math.Round(Math.Clamp(a, 0, 1) * 255)).ToString("x2");
        return dir switch
        {
            "abajo" => $"linear-gradient(180deg,{A(0)} 35%,{A(amt)} 100%)",
            "arriba" => $"linear-gradient(0deg,{A(0)} 35%,{A(amt)} 100%)",
            "fundir" => $"linear-gradient(180deg,{A(0)} 40%,{A(amt * .6)} 70%,{A(1)} 100%)",
            "todo" => A(amt),
            "diagonal" => $"linear-gradient(135deg,{A(amt)} 0%,{A(0)} 75%)",
            _ => $"radial-gradient(ellipse at center,{A(0)} 45%,{A(amt)} 100%)",
        };
    }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [GeneratedRegex(@"^#[0-9a-fA-F]{3,8}$")]
    private static partial Regex ColorRx();

    private static double Clamp(double v, double min, double max) => double.IsNaN(v) || double.IsInfinity(v) ? min : Math.Min(max, Math.Max(min, v));
    private static string? Color(string? c) => c is not null && (c == "transparent" || ColorRx().IsMatch(c)) ? c : null;
    private static string? Cut(string? s, int n) => s is null ? null : s.Length <= n ? s : s[..n];

    private static string? Img(string? s) =>
        s is { Length: > 0 and <= 500 } && ((s.StartsWith("/uploads/", StringComparison.Ordinal) || s.StartsWith("/gfx/", StringComparison.Ordinal)) && !s.Contains("..") || s.StartsWith("https://", StringComparison.Ordinal)) ? s : null;

    /// <summary>Fotos del carrusel: siempre 3 o 5 huecos; lo que no sea una foto válida queda como hueco vacío.</summary>
    private static List<string> CarouselSrcs(List<string>? srcs)
    {
        var list = (srcs ?? []).Take(CarouselSizes[^1]).Select(s => Img(s) ?? "").ToList();
        var size = CarouselSizes.First(n => list.Count <= n);
        while (list.Count < size) list.Add("");
        return list;
    }

    private static double Secs(double v) => double.IsNaN(v) || v <= 0 ? 0 : Clamp(Math.Round(v), MinSecs, MaxSecs);

    /// <summary>Deja el lienzo dentro de límites seguros: nada de HTML, colores libres ni enlaces raros.</summary>
    public static CanvasDoc Sanitize(CanvasDoc? d)
    {
        if (d is null) return new CanvasDoc(780, "#ffffff", null, [], null, 180);
        var tv = d.Width >= TvWidth;
        var ids = new HashSet<string>();
        var els = Elements(d.Els, tv, ids);
        // Solo los menús de TV tienen varias páginas.
        var pages = tv ? (d.Pages ?? []).Where(p => p is not null).Take(MaxPages - 1).Select(p =>
        {
            var pb2 = Color(p.Bg2);
            return new CanvasPage(Color(p.Bg) ?? "#ffffff", Img(p.BgImage), Elements(p.Els, tv, ids), pb2 == "transparent" ? null : pb2, Clamp(p.Angle, 0, 360), Secs(p.Secs));
        }).ToList() : [];
        var bg2 = Color(d.Bg2);
        return new CanvasDoc(tv ? TvHeight : Clamp(d.Height, 300, 2400), Color(d.Bg) ?? "#ffffff", Img(d.BgImage), els, bg2 == "transparent" ? null : bg2, Clamp(d.Angle, 0, 360), string.IsNullOrWhiteSpace(d.CartMsg) ? null : Cut(d.CartMsg, 400), tv ? TvWidth : Width,
            tv ? Secs(d.Secs) : 0, pages.Count > 0 ? pages : null);
    }

    /// <summary>Limpia los elementos de una página. Los ids no se repiten entre páginas (los botones se rastrean por id).</summary>
    private static List<CanvasEl> Elements(List<CanvasEl>? src, bool tv, HashSet<string> ids)
    {
        var maxX = tv ? TvWidth + 400 : 800;
        var els = new List<CanvasEl>();
        foreach (var e in (src ?? []).Take(MaxElements))
        {
            if (!Types.Contains(e.Type)) continue;
            if (e.Type == "icon" && !Icons.ContainsKey(e.Icon ?? "")) continue;
            var id = new string((e.Id ?? "").Where(char.IsAsciiLetterOrDigit).Take(24).ToArray());
            els.Add(new CanvasEl(
                id.Length > 0 && ids.Add(id) ? id : NewId(ids), e.Type,
                Clamp(e.X, -400, maxX), Clamp(e.Y, -400, 4000), Clamp(e.W, 4, tv ? 2000 : 1200), Clamp(e.H, 4, 2400), Clamp(e.Rot, -360, 360),
                Cut(e.Text, 600), Img(e.Src), Kinds.Contains(e.Kind ?? "") ? e.Kind : null, Cut(e.Value, 200),
                Color(e.Color), Color(e.Fill), Clamp(e.Size, 6, tv ? 400 : 200), (int)Clamp(Math.Round(e.Weight / 100.0) * 100, 100, 900),
                e.Align is "center" or "right" ? e.Align : "left",
                e.Font is not null && Fonts.ContainsKey(e.Font) ? e.Font : null,
                Clamp(e.Radius, 0, 600), Clamp(e.Opacity, 0, 1), e.Italic, e.Shape == "circle" ? "circle" : "rect",
                e.Type == "icon" && e.Icon is not null && Icons.ContainsKey(e.Icon) ? e.Icon : null,
                Clamp(e.Spacing, -0.2, 1), Clamp(e.Line, 0, 3), Shadows.Contains(e.Shadow ?? "") ? e.Shadow : null, e.Locked, e.Hidden,
                e.Type == "image" && e.Mask is not null && MaskNames.Contains(e.Mask) ? e.Mask : null,
                e.Type == "text" && TextFx.Contains(e.Fx ?? "") ? e.Fx : null,
                Anims.Contains(e.Anim ?? "") && (e.Anim != "type" || e.Type == "text") ? e.Anim : null,
                e.Type == "image" ? Color(e.Sticker) : null, e.Type == "image" ? Clamp(e.StickerW, 0, 12) : 0,
                e.Type == "image" ? Clamp(e.ImgZoom, 1, 4) : 1, e.Type == "image" ? Clamp(e.ImgX, 0, 100) : 50, e.Type == "image" ? Clamp(e.ImgY, 0, 100) : 50,
                e.Type == "image" && e.ImgFit is "contain" or "cover" ? e.ImgFit : null,
                e.Type is "button" or "icon" && e.Kind is "whatsapp" or "telefono" or "rsvp" && !string.IsNullOrWhiteSpace(e.Lada) ? TarjetasPro.Application.Cards.Phones.CleanLada(e.Lada) : null,
                new string((e.Gid ?? "").Where(char.IsAsciiLetterOrDigit).Take(12).ToArray()) is { Length: > 0 } gid ? gid : null,
                e.Overlap && e.Type is "text" or "button" or "carousel",
                e.Type is "image" or "icon" or "carousel" ? 0 : Clamp(e.Bw, 0, 12), e.Type is "image" or "icon" or "carousel" ? null : Color(e.Bc), e.Type is "shape" or "button" or "text" ? Clamp(e.Blur, 0, 30) : 0,
                e.Type is "shape" or "button" or "text" ? Color(e.Fill2) : null,
                e.Type == "image" && OverDirs.Contains(e.OverDir ?? "") ? Color(e.Over) : null,
                e.Type == "image" && OverDirs.Contains(e.OverDir ?? "") && Color(e.Over) is not null ? e.OverDir : null,
                e.Type == "image" ? Clamp(e.OverAmt, 0.1, 1) : 0.7,
                e.Type == "image" && e.Filter is not null && Filters.ContainsKey(e.Filter) ? e.Filter : null,
                e.Type == "carousel" ? CarouselSrcs(e.Srcs) : null,
                e.Type == "image" ? Clamp(e.ImgDx, -60, 60) : 0, e.Type == "image" ? Clamp(e.ImgDy, -60, 60) : 0));
        }
        return els;
    }

    private static string NewId(HashSet<string> ids)
    {
        string id;
        do id = Guid.NewGuid().ToString("N")[..8]; while (!ids.Add(id));
        return id;
    }

    private static string Paint(string fill, string? fill2) => fill2 is not null && fill != "transparent" ? $"linear-gradient(135deg,{fill},{fill2})" : fill;
    private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    /// <summary>Escapa el texto del usuario y neutraliza las llaves para que el motor de plantillas no las interprete.</summary>
    private static string Enc(string s) => WebUtility.HtmlEncode(s).Replace("{", "&#123;").Replace("}", "&#125;");

    /// <summary>Arma el HTML y CSS del lienzo y lo pasa por el renderer de siempre (CSP, marca de agua e íconos incluidos).</summary>
    /// <summary>Destino real de un botón del lienzo (lo que se abre al tocarlo), o null si no hace nada.</summary>
    public static (string Kind, string Target)? ButtonTarget(CanvasDoc doc, string elId)
    {
        var e = AllPages(Sanitize(doc)).SelectMany(p => p.Els).FirstOrDefault(x => x.Id == elId && x.Type is "button" or "icon");
        if (e?.Kind is not { } k || string.IsNullOrWhiteSpace(e.Value)) return null;
        var t = TemplateRenderer.LinkTarget(k, ButtonData(k, e));
        return t is null ? null : (k, t);
    }

    /// <summary>Valor del botón junto con su lada (WhatsApp y teléfono), igual que en las tarjetas normales.</summary>
    private static Dictionary<string, string> ButtonData(string kind, CanvasEl e)
    {
        var d = new Dictionary<string, string> { [kind] = e.Value ?? "" };
        if (!string.IsNullOrWhiteSpace(e.Lada)) d[TarjetasPro.Application.Cards.Phones.LadaKey(kind)] = e.Lada;
        return d;
    }

    /// <summary>page: solo esa página (cada pantalla de la TV). Sin page se pintan todas, una debajo de otra.</summary>
    public static string Render(CanvasDoc doc, string assetBase, bool watermark, string? trackBase = null, int? page = null)
    {
        doc = Sanitize(doc);
        string Asset(string src) => src.StartsWith("/", StringComparison.Ordinal) ? assetBase.TrimEnd('/') + src : src;
        var h = doc.Height;
        var Width = doc.Width; // 390 en celular, 1280 en pantalla
        var tv = IsTv(doc);
        var all = AllPages(doc);
        var list = page is { } pi ? [all[Math.Clamp(pi, 0, all.Count - 1)]] : all;
        var stacked = list.Count > 1;
        var fonts = list.SelectMany(p => p.Els).Where(e => e.Font is not null).Select(e => Fonts[e.Font!]).Distinct().ToList();
        var css = new StringBuilder();
        if (fonts.Count > 0) css.Append($"@import url('https://fonts.googleapis.com/css2?{string.Join('&', fonts.Select(f => "family=" + f))}&display=swap');");
        css.Append($"*{{box-sizing:border-box}}html,body{{margin:0}}body{{background:{list[0].Bg};display:flex;justify-content:center;font-family:system-ui,sans-serif}}");
        // En pantalla el lienzo llena la TV sin deformarse (16:9) y queda centrado sobre negro.
        // Con varias páginas (vista en celular o compu) van una debajo de otra y se recorren deslizando.
        if (stacked) css.Append($"body{{min-height:100vh;flex-direction:column;align-items:center;gap:12px;padding:12px 0;background:#000;scroll-snap-type:y proximity}}.cv{{position:relative;width:min(100vw,1100px);overflow:hidden;container-type:inline-size;scroll-snap-align:center;");
        else if (tv) css.Append($"body{{min-height:100vh;align-items:center;background:#000;overflow:hidden}}.cv{{position:relative;width:min(100vw,calc(100vh * {N(Width)} / {N(h)}));overflow:hidden;container-type:inline-size;");
        else css.Append(".cv{position:relative;width:100%;max-width:440px;overflow:hidden;container-type:inline-size;");
        css.Append($"aspect-ratio:{N(Width)}/{N(h)}}}");
        // --u = 1 px del diseño. Con cqw es exacto; los Chromecast y teles con Chrome viejo (antes de 105) no conocen cqw
        // y ponían todos los textos del mismo tamaño, así que primero va un cálculo con vw/vh que da el mismo ancho del lienzo.
        var wide = stacked ? "min(100vw,1100px)" : tv ? $"min(100vw,calc(100vh * {N(Width)} / {N(h)}))" : "min(100vw,440px)";
        css.Append($".cv{{--u:calc({wide} / {N(Width)})}}");
        // Menú horizontal abierto en un celular vertical: se gira 90° para que ocupe el largo de la pantalla
        // (casi el doble de tamaño que encogido al ancho). Al voltear el teléfono se ve normal.
        // Solo con pantalla táctil: en la compu el menú se muestra en un marco angosto y vertical, y sin esto salía acostado.
        // Un aviso abajo pide girar el teléfono y se desvanece a los pocos segundos.
        if (tv && !stacked && Width > h)
        {
            var rot = $"min(100vh,calc(100vw * {N(Width)} / {N(h)}))";
            css.Append($"@media(orientation:portrait) and (max-width:820px) and (pointer:coarse){{body{{height:100vh;min-height:0;overflow:hidden}}.cv{{flex:none;width:{rot};--u:calc({rot} / {N(Width)});rotate:90deg}}");
            css.Append("body::after{content:'Gira tu teléfono para ver el menú derecho';position:fixed;left:50%;bottom:max(16px,env(safe-area-inset-bottom));translate:-50% 0;z-index:9;padding:10px 16px 10px 40px;border-radius:999px;background:rgba(20,18,16,.88) url(\"data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='%23fff' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'%3E%3Crect x='7' y='3' width='10' height='18' rx='2'/%3E%3Cpath d='M3 13a9 9 0 0 0 6 7.5M21 11a9 9 0 0 0-6-7.5'/%3E%3C/svg%3E\") 14px 50%/18px no-repeat;color:#fff;font:500 14px/1.3 system-ui,sans-serif;white-space:nowrap;pointer-events:none;animation:kgira 5s ease forwards}");
            css.Append("@keyframes kgira{0%,80%{opacity:1}100%{opacity:0;visibility:hidden}}}");
        }
        if (!tv && !stacked) css.Append($"@media(min-width:900px){{.cv{{--u:calc(460px / {N(Width)})}}}}");
        css.Append($"@supports(width:1cqw){{.cv{{--u:calc(100cqw / {N(Width)})}}}}");
        // La imagen de fondo va encima del color: en CSS el color solo puede ser la última capa
        // (con «#fff,url(...)» el navegador descartaba todo el fondo).
        for (var i = 0; i < list.Count; i++)
        {
            var pg = list[i];
            css.Append($".cv.p{i}{{background:");
            if (pg.BgImage is { } bg) css.Append($"url('{Asset(bg)}') center/cover no-repeat,");
            css.Append(pg.Bg2 is { } b2 ? $"linear-gradient({N(pg.Angle)}deg,{pg.Bg},{b2})" : pg.Bg);
            css.Append('}');
        }
        css.Append(".cv .e{position:absolute;margin:0;line-height:1.2;overflow-wrap:anywhere}.cv img.e{object-fit:cover}");
        // En computadora la tarjeta se ve como en el celular, centrada y como una pieza: no se estira a lo ancho ni se agiganta.
        if (!tv) css.Append("@media(min-width:900px){body{padding:32px 0;align-items:flex-start;background-image:linear-gradient(rgba(0,0,0,.07),rgba(0,0,0,.07))}.cv{max-width:460px;border-radius:24px;box-shadow:0 18px 50px rgba(0,0,0,.18)}}");
        css.Append(".cv a.e{display:flex;align-items:center;justify-content:center;text-decoration:none;text-align:center}");
        css.Append(".cv svg.e{pointer-events:none}");
        css.Append("@keyframes k-up{from{opacity:0;translate:0 22px}}@keyframes k-fade{from{opacity:0}}@keyframes k-zoom{from{opacity:0;scale:.6}}@keyframes k-slide{from{opacity:0;translate:-40px 0}}@keyframes k-type{from{clip-path:inset(0 100% 0 0)}}@keyframes k-bounce{0%{opacity:0;translate:0 -40px}55%{opacity:1;translate:0 8px}75%{translate:0 -4px}100%{translate:0 0}}");
        css.Append("@media(prefers-reduced-motion:reduce){.cv .e{animation:none!important}}");

        // Catálogo: el botón de WhatsApp (de cualquier página) recibe el carrito.
        var wa = list.SelectMany(p => p.Els).Where(e => e.Type == "button" && e.Kind == "whatsapp" && !string.IsNullOrWhiteSpace(e.Value))
            .Select(e => TemplateRenderer.LinkTarget("whatsapp", ButtonData("whatsapp", e))).FirstOrDefault(t => t is not null);
        var waNum = wa is null ? "" : Regex.Match(wa, @"wa\.me/(\d+)").Groups[1].Value;
        var html = new StringBuilder();
        var anyCart = false;
        for (var i = 0; i < list.Count; i++)
        {
            html.Append($"<div class=\"cv p{i}\">");
            AppendElements(html, list[i].Els);
            anyCart |= AppendCart(html, list[i].Els);
            html.Append("</div>");
        }
        if (anyCart) html.Append(TemplateRenderer.CartHtml(waNum, doc.CartMsg));
        return TemplateRenderer.Render(html.ToString(), css.ToString(), null, assetBase, watermark);

        void AppendElements(StringBuilder html, List<CanvasEl> els)
        {
            var ai = 0;
            foreach (var e in els)
            {
                if (e.Hidden) continue;
                var st = new StringBuilder();
                st.Append($"left:{N(e.X / Width * 100)}%;top:{N(e.Y / h * 100)}%;width:{N(e.W / Width * 100)}%;height:{N(e.H / h * 100)}%;");
                if (e.Rot != 0) st.Append($"transform:rotate({N(e.Rot)}deg);");
                if (e.Opacity < 1) st.Append($"opacity:{N(e.Opacity)};");
                if (e.Type == "image" && e.Mask is { } mk)
                {
                    if (mk == "polaroid") st.Append($"border:calc(8 * var(--u)) solid #fff;border-bottom-width:calc(34 * var(--u));box-shadow:0 6px 18px rgba(0,0,0,.25);");
                    else st.Append($"clip-path:{Masks[mk]};");
                }
                else if (e.Shape == "circle" && e.Type is "shape" or "image") st.Append("border-radius:50%;");
                else if (e.Radius > 0) st.Append($"border-radius:calc({N(e.Radius)} * var(--u));");
                var font = $"font-size:calc({N(e.Size)} * var(--u));font-weight:{e.Weight};text-align:{e.Align};" +
                           (e.Italic ? "font-style:italic;" : "") + (e.Font is null ? "" : $"font-family:'{e.Font}',system-ui,sans-serif;") +
                           (e.Color is null ? "" : $"color:{e.Color};");
                if (e.Bw > 0 && e.Bc is { } bcol) st.Append($"border:calc({N(e.Bw)} * var(--u)) solid {bcol};");
                if (e.Blur > 0) st.Append($"backdrop-filter:blur(calc({N(e.Blur)} * var(--u)));-webkit-backdrop-filter:blur(calc({N(e.Blur)} * var(--u)));");
                if (e.Spacing != 0) font += $"letter-spacing:{N(e.Spacing)}em;";
                if (e.Line > 0) font += $"line-height:{N(e.Line)};";
                if (e.Anim is { } an)
                    st.Append($"animation:k-{an} .7s {N(Math.Min(ai++ * 0.12, 1.2))}s cubic-bezier(.23,1,.32,1) both;");
                if (e.Type == "text" && e.Fx == "outline") font += $"color:transparent;-webkit-text-stroke:calc(1.6 * var(--u)) {e.Color ?? "#111111"};";
                else if (e.Type == "text" && e.Fx == "hard") st.Append($"text-shadow:calc(3 * var(--u)) calc(3 * var(--u)) 0 rgba(0,0,0,.35);");
                var sticker = e.Type == "image" && e.Sticker is { } sc && sc != "transparent" && e.StickerW > 0 && e.Mask is null;
                if (sticker)
                {
                    var n = $"calc({N(e.StickerW)} * var(--u))";
                    var f = string.Join(' ', new[] { "1 0", "-1 0", "0 1", "0 -1", ".7 .7", "-.7 .7", ".7 -.7", "-.7 -.7" }.Select(d => { var p = d.Split(' '); return $"drop-shadow(calc({p[0]} * {n}) calc({p[1]} * {n}) 0 {e.Sticker})"; }));
                    if (e.Shadow is not null) f += $" drop-shadow(0 calc(5 * var(--u)) calc(8 * var(--u)) rgba(0,0,0,.35))";
                    if (e.Filter is { } pf0 && Filters.TryGetValue(pf0, out var pfc0)) f = pfc0 + " " + f;
                    st.Append($"filter:{f};");
                }
                if (e.Shadow is { } sh && !sticker)
                {
                    var glow = e.Type is "text" ? (e.Color ?? "#111111") : (e.Fill ?? e.Color ?? "#0ea5e9");
                    var val = sh switch { "soft" => "0 4px 14px rgba(0,0,0,.28)", "strong" => "0 8px 24px rgba(0,0,0,.5)", _ => $"0 0 22px {glow}" };
                    st.Append(e.Type == "text" ? $"text-shadow:{val};" : $"box-shadow:{val};");
                }
                switch (e.Type)
                {
                    case "icon":
                    {
                        // Un ícono con número o enlace (WhatsApp, Instagram…) funciona como botón.
                        var ihref = e.Kind is { } ik && !string.IsNullOrWhiteSpace(e.Value) ? TemplateRenderer.LinkTarget(ik, ButtonData(ik, e)) : null;
                        if (ihref is not null && trackBase is not null) ihref = $"{trackBase}/{e.Id}";
                        var svg = $"<svg viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"{e.Color ?? "#111111"}\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"";
                        var path = $"<path d=\"{Icons[e.Icon!]}\"/></svg>";
                        html.Append(ihref is null
                            ? $"{svg.Replace("<svg ", "<svg class=\"e\" ")} style=\"{st}\">{path}"
                            : $"<a class=\"e\" href=\"{Enc(ihref)}\"{TemplateRenderer.TargetAttr(e.Kind!)} aria-label=\"{Enc(e.Kind!)}\" style=\"{st}display:block\">{svg} style=\"width:100%;height:100%;display:block\">{path}</a>");
                        break;
                    }
                    case "text":
                        if (e.Fill is { } tf && tf != "transparent") st.Append($"background:{Paint(tf, e.Fill2)};");
                        html.Append($"<div class=\"e\" style=\"{st}{font}\">{Enc(e.Text ?? "").Replace("\r\n", "\n").Replace("\n", "<br>")}</div>");
                        break;
                    case "image":
                        if (e.Src is { } src)
                        {
                            var adjusted = e.ImgZoom > 1 || e.ImgX != 50 || e.ImgY != 50 || e.ImgFit is not null || e.ImgDx != 0 || e.ImgDy != 0;
                            // Foto movida más allá de su borde (mismo cálculo que innerStyle en canvas-paint).
                            var shift = e.ImgDx != 0 || e.ImgDy != 0 ? $"translate({N(e.ImgDx)}%,{N(e.ImgDy)}%) " : "";
                            var gfx = src.StartsWith("/gfx/", StringComparison.Ordinal);
                            // Lo del primer pantallazo baja de inmediato; lo de más abajo, al acercarse.
                            var load = e.Y < 900 ? (src.StartsWith("/uploads/", StringComparison.Ordinal) ? " fetchpriority=\"high\"" : "") : " loading=\"lazy\"";
                            // Filtro de foto: va en la imagen (si ya lleva borde tipo sticker, se sumó arriba).
                            var pf = !sticker && e.Filter is { } fk && Filters.TryGetValue(fk, out var fcss) ? $"filter:{fcss};" : "";
                            if (!adjusted) html.Append($"<img class=\"e\" src=\"{Enc(Asset(src))}\" alt=\"\"{load} decoding=\"async\" style=\"{st}{pf}{(gfx ? "object-fit:contain;" : "")}\">");
                            else
                            {
                                var fit = e.ImgFit == "cover" ? "cover" : gfx || e.ImgFit == "contain" ? "contain" : "cover";
                                html.Append($"<div class=\"e\" style=\"{st}overflow:hidden;\"><img src=\"{Enc(Asset(src))}\" alt=\"\"{load} decoding=\"async\" style=\"display:block;width:100%;height:100%;object-fit:{fit};object-position:{N(e.ImgX)}% {N(e.ImgY)}%;transform:{shift}scale({N(e.ImgZoom)});transform-origin:{N(e.ImgX)}% {N(e.ImgY)}%;{pf}\"></div>");
                            }
                            // Degradado sobre la foto: una capa encima con el mismo recorte, que no estorba los toques.
                            if (OverlayCss(e.Over, e.OverDir, e.OverAmt) is { } ov)
                                html.Append($"<div class=\"e\" aria-hidden=\"true\" style=\"{st.ToString().Replace("box-shadow:", "--x:").Replace("filter:", "--y:")}background:{ov};pointer-events:none;\"></div>");
                        }
                        break;
                    case "carousel":
                    {
                        // Se desliza con el dedo sin necesidad de script; los puntos y las flechas los activa TemplateRenderer.CarouselJs.
                        var pics = (e.Srcs ?? []).Where(s => s.Length > 0).ToList();
                        if (pics.Count == 0) break;
                        html.Append($"<div class=\"e k-car\" role=\"group\" aria-label=\"Carrusel de fotos\" style=\"{st}\"><div class=\"k-tr\" tabindex=\"0\">");
                        for (var i = 0; i < pics.Count; i++)
                            html.Append($"<img src=\"{Enc(Asset(pics[i]))}\" alt=\"Foto {i + 1} de {pics.Count}\"{(i > 0 || e.Y >= 900 ? " loading=\"lazy\"" : "")} decoding=\"async\">");
                        html.Append("</div>");
                        if (pics.Count > 1)
                            html.Append("<button type=\"button\" class=\"k-pv\" aria-label=\"Foto anterior\">‹</button><button type=\"button\" class=\"k-nx\" aria-label=\"Foto siguiente\">›</button>")
                                .Append($"<div class=\"k-dots\" aria-hidden=\"true\">{string.Concat(Enumerable.Repeat("<i></i>", pics.Count))}</div>");
                        html.Append("</div>");
                        break;
                    }
                    case "shape":
                        html.Append($"<div class=\"e\" style=\"{st}background:{Paint(e.Fill ?? "#e2e8f0", e.Fill2)};\"></div>");
                        break;
                    case "button":
                        var href = e.Kind == "rsvp" ? null : e.Kind is { } k && !string.IsNullOrWhiteSpace(e.Value)
                            ? TemplateRenderer.LinkTarget(k, ButtonData(k, e)) : null;
                        if (href is not null && trackBase is not null) href = $"{trackBase}/{e.Id}";
                        if (e.Kind == "rsvp")
                        {
                            var rl = $"background:{Paint(e.Fill ?? "#0b0f14", e.Fill2)};" + (e.Color is null ? "color:#fff;" : "");
                            html.Append($"<a class=\"e\" href=\"{Enc(RsvpHref(e))}\" target=\"_top\" style=\"{st}{rl}{font}\">{Enc(e.Text ?? "")}</a>");
                            break;
                        }
                        var look = $"background:{Paint(e.Fill ?? "#0b0f14", e.Fill2)};" + (e.Color is null ? "color:#fff;" : "");
                        html.Append(href is null
                            ? $"<div class=\"e\" style=\"{st}{look}{font}display:flex;align-items:center;justify-content:center\">{Enc(e.Text ?? "")}</div>"
                            : $"<a class=\"e\" href=\"{Enc(href)}\"{TemplateRenderer.TargetAttr(e.Kind!)} style=\"{st}{look}{font}\">{Enc(e.Text ?? "")}</a>");
                        break;
                }
            }
        }

        // Catálogo: cada tarjeta de producto (marcada pg:<grupo>:<rol>) lleva su control +/−.
        bool AppendCart(StringBuilder html, List<CanvasEl> els)
        {
            if (waNum.Length == 0) return false;
            var any = false;
            foreach (var g in els.Where(e => e.Value is { } v && v.StartsWith("pg:", StringComparison.Ordinal)).GroupBy(e => e.Value!.Split(':')[1]))
            {
                string Role(CanvasEl e) => e.Value!.Split(':').ElementAtOrDefault(2) ?? "";
                var card = g.FirstOrDefault(e => Role(e) == "card" && !e.Hidden);
                var name = g.FirstOrDefault(e => Role(e) == "name")?.Text?.Trim();
                if (card is null || string.IsNullOrEmpty(name)) continue;
                var price = TemplateRenderer.PriceNumber(g.FirstOrDefault(e => Role(e) == "price")?.Text ?? "");
                html.Append($"<div class=\"e prod\" data-n=\"{Enc(name)}\"{(price.Length > 0 ? $" data-p=\"{Enc(price)}\"" : "")} style=\"left:{N(card.X / Width * 100)}%;top:{N(card.Y / h * 100)}%;width:{N(card.W / Width * 100)}%;height:{N(card.H / h * 100)}%;pointer-events:none;overflow:visible\"><div class=\"qty\" style=\"position:absolute;right:6px;bottom:6px;pointer-events:auto\"></div></div>");
                any = true;
            }
            return any;
        }
    }
}
