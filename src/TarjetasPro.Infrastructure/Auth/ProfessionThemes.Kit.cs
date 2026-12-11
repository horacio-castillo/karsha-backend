using TarjetasPro.Application.Templates;

namespace TarjetasPro.Infrastructure.Auth;

/// <summary>
/// Diseños «Kit» (diciembre 2026): seis tarjetas con jerarquía clara para todas las profesiones.
/// Un solo botón protagonista (WhatsApp con el verbo del giro), accesos chicos (Llamar, Cómo llegar, Correo),
/// redes en una fila de íconos, foto o arte de protagonista y «Guardar contacto». Sin emojis.
/// Cada profesión solo cambia color, letra, foto de portada, ícono y textos.
/// </summary>
public static partial class ProfessionThemes
{
    /// <summary>Marcador del botón «Guardar contacto»: el renderizador lo cambia por el enlace al vCard.</summary>
    public const string VCardMarker = TemplateRenderer.VCardMarker;

    // ---------- Datos por profesión: foto de portada (wwwroot/gfx), ícono de oficio y verbo del botón ----------

    /// <summary>Foto de portada por profesión cuando el cliente no sube la suya (Unsplash, ver gfx/giros/CREDITOS.txt).</summary>
    private static readonly Dictionary<string, string> Covers = new()
    {
        ["doctor-formal"] = "giros/doctor-a.jpg", ["pediatra-dulce"] = "giros/pediatra-a.jpg", ["dentista-fresco"] = "giros/dentista-a.jpg",
        ["psicologo-calma"] = "giros/psicologo-a.jpg", ["veterinario-patitas"] = "giros/veterinario-a.jpg", ["nutriologo-fresco"] = "giros/nutriologo-a.jpg",
        ["cardiologo-latido"] = "giros/doctor-b.jpg", ["dermatologo-piel"] = "giros/dermatologo-a.jpg", ["ginecologa-rosa"] = "giros/ginecologo-a.jpg",
        ["optica-claro"] = "giros/optometrista-a.jpg", ["traumatologo-fuerza"] = "giros/fisioterapeuta-b.jpg", ["fisioterapia-movimiento"] = "giros/fisioterapeuta-a.jpg",
        ["enfermeria-cuidado"] = "giros/doctor-b.jpg", ["psiquiatra-serenidad"] = "giros/psicologo-b.jpg", ["cirujano-estetica"] = "giros/dermatologo-b.jpg",
        ["neurologo-mente"] = "giros/doctor-a.jpg", ["urologo-azul"] = "giros/doctor-b.jpg", ["otorrino-sonido"] = "giros/doctor-a.jpg",
        ["endocrinologo-balance"] = "giros/nutriologo-b.jpg",
        ["abogado-clasico"] = "giros/abogado-a.jpg", ["contador-serio"] = "giros/contador-a.jpg", ["asesor-financiero"] = "giros/contador-b.jpg",
        ["seguros-proteccion"] = "giros/abogado-b.jpg", ["perito-valuador"] = "giros/inmobiliario-a.jpg",
        ["estilista-glam"] = "giros/estilista-a.jpg", ["barbero-oscuro"] = "giros/barbero-a.jpg", ["manicurista-unas"] = "giros/unas-a.jpg",
        ["spa-masajes"] = "giros/spa-a.jpg", ["entrenador-fuerza"] = "giros/gym-a.jpg", ["yoga-armonia"] = "giros/spa-b.jpg",
        ["cosmetologia-rostro"] = "giros/cosmetologa-a.jpg",
        ["restaurante-rustico"] = "comida/cortes-plato.jpg", ["pasteleria-dulce"] = "comida/pastel-fresa.jpg", ["taqueria-sabor"] = "comida/tacos-plato.jpg",
        ["panaderia-horno"] = "comida/pan-canasta.jpg", ["cafeteria-grano"] = "comida/capuchino.jpg", ["banquetes-fiesta"] = "comida/mole.jpg",
        ["arquitecto-plano"] = "giros/arquitecto-a.jpg", ["ingeniero-civil"] = "giros/albanil-b.jpg", ["interiorismo-calido"] = "giros/arquitecto-b.jpg",
        ["topografo-terreno"] = "giros/albanil-a.jpg", ["ingeniero-mecanico"] = "giros/mecanico-b.jpg",
        ["mecanico-taller"] = "giros/mecanico-a.jpg", ["albanil-obra"] = "giros/albanil-a.jpg", ["servicios-generales"] = "giros/pintor-b.jpg",
        ["plomero-agua"] = "giros/plomero-a.jpg", ["electricista-voltaje"] = "giros/electricista-a.jpg", ["carpintero-madera"] = "giros/carpintero-a.jpg",
        ["jardinero-verde"] = "giros/jardinero-a.jpg", ["herrero-fuego"] = "giros/mecanico-b.jpg", ["pintor-color"] = "giros/pintor-a.jpg",
        ["aire-acondicionado"] = "giros/clima-a.jpg", ["limpieza-brillo"] = "giros/limpieza-a.jpg", ["fumigador-control"] = "giros/limpieza-b.jpg",
        ["fotografo-estudio"] = "giros/fotografo-a.jpg", ["inmobiliaria-llave"] = "giros/inmobiliario-a.jpg",
    };

