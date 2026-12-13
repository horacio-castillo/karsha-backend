using System.Text;
using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Templates;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Infrastructure.Auth;

/// <summary>
/// Galería de tarjetas (diciembre 2026): pocos diseños base que se combinan con una paleta, un giro y una foto de ejemplo.
/// Antes cada giro tenía su copia de cada diseño (más de mil plantillas); ahora el diseño es uno solo y guarda los colores
/// como variables CSS (--k-*). <see cref="Compose"/> los llena al pintar la tarjeta con lo que eligió el cliente
/// (CardTheme.Palette / Giro / Scene), así que agregar un diseño = una plantilla, y agregar un giro = una línea.
/// </summary>
public static partial class ProfessionThemes
{
    /// <summary>Prefijo de los códigos de diseño de la galería.</summary>
    public const string DesignPrefix = "d-";

    public static bool IsDesign(string code) => code.StartsWith(DesignPrefix, StringComparison.Ordinal);

    /// <summary>Grupos de la galería (chips «Con foto», «Elegante», «Llamativo», «Sencillo»).</summary>
    public static readonly string[] Styles = ["Con foto", "Elegante", "Llamativo", "Sencillo"];

    /// <summary>Paleta: colores de la tarjeta y su par de letras. Los botones nunca son negros (regla de marca).</summary>
    public record Palette(string Code, string Name, string Bg, string Surface, string Text, string Muted, string Primary, string Accent,
        string Head, string Body, string FontQuery);

    public static readonly Palette[] Palettes =
    [
        new("azul", "Azul", "#eef3fb", "#ffffff", "#0f1f3a", "#5b6b85", "#1d4ed8", "#60a5fa", "Poppins", "Inter", "Poppins:wght@400;600;700&family=Inter:wght@400;600"),
        new("marino", "Marino", "#eef2f7", "#ffffff", "#1b2a41", "#5c6b80", "#1f3b63", "#2f80a8", "Merriweather", "Source Sans 3", "Merriweather:wght@700&family=Source+Sans+3:wght@400;600"),
        new("menta", "Menta", "#effafa", "#ffffff", "#12363a", "#5a7f84", "#0f9aa6", "#7dd3d8", "Poppins", "Poppins", "Poppins:wght@400;600;700"),
        new("salvia", "Salvia", "#f3f5ef", "#fdfcf8", "#34423a", "#6f7d73", "#6b8f71", "#d9a77c", "Lora", "Nunito", "Lora:wght@600&family=Nunito:wght@400;700"),
        new("bosque", "Bosque", "#eef1ee", "#ffffff", "#1d2b25", "#62716a", "#1e5a45", "#8fb8a3", "Source Serif 4", "Inter", "Source+Serif+4:wght@700&family=Inter:wght@400;600"),
        new("rosa", "Rosa", "#fff0f5", "#ffffff", "#2a1520", "#8a6574", "#d6336c", "#f9a8c9", "Montserrat", "Montserrat", "Montserrat:wght@400;600;800"),
        new("lavanda", "Lavanda", "#f5f3ff", "#ffffff", "#241b3d", "#6b6286", "#7c3aed", "#c4b5fd", "Poppins", "Inter", "Poppins:wght@400;600;700&family=Inter:wght@400;600"),
        new("coral", "Coral", "#fff4f0", "#ffffff", "#3a1c14", "#85625a", "#e4572e", "#ffb4a2", "Fredoka", "Nunito", "Fredoka:wght@500;600;700&family=Nunito:wght@400;700"),
        new("sol", "Sol", "#fffbeb", "#ffffff", "#2b2110", "#7a6a4a", "#d97706", "#facc15", "Baloo 2", "Nunito", "Baloo+2:wght@600;700&family=Nunito:wght@400;700"),
        new("vino", "Vino", "#f6f1ea", "#fffdf9", "#2b1a1a", "#7a6a62", "#6d1f2c", "#b8913b", "Playfair Display", "Lato", "Playfair+Display:wght@700&family=Lato:wght@400;700"),
        new("cobre", "Cobre", "#141414", "#1f1f1f", "#f2ece4", "#a89c8e", "#c8773a", "#e8b27a", "Oswald", "Roboto", "Oswald:wght@500;700&family=Roboto:wght@400;500"),
        new("noche", "Noche", "#0b1220", "#111a2e", "#e8eefc", "#9aa8c4", "#3b82f6", "#a78bfa", "Montserrat", "Inter", "Montserrat:wght@600;800&family=Inter:wght@400;600"),
    ];

