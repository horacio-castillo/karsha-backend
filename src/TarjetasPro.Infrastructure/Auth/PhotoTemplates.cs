using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Templates;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Infrastructure.Auth;

/// <summary>
/// Plantillas «Con foto»: una foto realista del giro (consultorio, taller, salón…) es la protagonista.
/// Seis diseños por giro, con dos fotos que se alternan (wwwroot/gfx/giros, Unsplash; ver CREDITOS.txt).
/// El cliente puede cambiar la foto por la suya con el campo «imagen». Se actualizan al arrancar si cambia su diseño.
/// </summary>
public static class PhotoTemplates
{
    public static async Task SeedAsync(AppDbContext db)
    {
        var rows = await db.Templates.Where(t => t.Code.StartsWith("foto-")).ToListAsync();
        foreach (var fresh in All())
        {
            var row = rows.FirstOrDefault(t => t.Code == fresh.Code);
            if (row is null) { db.Templates.Add(fresh); continue; }
            row.Name = fresh.Name; row.Description = fresh.Description; row.Category = fresh.Category;
            row.Profession = fresh.Profession; row.Html = fresh.Html; row.Css = fresh.Css;
            row.FieldKeys = fresh.FieldKeys; row.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Tono del botón principal: qué se le pide al cliente por WhatsApp.</summary>
    private enum Ask { Cita, Cotiza, Reserva, Escribe }

    /// <summary>Un giro: foto (slug de gfx/giros), color principal y secundario, tipografía de títulos y qué muestra la foto.</summary>
    private record Giro(string Slug, string Name, string Category, string Profession, string Acc, string Acc2,
        string Head, Ask Ask, string Shows);

    private static readonly Giro[] Giros =
    [
        // Salud
        new("doctor", "Doctor", "Salud", "Médico / Doctor", "#0369a1", "#0ea5e9", "Merriweather", Ask.Cita, "consultorio"),
        new("dentista", "Dentista", "Salud", "Dentista", "#0e7490", "#22d3ee", "Poppins", Ask.Cita, "consultorio dental"),
        new("psicologo", "Psicólogo", "Salud", "Psicólogo / Terapeuta", "#3f7d5c", "#86c5a0", "Lora", Ask.Cita, "espacio de terapia"),
        new("nutriologo", "Nutriólogo", "Salud", "Nutriólogo / Nutrióloga", "#4d7c0f", "#84cc16", "Poppins", Ask.Cita, "comida saludable"),
        new("veterinario", "Veterinario", "Salud", "Veterinario", "#0f766e", "#f59e0b", "Poppins", Ask.Cita, "clínica veterinaria"),
        new("fisioterapeuta", "Fisioterapeuta", "Salud", "Fisioterapeuta", "#0f766e", "#38bdf8", "Montserrat", Ask.Cita, "sesión de terapia"),
        new("pediatra", "Pediatra", "Salud", "Pediatra", "#2563eb", "#ec4899", "Poppins", Ask.Cita, "consulta con bebé"),
        new("ginecologo", "Ginecólogo", "Salud", "Ginecólogo / Ginecóloga", "#be185d", "#f472b6", "Lora", Ask.Cita, "consulta prenatal"),
        new("dermatologo", "Dermatólogo", "Salud", "Dermatólogo / Dermatóloga", "#0e7490", "#f472b6", "Lora", Ask.Cita, "tratamiento de piel"),
        new("optometrista", "Optometrista", "Salud", "Oftalmólogo / Optometrista", "#1d4ed8", "#60a5fa", "Montserrat", Ask.Cita, "examen de la vista"),

        // Belleza y bienestar
        new("estilista", "Estilista", "Belleza y bienestar", "Estilista / Maquillista", "#be123c", "#fb7185", "Playfair Display", Ask.Reserva, "salón"),
        new("barbero", "Barbero", "Belleza y bienestar", "Barbero", "#ca8a04", "#facc15", "Oswald", Ask.Reserva, "barbería"),
        new("unas", "Uñas", "Belleza y bienestar", "Manicurista / Uñas", "#db2777", "#f9a8d4", "Playfair Display", Ask.Reserva, "manicura"),
        new("cosmetologa", "Cosmetóloga", "Belleza y bienestar", "Cosmetóloga / Faciales", "#0d9488", "#5eead4", "Lora", Ask.Reserva, "tratamiento facial"),
        new("spa", "Spa", "Belleza y bienestar", "Masajista / Spa", "#3f6212", "#a3e635", "Lora", Ask.Reserva, "masaje"),
        new("gym", "Entrenador", "Belleza y bienestar", "Entrenador personal / Gym", "#dc2626", "#f97316", "Oswald", Ask.Escribe, "entrenamiento"),

        // Oficios
        new("plomero", "Plomero", "Oficios y servicios", "Plomero", "#0369a1", "#f59e0b", "Oswald", Ask.Cotiza, "trabajo de plomería"),
        new("electricista", "Electricista", "Oficios y servicios", "Electricista", "#ca8a04", "#facc15", "Oswald", Ask.Cotiza, "tablero eléctrico"),
        new("mecanico", "Mecánico", "Oficios y servicios", "Mecánico / Taller", "#dc2626", "#f59e0b", "Oswald", Ask.Cotiza, "taller mecánico"),
        new("carpintero", "Carpintero", "Oficios y servicios", "Carpintero", "#a16207", "#eab308", "Oswald", Ask.Cotiza, "taller de carpintería"),
        new("albanil", "Albañil", "Oficios y servicios", "Albañil / Construcción", "#ea580c", "#facc15", "Oswald", Ask.Cotiza, "obra"),
        new("pintor", "Pintor", "Oficios y servicios", "Pintor", "#2563eb", "#f43f5e", "Montserrat", Ask.Cotiza, "pared recién pintada"),
        new("jardinero", "Jardinero", "Oficios y servicios", "Jardinero / Paisajista", "#15803d", "#84cc16", "Montserrat", Ask.Cotiza, "jardín"),
        new("clima", "Aire acondicionado", "Oficios y servicios", "Aire acondicionado / Refrigeración", "#0284c7", "#38bdf8", "Oswald", Ask.Cotiza, "instalación de minisplit"),
        new("limpieza", "Limpieza", "Oficios y servicios", "Limpieza y mantenimiento", "#0891b2", "#84cc16", "Poppins", Ask.Cotiza, "casa limpia"),

        // Profesionales
        new("abogado", "Abogado", "Legal y contable", "Abogado / Notario", "#1e3a8a", "#ca8a04", "Playfair Display", Ask.Escribe, "despacho"),
        new("contador", "Contador", "Legal y contable", "Contador / Asesor fiscal", "#047857", "#34d399", "Merriweather", Ask.Escribe, "oficina contable"),
        new("inmobiliario", "Inmobiliaria", "Comercio", "Agente inmobiliario", "#0369a1", "#ca8a04", "Playfair Display", Ask.Escribe, "casa en venta"),
        new("arquitecto", "Arquitecto", "Arquitectura e ingeniería", "Arquitecto / Ingeniero", "#1d4ed8", "#f59e0b", "Montserrat", Ask.Escribe, "planos"),
        new("fotografo", "Fotógrafo", "Eventos y entretenimiento", "Fotógrafo / Video", "#ca8a04", "#fde047", "Montserrat", Ask.Cotiza, "sesión de fotos"),
    ];

    private static string AskText(Ask a) => a switch
    {
        Ask.Cita => "Agendar cita por WhatsApp",
        Ask.Cotiza => "Cotizar por WhatsApp",
        Ask.Reserva => "Reservar por WhatsApp",
        _ => "Escribir por WhatsApp",
    };

    private static readonly Dictionary<string, string> FontQuery = new()
    {
        ["Merriweather"] = "Merriweather:wght@700",
        ["Poppins"] = "Poppins:wght@600;700",
        ["Lora"] = "Lora:wght@600;700",
        ["Montserrat"] = "Montserrat:wght@700;800",
        ["Oswald"] = "Oswald:wght@500;700",
        ["Playfair Display"] = "Playfair+Display:wght@600;700",
    };

    private static bool IsSerif(string f) => f is "Merriweather" or "Lora" or "Playfair Display";

    private record Layout(string Key, string Label, string Desc, char Photo, string Html, string Css);

    private static readonly Layout[] Layouts =
    [
        new("portada", "Portada", "Foto a lo alto con tu nombre encima", 'a', PortadaHtml, PortadaCss),
        new("ventana", "Ventana", "Foto enmarcada y tu retrato al centro", 'b', VentanaHtml, VentanaCss),
        new("fondo", "Fondo completo", "La foto cubre toda la tarjeta", 'a', FondoHtml, FondoCss),
        new("franja", "Franja", "Franja de foto y fondo oscuro", 'b', FranjaHtml, FranjaCss),
        new("editorial", "Editorial", "Nombre grande y foto vertical, como revista", 'a', EditorialHtml, EditorialCss),
        new("flotante", "Flotante", "Foto arriba y tarjeta blanca encima", 'b', FlotanteHtml, FlotanteCss),
    ];

    public static IEnumerable<Template> All() => Giros.SelectMany(g => Layouts.Select(l => Build(g, l)));

    /// <summary>Fotos de ejemplo por giro (gfx/giros/&lt;slug&gt;-a|b.jpg): la galería las ofrece como portada.</summary>
    internal static IEnumerable<(string Category, string Profession, string Photo)> Photos() =>
        Giros.SelectMany(g => new[] { (g.Category, g.Profession, $"giros/{g.Slug}-a.jpg"), (g.Category, g.Profession, $"giros/{g.Slug}-b.jpg") });

    /// <summary>
    /// Los seis diseños con foto sin giro: colores y letra van en variables (--k-*) que pone la paleta;
    /// [[photo]] y [[ask]] los llena <see cref="ProfessionThemes.Compose"/> con la foto y el giro elegidos.
    /// </summary>
    internal static IEnumerable<(string Key, string Label, string Desc, char Photo, string Html, string Css)> DesignParts() =>
        Layouts.Select(l => (l.Key, l.Label, l.Desc, l.Photo,
            l.Html.Replace("[[actions]]", Actions).Replace("[[sections]]", Sections),
            (Shared + l.Css).Replace("[[acc]]", "var(--k-primary)").Replace("[[acc2]]", "var(--k-accent)")
                .Replace("[[head]]", "var(--k-head)").Replace("[[body]]", "var(--k-body)")));

    private static Template Build(Giro g, Layout l)
    {
        var photo = $"{{{{#imagen}}}}{{{{imagen}}}}{{{{/imagen}}}}{{{{^imagen}}}}{TemplateRenderer.GfxToken}/giros/{g.Slug}-{l.Photo}.jpg{{{{/imagen}}}}";
        var html = l.Html.Replace("[[photo]]", photo).Replace("[[ask]]", AskText(g.Ask))
            .Replace("[[actions]]", Actions).Replace("[[sections]]", Sections);
        var head = IsSerif(g.Head) ? $"'{g.Head}',Georgia,serif" : $"'{g.Head}',system-ui,sans-serif";
        var body = "'Inter',system-ui,-apple-system,'Segoe UI',Roboto,sans-serif";
        var css = $"@import url('https://fonts.googleapis.com/css2?family={FontQuery[g.Head]}&family=Inter:wght@400;500;600;700&display=swap');\n"
            + (Shared + l.Css).Replace("[[acc]]", g.Acc).Replace("[[acc2]]", g.Acc2).Replace("[[head]]", head).Replace("[[body]]", body);
        return new Template
        {
            Name = $"{g.Name} · {l.Label} con foto",
            Code = $"foto-{g.Slug}-{l.Key}",
            Description = $"Con foto · {l.Desc}. Trae una foto de {g.Shows}; puedes cambiarla por la tuya.",
            Category = g.Category,
            Profession = g.Profession,
            Html = html,
            Css = css,
            FieldKeys = string.Join(',', TemplateRenderer.ExtractFields(html)),
        };
    }

    // ---------- Piezas comunes ----------

    private const string Actions = """
        <div class="actions">
              {{#telefono}}<a class="btn" href="tel:{{telefono}}">Llamar</a>{{/telefono}}
              {{#whatsapp2}}<a class="btn" href="https://wa.me/{{whatsapp2}}">WhatsApp 2</a>{{/whatsapp2}}
              {{#email}}<a class="btn" href="mailto:{{email}}">Correo</a>{{/email}}
              {{#web}}<a class="btn" href="{{web}}">Sitio web</a>{{/web}}
              {{#facebook}}<a class="btn" href="{{facebook}}">Facebook</a>{{/facebook}}
              {{#instagram}}<a class="btn" href="{{instagram}}">Instagram</a>{{/instagram}}
              {{#tiktok}}<a class="btn" href="{{tiktok}}">TikTok</a>{{/tiktok}}
              {{#linkedin}}<a class="btn" href="{{linkedin}}">LinkedIn</a>{{/linkedin}}
            </div>
        """;

    private const string Sections = """
        {{#has_servicios}}<section class="svc"><h2>Servicios</h2><ul>{{#servicios}}<li>{{.}}</li>{{/servicios}}</ul></section>{{/has_servicios}}
            {{#ubicacion}}<section class="info"><h2>Ubicación</h2><p>{{ubicacion}}</p>{{#mapa}}<p><a href="{{mapa}}">Ver en el mapa</a></p>{{/mapa}}</section>{{/ubicacion}}
            {{#horarios}}<section class="info"><h2>Horarios</h2><p>{{horarios}}</p></section>{{/horarios}}
        """;

    /// <summary>Base de todos: tipografía, botones, servicios con viñeta de color y secciones.</summary>
    private const string Shared = """
        *{box-sizing:border-box}html{-webkit-text-size-adjust:100%}
        body{margin:0;font-family:[[body]];line-height:1.5}
        h1,h2{font-family:[[head]]}
        .page{position:relative;max-width:440px;margin:0 auto;min-height:100vh;overflow:hidden}
        .ph{display:block;width:100%;height:100%;object-fit:cover}
        .avatar{width:96px;height:96px;border-radius:50%;object-fit:cover;display:block}
        .logo{display:block;max-width:150px;max-height:80px;object-fit:contain}
        .bio{margin:0 0 16px;font-size:.98rem}
        .cta{display:block;text-align:center;padding:15px 16px;border-radius:14px;background:[[acc]];color:#ffffff;text-decoration:none;font-weight:700;font-size:1.02rem;margin:0 0 12px}
        .actions{display:grid;grid-template-columns:1fr 1fr;gap:10px;margin:0 0 8px}
        .btn{display:block;text-align:center;padding:12px 8px;border-radius:12px;text-decoration:none;font-weight:600;font-size:.92rem}
        section{margin:22px 0 0}
        h2{margin:0 0 10px;font-size:.78rem;letter-spacing:.14em;text-transform:uppercase;color:[[acc]];font-family:[[body]];font-weight:700}
        section p{margin:0 0 4px}section a{color:[[acc]];font-weight:600}
        .svc ul{list-style:none;margin:0;padding:0;display:grid;gap:8px}
        .svc li{position:relative;padding:11px 12px 11px 34px;border-radius:12px;font-size:.94rem}
        .svc li::before{content:"";position:absolute;left:13px;top:50%;width:9px;height:9px;margin-top:-4.5px;border-radius:50%;background:[[acc2]]}
        """;

    // ---------- 1. Portada: foto alta con nombre encima, cuerpo blanco ----------

    private const string PortadaHtml = """
        <div class="page">
          <header class="hero">
            <img class="ph" src="[[photo]]" alt="">
            <div class="veil"></div>
            <div class="who">
              {{#foto}}<img class="avatar" src="{{foto}}" alt="{{nombre}}">{{/foto}}
              <h1>{{nombre}}</h1>
              {{#puesto}}<p class="role">{{puesto}}</p>{{/puesto}}
              {{#empresa}}<p class="company">{{empresa}}</p>{{/empresa}}
            </div>
          </header>
          <main class="body">
            {{#logo}}<img class="logo" src="{{logo}}" alt="{{nombre}}">{{/logo}}
            {{#eslogan}}<p class="slogan">{{eslogan}}</p>{{/eslogan}}
            {{#descripcion}}<p class="bio">{{descripcion}}</p>{{/descripcion}}
            {{#whatsapp}}<a class="cta" href="https://wa.me/{{whatsapp}}">[[ask]]</a>{{/whatsapp}}
            [[actions]]
            [[sections]]
          </main>
        </div>
        """;

    private const string PortadaCss = """
        body{background:#e9edf2;color:#0f172a}
        .page{background:#ffffff}
        .hero{position:relative;height:min(68vh,520px);min-height:420px;background:#0f172a}
        .hero .ph{position:absolute;inset:0}
        .veil{position:absolute;inset:0;background:linear-gradient(180deg,rgba(15,23,42,0) 35%,rgba(15,23,42,.88) 100%)}
        .who{position:absolute;left:0;right:0;bottom:0;padding:0 22px 26px;color:#ffffff}
        .who .avatar{width:78px;height:78px;border:3px solid #ffffff;margin:0 0 12px}
        h1{margin:0;font-size:2.15rem;line-height:1.08;text-shadow:0 2px 12px rgba(0,0,0,.35)}
        .role{margin:8px 0 0;display:inline-block;padding:4px 12px;border-radius:999px;background:[[acc]];color:#ffffff;font-weight:600;font-size:.9rem}
        .company{margin:8px 0 0;opacity:.9;font-size:.95rem}
        .body{padding:22px 20px 40px}
        .body .logo{margin:0 0 14px}
        .slogan{margin:0 0 12px;font-family:[[head]];font-size:1.15rem;line-height:1.35;color:[[acc]]}
        .bio{color:#334155}
        .btn{background:#ffffff;color:[[acc]];border:1.5px solid [[acc]]}
        .svc li{background:#f1f5f9}
        .info{padding:14px 16px;border-radius:14px;background:#f1f5f9}
        """;

    // ---------- 2. Ventana: foto enmarcada, retrato al centro, botones en tarjetas ----------

    private const string VentanaHtml = """
        <div class="page">
          <header class="top">
            <div class="frame"><img class="ph" src="[[photo]]" alt=""></div>
            {{#foto}}<img class="avatar" src="{{foto}}" alt="{{nombre}}">{{/foto}}
          </header>
          <div class="who">
            {{#logo}}<img class="logo" src="{{logo}}" alt="{{nombre}}">{{/logo}}
            <h1>{{nombre}}</h1>
            {{#puesto}}<p class="role">{{puesto}}</p>{{/puesto}}
            {{#empresa}}<p class="company">{{empresa}}</p>{{/empresa}}
            {{#eslogan}}<p class="slogan">{{eslogan}}</p>{{/eslogan}}
          </div>
          <main class="body">
            {{#descripcion}}<p class="bio">{{descripcion}}</p>{{/descripcion}}
            {{#whatsapp}}<a class="cta" href="https://wa.me/{{whatsapp}}">[[ask]]</a>{{/whatsapp}}
            [[actions]]
            [[sections]]
          </main>
        </div>
        """;

    private const string VentanaCss = """
        body{background:#f3f5f8;color:#111827}
        .page{background:#f3f5f8;padding:14px 14px 40px}
        .top{position:relative}
        .frame{height:300px;border-radius:26px;overflow:hidden;background:#d8dee6;box-shadow:0 10px 30px rgba(15,23,42,.14)}
        .top .avatar{position:absolute;left:50%;bottom:-52px;width:108px;height:108px;margin-left:-54px;border:5px solid #f3f5f8;box-shadow:0 6px 18px rgba(15,23,42,.18)}
        .who{text-align:center;padding:64px 8px 0}
        .top:not(:has(.avatar))+.who{padding-top:22px}
        .who .logo{margin:0 auto 10px}
        h1{margin:0;font-size:1.95rem;line-height:1.12;color:#111827}
        .role{margin:6px 0 0;color:[[acc]];font-weight:700;font-size:.82rem;letter-spacing:.14em;text-transform:uppercase}
        .company{margin:4px 0 0;color:#4b5563}
        .slogan{margin:12px auto 0;max-width:320px;color:#4b5563;font-style:italic}
        .body{padding:22px 4px 0}
        .bio{text-align:center;color:#374151}
        .btn{background:#ffffff;color:#111827;box-shadow:0 2px 8px rgba(15,23,42,.08);border-bottom:3px solid [[acc2]]}
        .svc li{background:#ffffff;box-shadow:0 2px 8px rgba(15,23,42,.06)}
        .info{padding:14px 16px;border-radius:16px;background:#ffffff;box-shadow:0 2px 8px rgba(15,23,42,.06)}
        """;

    // ---------- 3. Fondo completo: la foto cubre todo, contenido encima ----------

    private const string FondoHtml = """
        <div class="page">
          <img class="ph bgph" src="[[photo]]" alt="">
          <div class="shade"></div>
          <div class="content">
            <header class="who">
              {{#logo}}<img class="logo" src="{{logo}}" alt="{{nombre}}">{{/logo}}
              {{#foto}}<img class="avatar" src="{{foto}}" alt="{{nombre}}">{{/foto}}
              <h1>{{nombre}}</h1>
              {{#puesto}}<p class="role">{{puesto}}</p>{{/puesto}}
              {{#empresa}}<p class="company">{{empresa}}</p>{{/empresa}}
              {{#eslogan}}<p class="slogan">{{eslogan}}</p>{{/eslogan}}
            </header>
            {{#descripcion}}<p class="bio">{{descripcion}}</p>{{/descripcion}}
            {{#whatsapp}}<a class="cta" href="https://wa.me/{{whatsapp}}">[[ask]]</a>{{/whatsapp}}
            [[actions]]
            [[sections]]
          </div>
        </div>
        """;

    private const string FondoCss = """
        body{background:#0b1220;color:#f8fafc}
        .page{background:#0b1220}
        .page{overflow:visible}
        .bgph,.shade{position:fixed;top:0;bottom:0;left:50%;width:min(100%,440px);height:100vh;transform:translateX(-50%)}
        .shade{background:rgba(11,18,32,.18)}
        .content{position:relative;z-index:1;min-height:100vh;padding:max(42vh,260px) 22px 44px;background:linear-gradient(180deg,rgba(11,18,32,0) 0,rgba(11,18,32,0) 18vh,rgba(11,18,32,.86) max(40vh,250px),rgba(11,18,32,.92) 100%)}
        .who{text-align:center;margin:0 0 18px}
        .who .logo{margin:0 auto 14px;max-height:64px}
        .who .avatar{width:104px;height:104px;margin:0 auto 14px;border:3px solid [[acc2]]}
        h1{margin:0;font-size:2.1rem;line-height:1.1;color:#ffffff;text-shadow:0 2px 14px rgba(0,0,0,.4)}
        .role{margin:8px 0 0;color:[[acc2]];font-weight:700;letter-spacing:.06em}
        .company{margin:4px 0 0;color:#e2e8f0}
        .slogan{margin:12px 0 0;color:#e2e8f0;font-style:italic}
        .bio{text-align:center;color:#e2e8f0}
        .btn{background:rgba(255,255,255,.12);color:#ffffff;border:1px solid rgba(255,255,255,.45)}
        h2{color:[[acc2]]}
        section a{color:[[acc2]]}
        .svc li{background:rgba(255,255,255,.1);color:#f8fafc}
        .info{padding:14px 16px;border-radius:14px;background:rgba(255,255,255,.1)}
        """;

    // ---------- 4. Franja: foto en franja con corte diagonal, fondo oscuro y datos en filas ----------

    private const string FranjaHtml = """
        <div class="page">
          <header class="band">
            <img class="ph" src="[[photo]]" alt="">
            <span class="bar"></span>
          </header>
          <div class="who">
            {{#foto}}<img class="avatar" src="{{foto}}" alt="{{nombre}}">{{/foto}}
            <div class="names">
              <h1>{{nombre}}</h1>
              {{#puesto}}<p class="role">{{puesto}}</p>{{/puesto}}
              {{#empresa}}<p class="company">{{empresa}}</p>{{/empresa}}
            </div>
          </div>
          <main class="body">
            {{#logo}}<img class="logo" src="{{logo}}" alt="{{nombre}}">{{/logo}}
            {{#eslogan}}<p class="slogan">{{eslogan}}</p>{{/eslogan}}
            {{#descripcion}}<p class="bio">{{descripcion}}</p>{{/descripcion}}
            {{#whatsapp}}<a class="cta" href="https://wa.me/{{whatsapp}}">[[ask]]</a>{{/whatsapp}}
            [[actions]]
            [[sections]]
          </main>
        </div>
        """;

    private const string FranjaCss = """
        body{background:#0f141b;color:#e5e7eb}
        .page{background:#0f141b}
        .band{position:relative;height:270px;clip-path:polygon(0 0,100% 0,100% 82%,0 100%);background:#1f2937}
        .band .ph{position:absolute;inset:0}
        .bar{position:absolute;left:0;bottom:0;width:100%;height:100%;background:linear-gradient(180deg,rgba(15,20,27,0) 55%,rgba(15,20,27,.55) 100%)}
        .who{display:flex;align-items:center;gap:14px;padding:0 20px;margin-top:-30px;position:relative}
        .who .avatar{flex:none;width:92px;height:92px;border:4px solid #0f141b;outline:2px solid [[acc]]}
        .names{min-width:0;padding-top:30px}
        h1{margin:0;font-size:1.75rem;line-height:1.1;color:#ffffff;overflow-wrap:anywhere}
        .role{margin:6px 0 0;color:[[acc2]];font-weight:700;font-size:.82rem;letter-spacing:.12em;text-transform:uppercase}
        .company{margin:2px 0 0;color:#9ca3af;font-size:.92rem}
        .body{padding:22px 20px 40px}
        .body .logo{margin:0 0 14px}
        .slogan{margin:0 0 12px;padding-left:12px;border-left:3px solid [[acc]];color:#d1d5db}
        .bio{color:#d1d5db}
        .actions{grid-template-columns:1fr}
        .btn{display:flex;justify-content:flex-start;align-items:center;text-align:left;padding:14px 16px;background:#182029;color:#f3f4f6;border:1px solid #263241}
        .btn::after{content:"›";margin-left:auto;color:[[acc2]];font-size:1.3rem;line-height:1}
        .svc li{background:#182029;border:1px solid #263241}
        .info{padding:14px 16px;border-radius:14px;background:#182029;border:1px solid #263241}
        h2{color:[[acc2]]}
        section a{color:[[acc2]]}
        """;

    // ---------- 5. Editorial: nombre grande arriba, foto vertical con retrato encimado ----------

    private const string EditorialHtml = """
        <div class="page">
          <header class="who">
            {{#logo}}<img class="logo" src="{{logo}}" alt="{{nombre}}">{{/logo}}
            {{#puesto}}<p class="role">{{puesto}}</p>{{/puesto}}
            <h1>{{nombre}}</h1>
            {{#empresa}}<p class="company">{{empresa}}</p>{{/empresa}}
          </header>
          <figure class="shot">
            <img class="ph" src="[[photo]]" alt="">
            {{#foto}}<img class="avatar" src="{{foto}}" alt="{{nombre}}">{{/foto}}
          </figure>
          <main class="body">
            {{#eslogan}}<p class="slogan">{{eslogan}}</p>{{/eslogan}}
            {{#descripcion}}<p class="bio">{{descripcion}}</p>{{/descripcion}}
            {{#whatsapp}}<a class="cta" href="https://wa.me/{{whatsapp}}">[[ask]]</a>{{/whatsapp}}
            [[actions]]
            [[sections]]
          </main>
        </div>
        """;

    private const string EditorialCss = """
        body{background:#ffffff;color:#1c1917}
        .page{background:#ffffff;padding:30px 22px 44px}
        .who .logo{margin:0 0 18px;max-height:56px}
        .role{margin:0 0 10px;display:flex;align-items:center;gap:10px;color:[[acc]];font-weight:700;font-size:.78rem;letter-spacing:.16em;text-transform:uppercase}
        .role::before{content:"";width:28px;height:2px;background:[[acc]];flex:none}
        h1{margin:0;font-size:2.6rem;line-height:1.02;letter-spacing:-.01em;color:#1c1917;overflow-wrap:anywhere}
        .company{margin:10px 0 0;color:#57534e}
        .shot{position:relative;margin:24px 0 0;height:380px;border-radius:4px 60px 4px 4px;overflow:visible}
        .shot .ph{border-radius:4px 60px 4px 4px}
        .shot .avatar{position:absolute;left:16px;bottom:-34px;width:90px;height:90px;border:4px solid #ffffff;box-shadow:0 6px 16px rgba(0,0,0,.18)}
        .body{padding-top:50px}
        .shot:not(:has(.avatar))+.body{padding-top:24px}
        .slogan{margin:0 0 14px;font-family:[[head]];font-size:1.3rem;line-height:1.35;color:#1c1917}
        .bio{color:#44403c}
        .cta{border-radius:4px}
        .actions{grid-template-columns:1fr;gap:0;border-top:1px solid #e7e5e4}
        .btn{text-align:left;padding:14px 2px;border-radius:0;border-bottom:1px solid #e7e5e4;color:#1c1917;background:transparent;font-size:1rem}
        .btn::after{content:"→";float:right;color:[[acc]]}
        .svc li{background:#f5f5f4;border-radius:4px}
        .info{border-top:2px solid [[acc]];padding-top:12px}
        """;

    // ---------- 6. Flotante: foto arriba, tarjeta blanca encima con todo lo principal ----------

    private const string FlotanteHtml = """
        <div class="page">
          <header class="hero"><img class="ph" src="[[photo]]" alt=""></header>
          <div class="card">
            {{#foto}}<img class="avatar" src="{{foto}}" alt="{{nombre}}">{{/foto}}
            {{#logo}}<img class="logo" src="{{logo}}" alt="{{nombre}}">{{/logo}}
            <h1>{{nombre}}</h1>
            {{#puesto}}<p class="role">{{puesto}}</p>{{/puesto}}
            {{#empresa}}<p class="company">{{empresa}}</p>{{/empresa}}
            {{#eslogan}}<p class="slogan">{{eslogan}}</p>{{/eslogan}}
            {{#descripcion}}<p class="bio">{{descripcion}}</p>{{/descripcion}}
            {{#whatsapp}}<a class="cta" href="https://wa.me/{{whatsapp}}">[[ask]]</a>{{/whatsapp}}
            [[actions]]
          </div>
          <main class="body">
            [[sections]]
          </main>
        </div>
        """;

    private const string FlotanteCss = """
        body{background:#e8edf3;color:#0f172a}
        .page{background:#e8edf3;padding-bottom:40px}
        .hero{height:330px;background:#cbd5e1}
        .card{position:relative;margin:-96px 16px 0;padding:22px 18px 18px;border-radius:24px;background:#ffffff;text-align:center;box-shadow:0 14px 36px rgba(15,23,42,.16)}
        .card .avatar{width:104px;height:104px;margin:-74px auto 12px;border:5px solid #ffffff;box-shadow:0 6px 16px rgba(15,23,42,.16)}
        .card .logo{margin:0 auto 10px}
        h1{margin:0;font-size:1.85rem;line-height:1.12;color:#0f172a}
        .role{margin:6px 0 0;color:[[acc]];font-weight:700}
        .company{margin:2px 0 0;color:#64748b}
        .slogan{margin:12px 0 0;color:#475569;font-style:italic}
        .bio{margin:14px 0 16px;color:#334155}
        .cta{margin-top:16px}
        .btn{background:#f1f5f9;color:#0f172a}
        .body{padding:0 16px}
        .svc li{background:#ffffff}
        .info{padding:14px 16px;border-radius:16px;background:#ffffff}
        """;
}