    /// <summary>Ícono de línea del oficio (wwwroot/gfx/of-*.svg) para el diseño Oficio.</summary>
    private static string IconFor(Theme t) => t.Code switch
    {
        "dentista-fresco" => "of-diente",
        "plomero-agua" or "mecanico-taller" or "cerrajero-llave" or "servicios-generales" or "aire-acondicionado" => "of-llave",
        "electricista-voltaje" => "of-rayo",
        "albanil-obra" or "carpintero-madera" or "herrero-fuego" or "ingeniero-civil" or "pintor-color" => "of-martillo",
        "estilista-glam" or "barbero-oscuro" or "costurera-aguja" or "manicurista-unas" => "of-tijeras",
        "fotografo-estudio" => "of-camara",
        "tecnico-computadoras" or "reparacion-celulares" or "desarrollador-codigo" or "ingeniero-industrial" or "ingeniero-mecanico" => "of-engrane",
        "mecanico-taller-auto" => "of-auto",
        _ => t.Category switch
        {
            "Salud" => "of-corazon-cruz",
            "Legal y contable" => "of-balanza",
            "Belleza y bienestar" => "of-tijeras",
            "Comida" => "of-cubiertos",
            "Arquitectura e ingeniería" or "Comercio" => "of-casa",
            "Eventos y entretenimiento" => "of-camara",
            _ => "of-llave",
        },
    };

    /// <summary>El verbo del botón principal según el giro: «Agenda tu cita», «Pide tu cotización», «Haz tu pedido».</summary>
    private static string CtaFor(Theme t) => t.Code switch
    {
        "farmacia-verde" or "tienda-colorida" or "floreria-petalos" or "boutique-moda" => "Haz tu pedido",
        "fotografo-estudio" or "dj-neon" or "mariachi-fiesta" or "payaso-circo" or "animador-fiesta" or "organizador-eventos" => "Cotiza tu evento",
        "inmobiliaria-llave" => "Pregunta por una propiedad",
        _ => t.Category switch
        {
            "Salud" => "Agenda tu cita",
            "Legal y contable" => "Agenda una consulta",
            "Belleza y bienestar" => "Aparta tu cita",
            "Comida" => "Haz tu pedido",
            "Educación" => "Pide informes",
            "Arquitectura e ingeniería" or "Oficios y servicios" => "Pide tu cotización",
            "Eventos y entretenimiento" => "Cotiza tu evento",
            _ => "Escríbenos por WhatsApp",
        },
    };

    /// <summary>Foto de portada: la que suba el cliente (campo imagen) o la del giro. Vacío si no hay ninguna.</summary>
    private static string CoverImg(Theme t, string? scene = null) =>
        (scene ?? Covers.GetValueOrDefault(t.Code)) is { } c
            ? $"<img class=\"cover\" src=\"{{{{#imagen}}}}{{{{imagen}}}}{{{{/imagen}}}}{{{{^imagen}}}}{TemplateRenderer.GfxToken}/{c}{{{{/imagen}}}}\" alt=\"\">"
            : "{{#imagen}}<img class=\"cover\" src=\"{{imagen}}\" alt=\"\">{{/imagen}}";

