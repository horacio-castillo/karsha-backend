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
    List<string>? Srcs = null, double ImgDx = 0, double ImgDy = 0, string? Msg = null);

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
    public static readonly string[] Types = ["text", "image", "button", "shape", "icon", "carousel", "video"];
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
        // Logos de marca (Simple Icons, CC0): se pintan rellenos. Deben ser iguales a los de canvas-starters.ts.
        ["logo-whatsapp"] = "M17.472 14.382c-.297-.149-1.758-.867-2.03-.967-.273-.099-.471-.148-.67.15-.197.297-.767.966-.94 1.164-.173.199-.347.223-.644.075-.297-.15-1.255-.463-2.39-1.475-.883-.788-1.48-1.761-1.653-2.059-.173-.297-.018-.458.13-.606.134-.133.298-.347.446-.52.149-.174.198-.298.298-.497.099-.198.05-.371-.025-.52-.075-.149-.669-1.612-.916-2.207-.242-.579-.487-.5-.669-.51-.173-.008-.371-.01-.57-.01-.198 0-.52.074-.792.372-.272.297-1.04 1.016-1.04 2.479 0 1.462 1.065 2.875 1.213 3.074.149.198 2.096 3.2 5.077 4.487.709.306 1.262.489 1.694.625.712.227 1.36.195 1.871.118.571-.085 1.758-.719 2.006-1.413.248-.694.248-1.289.173-1.413-.074-.124-.272-.198-.57-.347m-5.421 7.403h-.004a9.87 9.87 0 01-5.031-1.378l-.361-.214-3.741.982.998-3.648-.235-.374a9.86 9.86 0 01-1.51-5.26c.001-5.45 4.436-9.884 9.888-9.884 2.64 0 5.122 1.03 6.988 2.898a9.825 9.825 0 012.893 6.994c-.003 5.45-4.437 9.884-9.885 9.884m8.413-18.297A11.815 11.815 0 0012.05 0C5.495 0 .16 5.335.157 11.892c0 2.096.547 4.142 1.588 5.945L.057 24l6.305-1.654a11.882 11.882 0 005.683 1.448h.005c6.554 0 11.89-5.335 11.893-11.893a11.821 11.821 0 00-3.48-8.413Z",
        ["logo-instagram"] = "M7.0301.084c-1.2768.0602-2.1487.264-2.911.5634-.7888.3075-1.4575.72-2.1228 1.3877-.6652.6677-1.075 1.3368-1.3802 2.127-.2954.7638-.4956 1.6365-.552 2.914-.0564 1.2775-.0689 1.6882-.0626 4.947.0062 3.2586.0206 3.6671.0825 4.9473.061 1.2765.264 2.1482.5635 2.9107.308.7889.72 1.4573 1.388 2.1228.6679.6655 1.3365 1.0743 2.1285 1.38.7632.295 1.6361.4961 2.9134.552 1.2773.056 1.6884.069 4.9462.0627 3.2578-.0062 3.668-.0207 4.9478-.0814 1.28-.0607 2.147-.2652 2.9098-.5633.7889-.3086 1.4578-.72 2.1228-1.3881.665-.6682 1.0745-1.3378 1.3795-2.1284.2957-.7632.4966-1.636.552-2.9124.056-1.2809.0692-1.6898.063-4.948-.0063-3.2583-.021-3.6668-.0817-4.9465-.0607-1.2797-.264-2.1487-.5633-2.9117-.3084-.7889-.72-1.4568-1.3876-2.1228C21.2982 1.33 20.628.9208 19.8378.6165 19.074.321 18.2017.1197 16.9244.0645 15.6471.0093 15.236-.005 11.977.0014 8.718.0076 8.31.0215 7.0301.0839m.1402 21.6932c-1.17-.0509-1.8053-.2453-2.2287-.408-.5606-.216-.96-.4771-1.3819-.895-.422-.4178-.6811-.8186-.9-1.378-.1644-.4234-.3624-1.058-.4171-2.228-.0595-1.2645-.072-1.6442-.079-4.848-.007-3.2037.0053-3.583.0607-4.848.05-1.169.2456-1.805.408-2.2282.216-.5613.4762-.96.895-1.3816.4188-.4217.8184-.6814 1.3783-.9003.423-.1651 1.0575-.3614 2.227-.4171 1.2655-.06 1.6447-.072 4.848-.079 3.2033-.007 3.5835.005 4.8495.0608 1.169.0508 1.8053.2445 2.228.408.5608.216.96.4754 1.3816.895.4217.4194.6816.8176.9005 1.3787.1653.4217.3617 1.056.4169 2.2263.0602 1.2655.0739 1.645.0796 4.848.0058 3.203-.0055 3.5834-.061 4.848-.051 1.17-.245 1.8055-.408 2.2294-.216.5604-.4763.96-.8954 1.3814-.419.4215-.8181.6811-1.3783.9-.4224.1649-1.0577.3617-2.2262.4174-1.2656.0595-1.6448.072-4.8493.079-3.2045.007-3.5825-.006-4.848-.0608M16.953 5.5864A1.44 1.44 0 1 0 18.39 4.144a1.44 1.44 0 0 0-1.437 1.4424M5.8385 12.012c.0067 3.4032 2.7706 6.1557 6.173 6.1493 3.4026-.0065 6.157-2.7701 6.1506-6.1733-.0065-3.4032-2.771-6.1565-6.174-6.1498-3.403.0067-6.156 2.771-6.1496 6.1738M8 12.0077a4 4 0 1 1 4.008 3.9921A3.9996 3.9996 0 0 1 8 12.0077",
        ["logo-facebook"] = "M9.101 23.691v-7.98H6.627v-3.667h2.474v-1.58c0-4.085 1.848-5.978 5.858-5.978.401 0 .955.042 1.468.103a8.68 8.68 0 0 1 1.141.195v3.325a8.623 8.623 0 0 0-.653-.036 26.805 26.805 0 0 0-.733-.009c-.707 0-1.259.096-1.675.309a1.686 1.686 0 0 0-.679.622c-.258.42-.374.995-.374 1.752v1.297h3.919l-.386 2.103-.287 1.564h-3.246v8.245C19.396 23.238 24 18.179 24 12.044c0-6.627-5.373-12-12-12s-12 5.373-12 12c0 5.628 3.874 10.35 9.101 11.647Z",
        ["logo-tiktok"] = "M12.525.02c1.31-.02 2.61-.01 3.91-.02.08 1.53.63 3.09 1.75 4.17 1.12 1.11 2.7 1.62 4.24 1.79v4.03c-1.44-.05-2.89-.35-4.2-.97-.57-.26-1.1-.59-1.62-.93-.01 2.92.01 5.84-.02 8.75-.08 1.4-.54 2.79-1.35 3.94-1.31 1.92-3.58 3.17-5.91 3.21-1.43.08-2.86-.31-4.08-1.03-2.02-1.19-3.44-3.37-3.65-5.71-.02-.5-.03-1-.01-1.49.18-1.9 1.12-3.72 2.58-4.96 1.66-1.44 3.98-2.13 6.15-1.72.02 1.48-.04 2.96-.04 4.44-.99-.32-2.15-.23-3.02.37-.63.41-1.11 1.04-1.36 1.75-.21.51-.15 1.07-.14 1.61.24 1.64 1.82 3.02 3.5 2.87 1.12-.01 2.19-.66 2.77-1.61.19-.33.4-.67.41-1.06.1-1.79.06-3.57.07-5.36.01-4.03-.01-8.05.02-12.07z",
        ["logo-youtube"] = "M23.498 6.186a3.016 3.016 0 0 0-2.122-2.136C19.505 3.545 12 3.545 12 3.545s-7.505 0-9.377.505A3.017 3.017 0 0 0 .502 6.186C0 8.07 0 12 0 12s0 3.93.502 5.814a3.016 3.016 0 0 0 2.122 2.136c1.871.505 9.376.505 9.376.505s7.505 0 9.377-.505a3.015 3.015 0 0 0 2.122-2.136C24 15.93 24 12 24 12s0-3.93-.502-5.814zM9.545 15.568V8.432L15.818 12l-6.273 3.568z",
        ["logo-linkedin"] = "M20.447 20.452h-3.554v-5.569c0-1.328-.027-3.037-1.852-3.037-1.853 0-2.136 1.445-2.136 2.939v5.667H9.351V9h3.414v1.561h.046c.477-.9 1.637-1.85 3.37-1.85 3.601 0 4.267 2.37 4.267 5.455v6.286zM5.337 7.433c-1.144 0-2.063-.926-2.063-2.065 0-1.138.92-2.063 2.063-2.063 1.14 0 2.064.925 2.064 2.063 0 1.139-.925 2.065-2.064 2.065zm1.782 13.019H3.555V9h3.564v11.452zM22.225 0H1.771C.792 0 0 .774 0 1.729v20.542C0 23.227.792 24 1.771 24h20.451C23.2 24 24 23.227 24 22.271V1.729C24 .774 23.2 0 22.222 0h.003z",
        ["logo-x"] = "M18.901 1.153h3.68l-8.04 9.19L24 22.846h-7.406l-5.8-7.584-6.638 7.584H.474l8.6-9.83L0 1.154h7.594l5.243 6.932ZM17.61 20.644h2.039L6.486 3.24H4.298Z",
        ["logo-telegram"] = "M11.944 0A12 12 0 0 0 0 12a12 12 0 0 0 12 12 12 12 0 0 0 12-12A12 12 0 0 0 12 0a12 12 0 0 0-.056 0zm4.962 7.224c.1-.002.321.023.465.14a.506.506 0 0 1 .171.325c.016.093.036.306.02.472-.18 1.898-.962 6.502-1.36 8.627-.168.9-.499 1.201-.82 1.23-.696.065-1.225-.46-1.9-.902-1.056-.693-1.653-1.124-2.678-1.8-1.185-.78-.417-1.21.258-1.91.177-.184 3.247-2.977 3.307-3.23.007-.032.014-.15-.056-.212s-.174-.041-.249-.024c-.106.024-1.793 1.14-5.061 3.345-.48.33-.913.49-1.302.48-.428-.008-1.252-.241-1.865-.44-.752-.245-1.349-.374-1.297-.789.027-.216.325-.437.893-.663 3.498-1.524 5.83-2.529 6.998-3.014 3.332-1.386 4.025-1.627 4.476-1.635z",
        ["logo-pinterest"] = "M12.017 0C5.396 0 .029 5.367.029 11.987c0 5.079 3.158 9.417 7.618 11.162-.105-.949-.199-2.403.041-3.439.219-.937 1.406-5.957 1.406-5.957s-.359-.72-.359-1.781c0-1.663.967-2.911 2.168-2.911 1.024 0 1.518.769 1.518 1.688 0 1.029-.653 2.567-.992 3.992-.285 1.193.6 2.165 1.775 2.165 2.128 0 3.768-2.245 3.768-5.487 0-2.861-2.063-4.869-5.008-4.869-3.41 0-5.409 2.562-5.409 5.199 0 1.033.394 2.143.889 2.741.099.12.112.225.085.345-.09.375-.293 1.199-.334 1.363-.053.225-.172.271-.401.165-1.495-.69-2.433-2.878-2.433-4.646 0-3.776 2.748-7.252 7.92-7.252 4.158 0 7.392 2.967 7.392 6.923 0 4.135-2.607 7.462-6.233 7.462-1.214 0-2.354-.629-2.758-1.379l-.749 2.848c-.269 1.045-1.004 2.352-1.498 3.146 1.123.345 2.306.535 3.55.535 6.607 0 11.985-5.365 11.985-11.987C23.97 5.39 18.592.026 11.985.026L12.017 0z",
        ["logo-threads"] = "M12.186 24h-.007c-3.581-.024-6.334-1.205-8.184-3.509C2.35 18.44 1.5 15.586 1.472 12.01v-.017c.03-3.579.879-6.43 2.525-8.482C5.845 1.205 8.6.024 12.18 0h.014c2.746.02 5.043.725 6.826 2.098 1.677 1.29 2.858 3.13 3.509 5.467l-2.04.569c-1.104-3.96-3.898-5.984-8.304-6.015-2.91.022-5.11.936-6.54 2.717C4.307 6.504 3.616 8.914 3.589 12c.027 3.086.718 5.496 2.057 7.164 1.43 1.783 3.631 2.698 6.54 2.717 2.623-.02 4.358-.631 5.8-2.045 1.647-1.613 1.618-3.593 1.09-4.798-.31-.71-.873-1.3-1.634-1.75-.192 1.352-.622 2.446-1.284 3.272-.886 1.102-2.14 1.704-3.73 1.79-1.202.065-2.361-.218-3.259-.801-1.063-.689-1.685-1.74-1.752-2.964-.065-1.19.408-2.285 1.33-3.082.88-.76 2.119-1.207 3.583-1.291a13.853 13.853 0 0 1 3.02.142c-.126-.742-.375-1.332-.75-1.757-.513-.586-1.308-.883-2.359-.89h-.029c-.844 0-1.992.232-2.721 1.32L7.734 7.847c.98-1.454 2.568-2.256 4.478-2.256h.044c3.194.02 5.097 1.975 5.287 5.388.108.046.216.094.321.142 1.49.7 2.58 1.761 3.154 3.07.797 1.82.871 4.79-1.548 7.158-1.85 1.81-4.094 2.628-7.277 2.65Zm1.003-11.69c-.242 0-.487.007-.739.021-1.836.103-2.98.946-2.916 2.143.067 1.256 1.452 1.839 2.784 1.767 1.224-.065 2.818-.543 3.086-3.71a10.5 10.5 0 0 0-2.215-.221z",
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
    public static bool IsLogo(string? icon) => icon?.StartsWith("logo-", StringComparison.Ordinal) == true;
    public static readonly string[] Kinds = ["whatsapp", "telefono", "email", "web", "mapa", "facebook", "instagram", "tiktok", "linkedin", "rsvp", ContactKind];
    /// <summary>Botón «Guardar contacto»: descarga el contacto que se arma con los demás botones de la tarjeta.</summary>
    public const string ContactKind = "contacto";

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
                e.Overlap && e.Type is "text" or "button" or "carousel" or "video",
                e.Type is "image" or "icon" or "carousel" or "video" ? 0 : Clamp(e.Bw, 0, 12), e.Type is "image" or "icon" or "carousel" or "video" ? null : Color(e.Bc), e.Type is "shape" or "button" or "text" ? Clamp(e.Blur, 0, 30) : 0,
                e.Type is "shape" or "button" or "text" ? Color(e.Fill2) : null,
                e.Type == "image" && OverDirs.Contains(e.OverDir ?? "") ? Color(e.Over) : null,
                e.Type == "image" && OverDirs.Contains(e.OverDir ?? "") && Color(e.Over) is not null ? e.OverDir : null,
                e.Type == "image" ? Clamp(e.OverAmt, 0.1, 1) : 0.7,
                e.Type == "image" && e.Filter is not null && Filters.ContainsKey(e.Filter) ? e.Filter : null,
                e.Type == "carousel" ? CarouselSrcs(e.Srcs) : null,
                e.Type == "image" ? Clamp(e.ImgDx, -60, 60) : 0, e.Type == "image" ? Clamp(e.ImgDy, -60, 60) : 0,
                e.Type is "button" or "icon" && e.Kind == "whatsapp" && e.Msg is not null ? CleanMsg(e.Msg) : null));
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
        if (e?.Kind == ContactKind) return (ContactKind, "vcard");
        if (e?.Kind is not { } k || string.IsNullOrWhiteSpace(e.Value)) return null;
        var t = Target(k, e);
        return t is null ? null : (k, t);
    }

    /// <summary>Datos de contacto que salen de los botones e íconos de la tarjeta (el primero de cada tipo que esté completo).</summary>
    public static Dictionary<string, string> ContactData(CanvasDoc doc)
    {
        var d = new Dictionary<string, string>();
        foreach (var e in AllPages(Sanitize(doc)).SelectMany(p => p.Els).Where(x => !x.Hidden && x.Type is "button" or "icon" && !string.IsNullOrWhiteSpace(x.Value)))
        {
            var k = e.Kind ?? "";
            var v = k switch
            {
                "whatsapp" or "telefono" => TarjetasPro.Application.Cards.Phones.Intl(e.Value, e.Lada) is { Length: > 0 } n ? "+" + n : "",
                "email" => TemplateRenderer.LinkTarget(k, ButtonData(k, e))?.Replace("mailto:", "") ?? "",
                "web" when !IsLogo(e.Icon) => TemplateRenderer.LinkTarget(k, ButtonData(k, e)) ?? "", // el enlace de YouTube, X… no es su sitio web
                "mapa" => AddressOf(e.Value!),
                _ => "",
            };
            if (v.Length > 0) d.TryAdd(k == "mapa" ? "ubicacion" : k, v);
        }
        return d;
    }
    /// <summary>La dirección escrita en un botón de mapa; un enlace corto de Google Maps no la trae.</summary>
    private static string AddressOf(string v)
    {
        var q = Regex.Match(v, @"[?&]query=([^&]+)");
        if (q.Success) return WebUtility.UrlDecode(q.Groups[1].Value).Trim();
        return v.Contains("://", StringComparison.Ordinal) || v.StartsWith("www.", StringComparison.OrdinalIgnoreCase) || v.Contains("goo.gl", StringComparison.Ordinal) ? "" : v.Trim();
    }

    /// <summary>Valor del botón junto con su lada (WhatsApp y teléfono), igual que en las tarjetas normales.</summary>
    /// <summary>Destino del botón. WhatsApp abre el chat con el mensaje que escribió el dueño; la persona solo lo envía.</summary>
    private static string? Target(string kind, CanvasEl e)
    {
        var t = TemplateRenderer.LinkTarget(kind, ButtonData(kind, e));
        return t is not null && kind == "whatsapp" && !string.IsNullOrWhiteSpace(e.Msg) ? $"{t}?text={Uri.EscapeDataString(e.Msg)}" : t;
    }
    public const int MaxMsg = 300;
    private static string CleanMsg(string m)
    {
        m = new string([.. m.Replace("\r\n", "\n").Where(c => c == '\n' || !char.IsControl(c))]).Trim();
        if (m.Length <= MaxMsg) return m;
        return m[..(char.IsHighSurrogate(m[MaxMsg - 1]) ? MaxMsg - 1 : MaxMsg)]; // sin partir un emoji
    }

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
        if (list.Any(p => p.Els.Any(e => e.Type == "video")))
            css.Append(".cv .k-vid{overflow:hidden;background:#0b0f14}.k-vid img{width:100%;height:100%;object-fit:cover;display:block}.k-vid svg{position:absolute;left:50%;top:50%;width:60px;height:60px;padding:14px;box-sizing:border-box;translate:-50% -50%;border-radius:50%;background:rgba(0,0,0,.62)}");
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
                        var ihref = e.Kind is { } ik && !string.IsNullOrWhiteSpace(e.Value) ? Target(ik, e) : null;
                        if ((ihref is not null || e.Kind == ContactKind) && trackBase is not null) ihref = $"{trackBase}/{e.Id}";
                        var (ifill, istroke) = IsLogo(e.Icon) ? (e.Color ?? "#111111", "none") : ("none", e.Color ?? "#111111");
                        var svg = $"<svg viewBox=\"0 0 24 24\" fill=\"{ifill}\" stroke=\"{istroke}\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\"";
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
                    case "video":
                    {
                        // Miniatura de YouTube. En la tarjeta publicada el video se abre ahí mismo (YtJs); en lo demás, en YouTube.
                        if (TemplateRenderer.YoutubeId(e.Value) is not { } yt) break;
                        html.Append($"<a class=\"e k-vid\"{(trackBase is not null ? $" data-yt=\"{yt}\"" : "")} href=\"https://www.youtube.com/watch?v={yt}\" aria-label=\"Ver video\" style=\"{st}\"><img src=\"https://img.youtube.com/vi/{yt}/hqdefault.jpg\" alt=\"\"{(e.Y >= 900 ? " loading=\"lazy\"" : "")}><svg viewBox=\"0 0 24 24\" aria-hidden=\"true\"><path fill=\"#fff\" d=\"M8 5v14l11-7z\"/></svg></a>");
                        break;
                    }
                    case "shape":
                        html.Append($"<div class=\"e\" style=\"{st}background:{Paint(e.Fill ?? "#e2e8f0", e.Fill2)};\"></div>");
                        break;
                    case "button":
                        var href = e.Kind == "rsvp" ? null : e.Kind is { } k && !string.IsNullOrWhiteSpace(e.Value)
                            ? Target(k, e) : null;
                        // «Guardar contacto» solo funciona en la tarjeta publicada; en la vista previa se ve igual, sin enlace.
                        if ((href is not null || e.Kind == ContactKind) && trackBase is not null) href = $"{trackBase}/{e.Id}";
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