    /// <summary>Un diseño de la galería: su plantilla (Html/Css con variables), grupo, paleta por defecto y qué marcadores usa.</summary>
    public record Design(string Code, string Name, string Style, string Desc, string DefaultPalette, bool Photo,
        string Html, string Css, string ExtraFonts, bool Bullets)
    {
        /// <summary>Foto de ejemplo cuando aún no hay giro: cada diseño con foto trae una distinta para que la galería no se repita.</summary>
        public string? DefaultScene { get; init; }
    }

    private static readonly Dictionary<string, string> SampleScenes = new()
    {
        ["d-foto-portada"] = "giros/arquitecto-a.jpg", ["d-foto-ventana"] = "giros/estilista-a.jpg", ["d-foto-fondo"] = "giros/fotografo-a.jpg",
        ["d-foto-franja"] = "giros/mecanico-a.jpg", ["d-foto-editorial"] = "giros/abogado-a.jpg", ["d-foto-flotante"] = "giros/spa-a.jpg",
        ["d-retrato"] = "giros/doctor-a.jpg", ["d-cartel"] = "comida/capuchino.jpg",
    };

    /// <summary>Giro: textos y fotos de ejemplo de un oficio, más sus colores propios (la paleta «De tu giro»).</summary>
    public record GiroInfo(string Code, string Name, string Category, string Profession, Palette Colors, string Cta, string[] Scenes);

    private static readonly Dictionary<string, string> Vars = new()
    {
        ["bg"] = "var(--k-bg)", ["surface"] = "var(--k-surface)", ["text"] = "var(--k-text)", ["muted"] = "var(--k-muted)",
        ["primary"] = "var(--k-primary)", ["accent"] = "var(--k-accent)", ["head"] = "var(--k-head)", ["body"] = "var(--k-body)",
    };

    private static string ToVars(string css) => Vars.Aggregate(css, (c, kv) => c.Replace($"[[{kv.Key}]]", kv.Value));

    private static Design[]? designs;

    /// <summary>Todos los diseños, en el orden en que la galería los muestra.</summary>
    public static Design[] Designs => designs ??= BuildDesigns().Select(d => d with { DefaultScene = SampleScenes.GetValueOrDefault(d.Code) }).ToArray();