    /// <summary>Clase « none» cuando no hay foto de portada (ni del cliente ni del giro).</summary>
    private static string NoCover(Theme t, string? scene = null) => scene is not null || Covers.ContainsKey(t.Code) ? "" : "{{^imagen}} none{{/imagen}}";

    /// <summary>Cambia los marcadores propios del Kit en el HTML de una profesión.</summary>
    private static string KitHtml(string html, Theme t, string? scene = null) => html
        .Replace("[[coverimg]]", CoverImg(t, scene))
        .Replace("[[nocover]]", NoCover(t, scene))
        .Replace("[[cta]]", CtaFor(t))
        .Replace("[[icon]]", $"<img src=\"{TemplateRenderer.GfxToken}/{IconFor(t)}.svg\" alt=\"\">");

    // ---------- Piezas comunes ----------

    private const string IcUserPlus = "<svg class=\"ic\" viewBox=\"0 0 24 24\" aria-hidden=\"true\"><circle cx=\"9\" cy=\"8\" r=\"4\"/><path d=\"M2 21a7 7 0 0 1 14 0M19 8v6M16 11h6\"/></svg>";

    private const string KitCta = "{{#whatsapp}}<a class=\"cta btn\" href=\"https://wa.me/{{whatsapp}}\">[[cta]]</a>{{/whatsapp}}\n";

    private const string KitQuick =
        "<nav class=\"quick\">{{#telefono}}<a class=\"btn q\" href=\"tel:{{telefono}}\">" + IcPhone + "<span>Llamar</span></a>{{/telefono}}" +
        "{{#mapa}}<a class=\"btn q\" href=\"{{mapa}}\">" + IcPin + "<span>Cómo llegar</span></a>{{/mapa}}" +
        "{{#email}}<a class=\"btn q\" href=\"mailto:{{email}}\">" + IcMail + "<span>Correo</span></a>{{/email}}</nav>\n";

    private const string KitSocial =
        "<nav class=\"soc\">{{#instagram}}<a class=\"btn so\" href=\"{{instagram}}\" aria-label=\"Instagram\"></a>{{/instagram}}" +
        "{{#facebook}}<a class=\"btn so\" href=\"{{facebook}}\" aria-label=\"Facebook\"></a>{{/facebook}}" +
        "{{#tiktok}}<a class=\"btn so\" href=\"{{tiktok}}\" aria-label=\"TikTok\">" + IcTikTok + "</a>{{/tiktok}}" +
        "{{#linkedin}}<a class=\"btn so\" href=\"{{linkedin}}\" aria-label=\"LinkedIn\">" + IcIn + "</a>{{/linkedin}}" +
        "{{#web}}<a class=\"btn so\" href=\"{{web}}\" aria-label=\"Sitio web\">" + IcWeb + "</a>{{/web}}" +
        "{{#whatsapp2}}<a class=\"btn so\" href=\"https://wa.me/{{whatsapp2}}\" aria-label=\"Otro WhatsApp\"></a>{{/whatsapp2}}</nav>\n";

    private const string KitSvcOpen = "{{#has_servicios}}<section class=\"svc\"><h2>";
    private const string KitSvcClose = "</h2><ul>{{#servicios}}<li>{{.}}</li>{{/servicios}}</ul></section>{{/has_servicios}}\n";

    private const string KitInfo =
        "{{#ubicacion}}<section class=\"loc\"><h2>Ubicación</h2><p class=\"irow\">" + IcPin + "<span>{{ubicacion}}</span></p>{{#mapa}}<a class=\"maplink\" href=\"{{mapa}}\">Ver en el mapa</a>{{/mapa}}</section>{{/ubicacion}}\n" +
        "{{#horarios}}<section class=\"hrs\"><h2>Horario</h2><p class=\"irow\">" + IcClock + "<span>{{horarios}}</span></p></section>{{/horarios}}\n";

    private const string KitSave = VCardMarker + "\n";