    private static IEnumerable<Design> BuildDesigns()
    {
        // Con foto: la foto del giro (o la que suba el cliente) es la protagonista.
        var photoNames = new Dictionary<string, string>
        {
            ["portada"] = "Foto de portada", ["ventana"] = "Ventana", ["fondo"] = "Foto completa",
            ["franja"] = "Franja", ["editorial"] = "Revista", ["flotante"] = "Flotante",
        };
        var photoPalettes = new[] { "azul", "rosa", "noche", "bosque", "vino", "menta" };
        var i = 0;
        foreach (var p in PhotoTemplates.DesignParts())
            yield return new Design($"{DesignPrefix}foto-{p.Key}", photoNames.GetValueOrDefault(p.Key, p.Label), "Con foto", p.Desc,
                photoPalettes[i++ % photoPalettes.Length], true, p.Html, p.Css, "Inter:wght@400;500;600;700", false);

        var kit = KitLayouts.ToDictionary(l => l.Key);
        Design Kit(string key, string name, string style, string desc, string palette, bool photo) =>
            new($"{DesignPrefix}{key}", name, style, desc, palette, photo, kit[key].Html, ToVars(LayoutBaseCss + kit[key].Css), kit[key].ExtraFont ?? "", false);
        yield return Kit("retrato", "Portada", "Con foto", "Foto grande arriba y tu nombre encima.", "azul", true);
        yield return Kit("cartel", "Sabor", "Con foto", "Banner con foto y letras grandes, ideal para comida.", "coral", true);

        // Elegantes: familias ejecutivas con su propia letra, más el Elegante del Kit.
        var execNames = new Dictionary<string, string> { ["dossier"] = "Expediente" };
        var execPalettes = new Dictionary<string, string>
            { ["editorial"] = "vino", ["membrete"] = "marino", ["consejo"] = "marino", ["atelier"] = "bosque", ["dossier"] = "azul" };
        foreach (var e in ExecutiveTemplates.DesignParts())
            yield return new Design($"{DesignPrefix}{e.Key}", execNames.GetValueOrDefault(e.Key, e.Label), "Elegante", e.Blurb,
                execPalettes.GetValueOrDefault(e.Key, "marino"), false, e.Html, e.Css, e.Fonts, false);
        yield return Kit("elegante", "Elegante", "Elegante", "Mucho espacio, letra fina y detalles dorados.", "vino", false);

        // Llamativos
        yield return Kit("audaz", "Audaz", "Llamativo", "Letras gigantes y colores fuertes.", "sol", false);
        var lay = Layouts.ToDictionary(l => l.Key);
        Design Lay(string key, string name, string style, string desc, string palette) =>
            new($"{DesignPrefix}{key}", name, style, desc, palette, false, lay[key].Html, ToVars(LayoutBaseCss + lay[key].Css), "", true);
        yield return Lay("pildoras", "Píldoras", "Llamativo", "Botones en forma de píldora con círculos de color.", "rosa");
        yield return Lay("burbujas", "Burbujas", "Llamativo", "Botones redondos como burbujas, alegre y amigable.", "coral");
        yield return Base(Tone.Festive, "festiva", "Festiva", "Llamativo", "Recuadros con sombra de color y botones redondos.", "lavanda");

        // Sencillos
        yield return Kit("tarjeta", "Perfil", "Sencillo", "Banda de color, tu foto al centro y un botón claro.", "azul", false);
        yield return Kit("oficio", "Oficio", "Sencillo", "Ícono de tu oficio, servicios en cuadros y botón grande.", "menta", false);
        yield return Lay("lineas", "Líneas", "Sencillo", "Lista limpia separada por líneas finas.", "marino");
        yield return Lay("perfil", "Perfil clásico", "Sencillo", "Foto redonda y botones en cuadrícula.", "salvia");
        yield return Base(Tone.Formal, "formal", "Formal", "Sencillo", "Sobrio, con borde de color arriba.", "marino");
        yield return Base(Tone.Warm, "cercana", "Cercana", "Sencillo", "Suave y centrada, con esquinas redondas.", "menta");
    }

    private static Design Base(Tone tone, string key, string name, string style, string desc, string palette) =>
        new($"{DesignPrefix}{key}", name, style, desc, palette, false,
            Html.Replace("[[tone]]", tone.ToString().ToLowerInvariant()), ToVars(BaseCss + ToneCss[tone]), "", true);

    public static Design? DesignFor(string code) => Designs.FirstOrDefault(d => d.Code == code);

    /// <summary>Plantillas (filas) de los diseños: el seeder las mantiene al día en cada arranque.</summary>
    public static IEnumerable<Template> DesignTemplates() => Designs.Select(d => new Template
    {
        Name = d.Name,
        Code = d.Code,
        Description = $"{d.Style} · {d.Desc}",
        Category = "General",
        Profession = "",
        Html = d.Html,
        Css = d.Css,
        FieldKeys = string.Join(',', TemplateRenderer.ExtractFields(d.Html)),
    });