    private const string KitTail = KitSvcOpen + "Servicios" + KitSvcClose + KitInfo + KitSocial + KitSave;
    private const string KitTailMenu = KitSvcOpen + "Lo más pedido" + KitSvcClose + KitInfo + KitSocial + KitSave;

    private const string NameBlock =
        "<h1>{{nombre}}</h1>\n{{#puesto}}<p class=\"role\">{{puesto}}</p>{{/puesto}}\n";

    private const string Bio = "{{#descripcion}}<p class=\"bio\">{{descripcion}}</p>{{/descripcion}}\n";

    // ---------- 1 · Portada: la foto ocupa media pantalla y el nombre va encima del degradado ----------

    private const string RetratoHtml =
        "<div class=\"page kit rt\">\n<header>\n" +
        "<div class=\"hero[[nocover]]{{#foto}} has{{/foto}}\">{{#foto}}<img class=\"photo\" src=\"{{foto}}\" alt=\"{{nombre}}\">{{/foto}}{{^foto}}[[coverimg]]{{/foto}}</div>\n" +
        "<div class=\"in id\">{{#logo}}<img class=\"logo\" src=\"{{logo}}\" alt=\"\">{{/logo}}\n" + NameBlock +
        "{{#empresa}}<p class=\"company\">{{empresa}}</p>{{/empresa}}\n</div>\n</header>\n" +
        "<div class=\"in\">\n" + Bio + KitCta + KitQuick + KitTail + "</div>\n</div>";

    private const string RetratoCss = """
        .rt .hero{position:relative;height:380px;margin:0 0 -110px;overflow:hidden;background:linear-gradient(150deg,[[primary]],[[accent]])}
        .rt .hero img{display:block;width:100%;height:100%;object-fit:cover;object-position:center 22%}
        .rt .hero::after{content:"";position:absolute;inset:0;background:linear-gradient(180deg,transparent 38%,color-mix(in srgb,[[bg]] 72%,transparent) 70%,[[bg]] 96%)}
        .rt .hero.none{height:230px;margin-bottom:-56px}
        .rt .hero.none::before{content:"";position:absolute;right:-60px;top:-70px;width:240px;height:240px;border-radius:50%;border:34px solid rgba(255,255,255,.14)}
        .rt .id{position:relative;z-index:2}
        .rt .logo{display:block;max-width:150px;max-height:72px;margin:0 0 12px;object-fit:contain}
        .rt h1{font-size:2.3rem;color:[[text]]}
        .rt .role{color:[[primary]]}
        """;

    // ---------- 2 · Perfil: banda de color (con la foto del giro tenue), retrato redondo y todo centrado ----------

    private const string TarjetaHtml =
        "<div class=\"page kit pf\">\n<header>\n" +
        "<div class=\"band\">[[coverimg]]{{#empresa}}<p class=\"kick\">{{empresa}}</p>{{/empresa}}</div>\n" +
        "{{#foto}}<img class=\"avatar\" src=\"{{foto}}\" alt=\"{{nombre}}\">{{/foto}}{{^foto}}{{#logo}}<img class=\"avatar logo\" src=\"{{logo}}\" alt=\"{{nombre}}\">{{/logo}}{{/foto}}\n" +
        "<div class=\"in id\">" + NameBlock + "</div>\n</header>\n" +
        "<div class=\"in\">\n" + Bio + KitCta + KitQuick + KitTail + "</div>\n</div>";

    private const string TarjetaCss = """
        .pf .band{position:relative;height:160px;overflow:hidden;background:linear-gradient(135deg,[[primary]],color-mix(in srgb,[[primary]] 55%,[[accent]]))}
        .pf .band .cover{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;opacity:.26;mix-blend-mode:luminosity}
        .pf .band::after{content:"";position:absolute;right:-48px;top:-64px;width:200px;height:200px;border-radius:50%;border:26px solid rgba(255,255,255,.13)}
        .pf .kick{position:absolute;left:20px;top:20px;z-index:1;margin:0;color:#fff;font:700 .7rem/1.3 [[body]];letter-spacing:.2em;text-transform:uppercase}
        .pf .avatar{position:relative;z-index:2;display:block;width:128px;height:128px;margin:-64px auto 0;border-radius:50%;border:5px solid [[bg]];object-fit:cover;background:[[surface]];box-shadow:0 12px 26px -12px color-mix(in srgb,[[primary]] 70%,transparent)}
        .pf .avatar.logo{object-fit:contain;padding:12px}
        .pf .id{text-align:center;padding-top:14px}
        .pf .id h1{font-size:1.95rem}
        .pf .role{color:[[primary]]}
        .pf .bio{text-align:center}
        .pf .svc ul{justify-content:center}
        """;

    // ---------- 3 · Audaz: fondo oscuro, foto arriba, nombre enorme en mayúsculas y lista con líneas ----------

    private const string AudazHtml =
        "<div class=\"page kit az\">\n<header>\n" +
        "<div class=\"banner[[nocover]]\">[[coverimg]]</div>\n" +
        "<div class=\"in id\">{{#foto}}<img class=\"avatar\" src=\"{{foto}}\" alt=\"{{nombre}}\">{{/foto}}\n" +
        "{{#empresa}}<p class=\"badge\">{{empresa}}</p>{{/empresa}}\n" + NameBlock + "</div>\n</header>\n" +
        "<div class=\"in\">\n" + Bio + KitCta + KitQuick + KitTail + "</div>\n</div>";

    private const string AudazCss = """
        body{background:#111214}
        .az{color:#f4f4f5}
        .az .banner{position:relative;height:240px;overflow:hidden;background:[[primary]]}
        .az .banner img{display:block;width:100%;height:100%;object-fit:cover}
        .az .banner::after{content:"";position:absolute;inset:0;background:linear-gradient(180deg,rgba(17,18,20,.05) 30%,#111214 100%)}
        .az .banner.none{height:170px;background:#111214}
        .az .banner.none::before{content:"";position:absolute;left:-20px;right:-20px;top:-40px;height:150px;background:[[primary]];transform:skewY(-7deg);transform-origin:left}
        .az .id{position:relative;z-index:2;margin-top:-58px}
        .az .avatar{display:block;width:76px;height:76px;margin:0 0 12px;border-radius:18px;object-fit:cover;border:3px solid [[accent]]}
        .az .badge{display:inline-block;margin:0;padding:5px 10px;border-radius:4px;background:[[accent]];color:#111;font:800 .7rem/1.25 [[body]];letter-spacing:.14em;text-transform:uppercase}
        .az h1{margin-top:12px;font-family:'Anton',[[head]];font-weight:400;font-size:3.1rem;line-height:.95;text-transform:uppercase;letter-spacing:.01em;color:#fff}
        .az .role{color:[[accent]]}
        .az .bio{color:#a8a29e}
        .az .cta{background:[[accent]];color:#111;box-shadow:none}
        .az a.q{background:#1c1d21;border:1px solid #2b2c31;color:#e7e5e4}
        .az a.q .ic,.az .irow .ic{color:[[accent]]}
        .az h2{color:[[accent]]}
        .az .svc ul{display:block}
        .az .svc li{display:block;padding:11px 0;border-radius:0;border-bottom:1px solid #27282c;background:none;font-weight:500}
        .az a.so{background:#1c1d21;color:#f4f4f5}
        .az .maplink{color:[[accent]]!important}
        .az a.save{border-color:#3a3b40;color:#f4f4f5}
        """;

    // ---------- 4 · Oficio: encabezado de color con la herramienta del oficio y servicios en mosaico ----------

    private const string OficioHtml =
        "<div class=\"page kit of\">\n<header class=\"hd\">[[coverimg]]<span class=\"tool\">[[icon]]</span>\n" +
        "{{#foto}}<img class=\"avatar\" src=\"{{foto}}\" alt=\"{{nombre}}\">{{/foto}}\n" +
        "{{#eslogan}}<p class=\"tag\">{{eslogan}}</p>{{/eslogan}}\n" + NameBlock +
        "{{#empresa}}<p class=\"company\">{{empresa}}</p>{{/empresa}}\n</header>\n" +
        "<div class=\"box\">\n" + Bio + KitCta + KitQuick + "</div>\n" +
        "<div class=\"in\">\n" + KitTail + "</div>\n</div>";