    public static async Task SeedDesignsAsync(AppDbContext db)
    {
        var rows = await db.Templates.Where(t => t.Code.StartsWith(DesignPrefix)).ToListAsync();
        foreach (var fresh in DesignTemplates())
        {
            var row = rows.FirstOrDefault(t => t.Code == fresh.Code);
            if (row is null) { db.Templates.Add(fresh); continue; }
            row.Name = fresh.Name; row.Description = fresh.Description; row.Category = fresh.Category;
            row.Profession = fresh.Profession; row.Html = fresh.Html; row.Css = fresh.Css; row.IsActive = true;
            row.FieldKeys = fresh.FieldKeys; row.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Profesión cuyas plantillas sirven de estructura para «arma la tuya en blanco» (editor: BUILD_BASE).</summary>
    private const string BuildBase = "servicios-generales";

    /// <summary>Siembra (o actualiza) la base de «arma la tuya en blanco»: antes llegaba con las plantillas por giro.</summary>
    public static async Task SeedBuilderAsync(AppDbContext db)
    {
        var rows = await db.Templates.Where(t => t.Code == BuildBase || t.Code.StartsWith(BuildBase + "-")).ToListAsync();
        foreach (var fresh in BuilderTemplates())
        {
            var row = rows.FirstOrDefault(t => t.Code == fresh.Code);
            if (row is null) { db.Templates.Add(fresh); continue; }
            row.Name = fresh.Name; row.Description = fresh.Description; row.Category = fresh.Category;
            row.Profession = fresh.Profession; row.Html = fresh.Html; row.Css = fresh.Css; row.IsActive = true;
            row.FieldKeys = fresh.FieldKeys; row.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Borra las plantillas viejas por giro (y las ejecutivas, las de foto por paleta y Clásica / Moderna / Pediatra / Técnico):
    /// eran genéricas y solo cambiaban de color; las reemplazan los diseños de la galería. Las tarjetas e invitaciones que
    /// aún las usaban pasan al primer diseño de la galería. Se quedan las de Servicios generales («arma la tuya en blanco»)
    /// y las que creó el Admin.
    /// </summary>
    public static async Task PurgeOldAsync(AppDbContext db)
    {
        var old = OldThemeCodes().Concat(PhotoTemplates.OldCodes()).Concat(ExecutiveTemplates.OldCodes())
            .Concat(["clasica", "moderna", "pediatra-pastel", "tecnico-oscuro"]).ToHashSet();
        bool Builder(string code) => code == BuildBase || code.StartsWith(BuildBase + "-", StringComparison.Ordinal);

        var all = await db.Templates.ToListAsync();
        foreach (var row in all.Where(r => Builder(r.Code) && !r.IsActive)) { row.IsActive = true; row.UpdatedAt = DateTime.UtcNow; }
        var doomed = all.Where(r => old.Contains(r.Code) && !Builder(r.Code)).Select(r => r.Id).ToList();
        if (doomed.Count == 0) { await db.SaveChangesAsync(); return; }

        var fallback = all.First(r => r.Code == Designs[0].Code).Id;
<<<<<<< Updated upstream
        // IgnoreQueryFilters: también las borradas (siguen en la tabla y bloquean el borrado de la plantilla).
=======
        // Incluye las que están en la papelera (filtro IsDeleted): también apuntan a la plantilla y bloquearían el borrado.
>>>>>>> Stashed changes
        await db.Cards.IgnoreQueryFilters().Where(c => doomed.Contains(c.TemplateId)).ExecuteUpdateAsync(s => s.SetProperty(c => c.TemplateId, fallback));
        await db.Invitations.IgnoreQueryFilters().Where(i => doomed.Contains(i.TemplateId)).ExecuteUpdateAsync(s => s.SetProperty(i => i.TemplateId, fallback));
        db.Templates.RemoveRange(all.Where(r => doomed.Contains(r.Id)));
        await db.SaveChangesAsync();
    }

    // ---------- Giros ----------

    private static GiroInfo[]? giros;

    /// <summary>Giros con sus fotos: la propia de portada, las del mismo oficio y luego las de su categoría (máximo seis).</summary>
    public static GiroInfo[] Giros => giros ??= BuildGiros().ToArray();

    private static IEnumerable<GiroInfo> BuildGiros()
    {
        var photos = PhotoTemplates.Photos().ToList();
        var byCategory = photos.GroupBy(p => p.Category).ToDictionary(g => g.Key, g => g.Select(p => p.Photo).ToList());
        foreach (var t in Themes)
            if (Covers.TryGetValue(t.Code, out var food) && food.StartsWith("comida/", StringComparison.Ordinal))
                byCategory[t.Category] = [.. byCategory.GetValueOrDefault(t.Category) ?? [], food];
        foreach (var t in Themes)
        {
            var own = Covers.TryGetValue(t.Code, out var c) ? new[] { c } : [];
            var same = photos.Where(p => p.Profession == t.Profession).Select(p => p.Photo);
            var scenes = own.Concat(same).Concat(byCategory.GetValueOrDefault(t.Category) ?? []).Distinct().Take(6).ToArray();
            yield return new GiroInfo(t.Code, t.Name, t.Category, t.Profession, ColorsOf(t), CtaFor(t), scenes);
        }
    }

    private static Palette ColorsOf(Theme t) =>
        new("giro", "De tu giro", t.Bg, t.Surface, t.Text, t.Muted, t.Primary, t.Accent, t.HeadFont, t.BodyFont, t.FontQuery);

    public static GiroInfo? GiroFor(string? code) => code is null ? null : Giros.FirstOrDefault(g => g.Code == code);

    // ---------- Pintar ----------

    /// <summary>
    /// HTML y CSS listos para pintar. Un diseño de la galería se llena con la paleta, el giro y la foto del tema;
    /// cualquier otra plantilla se devuelve tal cual.
    /// </summary>
    public static (string Html, string Css) Compose(Template t, CardTheme? theme)
    {
        if (DesignFor(t.Code) is not { } d) return (t.Html, t.Css);
        var giro = GiroFor(theme?.Giro);
        var pal = theme?.Palette is { } pc && pc != "giro" && Palettes.FirstOrDefault(p => p.Code == pc) is { } chosen ? chosen
            : giro?.Colors ?? Palettes.First(p => p.Code == d.DefaultPalette);
        var scene = theme?.Scene ?? giro?.Scenes.FirstOrDefault() ?? d.DefaultScene ?? (d.Photo ? "giros/doctor-a.jpg" : null);
        var cta = giro?.Cta ?? "Escríbeme por WhatsApp";

        var theme0 = giro is not null ? Themes.First(x => x.Code == giro.Code) : null;
        var html = t.Html
            .Replace("[[coverimg]]", CoverFor(scene))
            .Replace("[[nocover]]", scene is null ? "{{^imagen}} none{{/imagen}}" : "")
            .Replace("[[cta]]", cta)
            .Replace("[[icon]]", $"<img src=\"{TemplateRenderer.GfxToken}/{(theme0 is null ? "of-llave" : IconFor(theme0))}.svg\" alt=\"\">")
            .Replace("[[photo]]", $"{{{{#imagen}}}}{{{{imagen}}}}{{{{/imagen}}}}{{{{^imagen}}}}{TemplateRenderer.GfxToken}/{scene}{{{{/imagen}}}}")
            .Replace("[[ask]]", cta);

        var css = new StringBuilder();
        css.Append($"@import url('https://fonts.googleapis.com/css2?family={pal.FontQuery}{(d.ExtraFonts.Length > 0 ? "&family=" + d.ExtraFonts : "")}&display=swap');\n");
        // El primario y el acento van primero: el plan Media los detecta como «colores de la tarjeta» para cambiarlos.
        css.Append($":root{{--k-primary:{pal.Primary};--k-accent:{pal.Accent};--k-bg:{pal.Bg};--k-surface:{pal.Surface};--k-text:{pal.Text};--k-muted:{pal.Muted};")
            .Append($"--k-head:{Stack(pal.Head)};--k-body:'{pal.Body}',system-ui,sans-serif}}\n");
        css.Append(t.Css);
        if (d.Bullets) css.Append(ServiceBullets(giro?.Code ?? ""));
        if (pal.Head is "Pacifico") css.Append("\nh1{line-height:1.4}\n");
        return (html, css.ToString());
    }

    private static string CoverFor(string? scene) => scene is null
        ? "{{#imagen}}<img class=\"cover\" src=\"{{imagen}}\" alt=\"\">{{/imagen}}"
        : $"<img class=\"cover\" src=\"{{{{#imagen}}}}{{{{imagen}}}}{{{{/imagen}}}}{{{{^imagen}}}}{TemplateRenderer.GfxToken}/{scene}{{{{/imagen}}}}\" alt=\"\">";

    private static string Stack(string font) =>
        font.Contains("Serif") || font is "Merriweather" or "Playfair Display" or "Lora" ? $"'{font}',Georgia,serif" : $"'{font}',system-ui,sans-serif";

    /// <summary>Código para buscar el arte de wwwroot/art: el del giro elegido en un diseño, o el de la plantilla.</summary>
    public static string ArtCode(string templateCode, CardTheme? theme) =>
        IsDesign(templateCode) ? theme?.Giro ?? "" : templateCode;

    /// <summary>Profesión y categoría del giro elegido (para los datos de ejemplo), o las de la plantilla.</summary>
    public static (string? Profession, string? Category) SampleKey(Template t, CardTheme? theme) =>
        !IsDesign(t.Code) ? (t.Profession, t.Category)
        : GiroFor(theme?.Giro) is { } g ? (g.Profession, g.Category)
        : SampleOf.TryGetValue(t.Code, out var s) ? (s.Profession, null) : (null, null);

    /// <summary>
    /// Ejemplo de cada diseño cuando aún no hay giro: un oficio y su foto, para que la galería no diga
    /// «Ana López · Diseñadora UX» en todas y cada diseño se vea con foto (luego el cliente sube la suya o la quita).
    /// </summary>
    private static readonly Dictionary<string, (string Profession, string Photo)> SampleOf = new()
    {
        ["d-foto-portada"] = ("Arquitecto / Ingeniero", "giros/arquitecto-b.jpg"), ["d-foto-ventana"] = ("Estilista / Maquillista", "giros/estilista-b.jpg"),
        ["d-foto-fondo"] = ("Fotógrafo / Video", "giros/fotografo-b.jpg"), ["d-foto-franja"] = ("Mecánico / Taller", "giros/mecanico-b.jpg"),
        ["d-foto-editorial"] = ("Abogado / Notario", "giros/abogado-b.jpg"), ["d-foto-flotante"] = ("Masajista / Spa", "giros/spa-b.jpg"),
        ["d-retrato"] = ("Médico / Doctor", "giros/doctor-b.jpg"), ["d-cartel"] = ("Cafetería", "comida/capuchino.jpg"),
        ["d-elegante"] = ("Dermatólogo / Dermatóloga", "giros/dermatologo-a.jpg"), ["d-audaz"] = ("Entrenador personal / Gym", "giros/gym-a.jpg"),
        ["d-burbujas"] = ("Pediatra", "giros/pediatra-a.jpg"), ["d-festiva"] = ("Manicurista / Uñas", "giros/unas-a.jpg"),
        ["d-tarjeta"] = ("Dentista", "giros/dentista-a.jpg"), ["d-oficio"] = ("Plomero", "giros/plomero-a.jpg"),
        ["d-perfil"] = ("Nutriólogo / Nutrióloga", "giros/nutriologo-a.jpg"), ["d-pildoras"] = ("Cosmetóloga / Faciales", "giros/cosmetologa-a.jpg"),
        ["d-cercana"] = ("Psicólogo / Terapeuta", "giros/psicologo-a.jpg"), ["d-consejo"] = ("Contador / Asesor fiscal", "giros/contador-a.jpg"),
        ["d-dossier"] = ("Agente inmobiliario", "giros/inmobiliario-a.jpg"), ["d-editorial"] = ("Oftalmólogo / Optometrista", "giros/optometrista-a.jpg"),
        ["d-formal"] = ("Ginecólogo / Ginecóloga", "giros/ginecologo-a.jpg"), ["d-lineas"] = ("Electricista", "giros/electricista-a.jpg"),
        ["d-membrete"] = ("Asesor financiero", "giros/contador-b.jpg"), ["d-atelier"] = ("Fisioterapeuta", "giros/fisioterapeuta-a.jpg"),
    };

    /// <summary>Foto de ejemplo (ruta dentro de /gfx) para las miniaturas y vistas previas sin datos del cliente.
    /// Con giro, una foto de ese giro; sin giro, la del oficio de ejemplo del diseño.</summary>
    public static string? SamplePhoto(Template t, CardTheme? theme) =>
        !IsDesign(t.Code) ? null
        : GiroFor(theme?.Giro) is { } g ? g.Scenes.Skip(1).FirstOrDefault() ?? g.Scenes.FirstOrDefault()
        : SampleOf.TryGetValue(t.Code, out var s) ? s.Photo : null;
}