    private const string OficioCss = """
        .of .hd{position:relative;padding:28px 20px 70px;overflow:hidden;background:[[primary]];color:#fff}
        .of .hd>*{position:relative;z-index:1}
        .of .hd .cover{position:absolute;inset:0;z-index:0;width:100%;height:100%;object-fit:cover;opacity:.2}
        .of .hd::after{content:"";position:absolute;right:-50px;bottom:-80px;width:220px;height:220px;border-radius:50%;background:rgba(255,255,255,.08)}
        .of .tool{position:absolute;right:20px;top:26px;display:grid;place-items:center;width:62px;height:62px;border-radius:18px;background:#fff;box-shadow:0 10px 22px -10px rgba(0,0,0,.45)}
        .of .tool img{width:34px;height:34px;opacity:.85}
        .of .avatar{display:block;width:64px;height:64px;margin:0 0 14px;border-radius:50%;object-fit:cover;border:3px solid rgba(255,255,255,.7)}
        .of .tag{display:inline-flex;align-items:center;gap:7px;margin:0;padding:5px 11px;border-radius:999px;background:rgba(255,255,255,.16);font-size:.76rem;font-weight:700}
        .of .tag::before{content:"";width:7px;height:7px;border-radius:50%;background:#4ade80}
        .of h1{max-width:78%;margin-top:14px;color:#fff;font-size:2.2rem}
        .of .role{color:#fff;opacity:.86}
        .of .company{color:#fff;opacity:.72}
        .of .box{position:relative;z-index:2;margin:-46px 14px 0;padding:16px;border-radius:18px;background:[[surface]];box-shadow:0 16px 32px -18px rgba(15,23,42,.45)}
        .of .box .bio{margin:0 0 2px}
        .of .svc ul{display:grid;grid-template-columns:1fr 1fr;gap:8px}
        .of .svc li{display:flex;align-items:center;gap:8px;padding:11px 10px;border-radius:12px;border:1px solid color-mix(in srgb,[[text]] 10%,transparent);background:[[surface]];font-size:.84rem;line-height:1.25}
        .of .svc li::before{content:""!important;flex:none;width:18px;height:18px;border-radius:50%;background:[[primary]] url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='white' stroke-width='3.2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M6 12.5l4 4 8-9'/%3E%3C/svg%3E") center/11px no-repeat}
        """;

    // ---------- 5 · Elegante: serif grande, mucho aire, regla fina y lista con rombos ----------

    private const string EleganteHtml =
        "<div class=\"page kit el\">\n<header class=\"in\">\n" +
        "{{#foto}}<img class=\"avatar\" src=\"{{foto}}\" alt=\"{{nombre}}\">{{/foto}}{{^foto}}{{#logo}}<img class=\"logo\" src=\"{{logo}}\" alt=\"\">{{/logo}}{{/foto}}\n" +
        "{{#empresa}}<p class=\"kick\">{{empresa}}</p>{{/empresa}}\n" + NameBlock + "<i class=\"rule\"></i>\n</header>\n" +
        "<div class=\"in\">\n" + Bio + KitCta + KitQuick + KitTail + "</div>\n</div>";

    private const string EleganteCss = """
        .el{padding-top:64px}
        body:has(.tp-art .a-top) .el{padding-top:clamp(140px,44vw,190px)}
        .el .avatar{display:block;width:92px;height:92px;margin:0 0 18px;padding:3px;border-radius:50%;object-fit:cover;border:1.5px solid color-mix(in srgb,[[accent]] 70%,transparent)}
        .el .logo{display:block;max-width:160px;max-height:76px;margin:0 0 18px;object-fit:contain}
        .el .kick{margin:0 0 10px;color:[[accent]];font:700 .7rem/1.3 [[body]];letter-spacing:.26em;text-transform:uppercase}
        .el h1{font-family:'DM Serif Display',[[head]];font-weight:400;font-size:2.55rem;line-height:1.02;color:[[text]]}
        .el .role{margin-top:8px;font-family:'DM Serif Display',[[head]];font-style:italic;font-weight:400;font-size:1.1rem;color:[[accent]]}
        .el .rule{display:block;height:1px;margin:20px 0 0;background:color-mix(in srgb,[[text]] 18%,transparent)}
        .el .cta{background:[[text]];box-shadow:none}
        .el a.q{background:transparent;border:1px solid color-mix(in srgb,[[text]] 18%,transparent);color:[[text]]}
        .el h2{color:[[accent]]}
        .el .svc ul{display:block}
        .el .svc li{display:flex;align-items:center;gap:12px;padding:10px 0;border-radius:0;border-bottom:1px dashed color-mix(in srgb,[[text]] 20%,transparent);background:none;font-weight:500}
        .el .svc li::before{content:""!important;flex:none;width:6px;height:6px;transform:rotate(45deg);background:[[accent]]}
        .el a.so{background:transparent;border:1px solid color-mix(in srgb,[[text]] 18%,transparent);color:[[text]]}
        .el a.save{border-color:[[text]];color:[[text]]}
        """;

    // ---------- 6 · Sabor: foto del producto, logo encimado, nombre en letra de cartel y lista tipo menú ----------

    private const string SaborHtml =
        "<div class=\"page kit sb\">\n<header>\n" +
        "<div class=\"banner[[nocover]]\">[[coverimg]]</div>\n" +
        "{{#logo}}<span class=\"mark\"><img src=\"{{logo}}\" alt=\"\"></span>{{/logo}}{{^logo}}{{#foto}}<span class=\"mark\"><img class=\"ph\" src=\"{{foto}}\" alt=\"\"></span>{{/foto}}{{/logo}}\n" +
        // En comida y comercio manda el nombre del negocio; la persona va abajo, chica.
        "<div class=\"in id\">{{#empresa}}<h1>{{empresa}}</h1>\n<p class=\"who\">{{nombre}}{{#puesto}} · {{puesto}}{{/puesto}}</p>{{/empresa}}" +
        "{{^empresa}}" + NameBlock + "{{/empresa}}\n{{#eslogan}}<p class=\"slogan\">{{eslogan}}</p>{{/eslogan}}\n</div>\n</header>\n" +
        "<div class=\"in\">\n" + Bio + KitCta + KitQuick + KitTailMenu + "</div>\n</div>";

    private const string SaborCss = """
        .sb .banner{position:relative;height:220px;overflow:hidden;background:[[primary]]}
        .sb .banner img{display:block;width:100%;height:100%;object-fit:cover}
        .sb .banner.none{height:150px;background:repeating-linear-gradient(135deg,[[primary]] 0 18px,color-mix(in srgb,[[primary]] 86%,#fff) 18px 36px)}
        .sb .mark{position:relative;z-index:2;display:grid;place-items:center;width:90px;height:90px;margin:-46px 0 0 20px;border-radius:24px;border:4px solid [[bg]];background:#fff;overflow:hidden;box-shadow:0 10px 22px -12px rgba(0,0,0,.45)}
        .sb .mark img{width:100%;height:100%;object-fit:contain;padding:8px}
        .sb .mark img.ph{object-fit:cover;padding:0}
        .sb .id{padding-top:16px}
        .sb h1{font-family:'Anton',[[head]];font-weight:400;font-size:2.5rem;line-height:1;text-transform:uppercase;letter-spacing:.01em;color:color-mix(in srgb,[[primary]] 72%,#000)}
        .sb .role{color:[[primary]]}
        .sb .who{margin:6px 0 0;color:[[primary]];font-weight:700}
        .sb .slogan{margin:6px 0 0;font-style:italic;color:[[muted]]}
        .sb a.q{background:color-mix(in srgb,[[accent]] 22%,[[surface]]);color:color-mix(in srgb,[[primary]] 80%,#000)}
        .sb .svc ul{display:block}
        .sb .svc li{display:block;padding:11px 0;border-radius:0;border-bottom:1px dotted color-mix(in srgb,[[primary]] 45%,transparent);background:none;font-weight:600}
        """;

    /// <summary>Estilos comunes del Kit (van antes de los de cada diseño).</summary>
    private const string KitCss = """
        .page.kit{padding:0 0 44px}
        .kit .in{padding:0 20px}
        .kit h1{margin:0;line-height:1.08;letter-spacing:-.01em}
        .kit .role{margin:6px 0 0;font-weight:700;font-size:1rem}
        .kit .company{margin:3px 0 0;color:[[muted]];font-weight:600}
        .kit .bio{margin:16px 0 0;line-height:1.55;color:color-mix(in srgb,currentColor 84%,transparent)}
        .kit .cta{display:flex;align-items:center;justify-content:center;gap:.55em;margin:18px 0 0;padding:15px 16px;border-radius:14px;background:#16a34a;color:#fff;text-decoration:none;font:700 1.02rem/1.2 [[body]];box-shadow:0 10px 20px -12px rgba(22,163,74,.9)}
        .kit .cta::before{margin:0!important;width:1.3em!important;height:1.3em!important}
        .kit .quick{display:grid;grid-auto-flow:column;grid-auto-columns:1fr;gap:8px;margin:10px 0 0}
        .kit .quick:empty,.kit .soc:empty{display:none}
        .kit a.q{display:flex;flex-direction:column;align-items:center;justify-content:center;gap:6px;padding:12px 4px;border-radius:13px;background:color-mix(in srgb,[[primary]] 9%,[[surface]]);color:[[primary]];text-decoration:none;font-weight:600;font-size:.78rem}
        .kit .ic{width:20px;height:20px;flex:none;fill:none;stroke:currentColor;stroke-width:2;stroke-linecap:round;stroke-linejoin:round}
        .kit section{margin:24px 0 0}
        .kit h2{margin:0 0 10px;font:800 .72rem/1.2 [[body]];letter-spacing:.16em;text-transform:uppercase;color:[[primary]]}
        .kit h2::after{display:none}
        .kit .svc ul{display:flex;flex-wrap:wrap;gap:7px;margin:0;padding:0;list-style:none}
        .kit .svc li{padding:8px 13px;border-radius:999px;background:color-mix(in srgb,[[accent]] 18%,[[surface]]);font-size:.86rem;font-weight:600}
        .kit .svc li::before{content:none!important}
        .kit .irow{display:flex;align-items:flex-start;gap:10px;margin:0;line-height:1.5}
        .kit .irow .ic{width:18px;height:18px;margin-top:2px;color:[[primary]]}
        .kit .irow span{white-space:pre-line}
        .kit .maplink{display:inline-block;margin:8px 0 0 28px;color:[[primary]];font-weight:700;font-size:.88rem}
        .kit .soc{display:flex;flex-wrap:wrap;justify-content:center;gap:10px;margin:26px 0 0}
        .kit a.so{display:grid;place-items:center;width:44px;height:44px;border-radius:50%;background:color-mix(in srgb,[[primary]] 10%,[[surface]]);color:[[primary]];text-decoration:none}
        .kit a.so::before{margin:0!important;width:20px!important;height:20px!important}
        .kit a.save{display:flex;align-items:center;justify-content:center;gap:8px;margin:18px 0 0;padding:13px;border-radius:13px;border:1.5px solid [[primary]];color:[[primary]];text-decoration:none;font-weight:700;font-size:.94rem}
        """;

    /// <summary>Los seis diseños del Kit, en el orden en que se recomiendan por defecto.</summary>
    private static readonly Layout[] KitLayouts =
    [
        new("retrato", "Portada", RetratoHtml, KitCss + RetratoCss, Kit: true),
        new("tarjeta", "Perfil", TarjetaHtml, KitCss + TarjetaCss, Kit: true),
        new("oficio", "Oficio", OficioHtml, KitCss + OficioCss, Kit: true),
        new("elegante", "Elegante", EleganteHtml, KitCss + EleganteCss, Kit: true, ExtraFont: "DM+Serif+Display"),
        new("audaz", "Audaz", AudazHtml, KitCss + AudazCss, Kit: true, ExtraFont: "Anton"),
        new("cartel", "Sabor", SaborHtml, KitCss + SaborCss, Kit: true, ExtraFont: "Anton"),
    ];
}
