namespace TarjetasPro.Domain.Entities;

/// <summary>Wrapped de un evento (parte del extra Álbum digital): historia tipo Spotify con momentos, fotos del álbum y una canción.
/// Se guarda como DATOS (qué momentos, qué fotos, qué fondo); el front lo anima con su motor de historias.
/// Uno por evento, de los dos (o de quien festeja).</summary>
public class Wrapped
{
    public const int MaxScenes = 14;
    public const int MaxPhotosPerScene = 3;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvitationId { get; set; }
    /// <summary>Enlace público: /w/{Token}. Al azar para que no se pueda adivinar.</summary>
    public string Token { get; set; } = "";
    /// <summary>Histórico: hoy siempre «ambos» (un Wrapped por evento).</summary>
    public string Who { get; set; } = "ambos";
    /// <summary>Nombre que aparece en «Así termina el Wrapped de…».</summary>
    public string Title { get; set; } = "";
    /// <summary>Histórico (la escena «Uniste tu vida a la de…» ya no se usa).</summary>
    public string Partner { get; set; } = "";
    /// <summary>Enlace de YouTube, Spotify o Apple Music. Suena en la página; nunca se pega a un archivo.</summary>
    public string SongUrl { get; set; } = "";
    /// <summary>JSON: lista de {key, photos[], bg} en orden.</summary>
    public string ScenesJson { get; set; } = "[]";
    public bool IsPublished { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Catálogo del lado del servidor: valida claves y arma el Wrapped inicial. Los textos y efectos viven en el front (story-catalog.ts).
/// Estructura fija (para que nunca se vea cojo): portada → «Y lo fue» → protagonista del evento → [escenas libres] → podio → «Gracias.».</summary>
public static class WrappedCatalog
{
    /// <summary>Escena libre: fotos + frase (del banco del front o escrita por los anfitriones).</summary>
    public const string Custom = "propio";
    public const int CustomTextMax = 90;

    /// <summary>Base fija que abre y cierra; el protagonista depende del tipo de evento.</summary>
    public static readonly string[] Opening = ["inicio", "tres-fotos"];
    public static readonly string[] Closing = ["fotografos", "gracias"];
    public static readonly Dictionary<string, string> Protagonist = new()
    {
        ["boda"] = "unieron", ["xv"] = "tu-noche", ["cumple"] = "tu-dia", ["bautizo"] = "gran-dia",
    };

    /// <summary>Claves que pueden ir en medio: la escena libre y las de versiones anteriores (siguen funcionando).</summary>
    public static readonly string[] Middle =
    [
        Custom, "uniste", "alma", "ramo", "volando", "vibora", "mariachi",
        "vals", "chambelanes", "sorpresa", "muneca", "deseo", "mananitas", "amigos", "padrinos", "familia", "bendicion",
    ];

    /// <summary>Frases con las que arrancan las escenas libres al crearlo (le quedan a cualquier foto).</summary>
    public static readonly string[] StarterPhrases = ["Nadie se quedó\n*sentado*", "Tu *gente*", "Así se ve la\n*felicidad*"];

    public static readonly string[] Backgrounds = ["noche", "guinda", "vino", "dorado", "rosa", "azul"];

    /// <summary>¿Respeta la base? Primero portada y «Y lo fue», luego un protagonista; al final podio y «Gracias.»; en medio solo escenas libres.</summary>
    public static string? CheckOrder(IReadOnlyList<string?> keys)
    {
        var fixedCount = Opening.Length + 1 + Closing.Length;
        if (keys.Count < fixedCount) return "Tu Wrapped debe conservar su base: portada, «Y lo fue», el protagonista, el podio y el «Gracias».";
        var ok = keys[0] == Opening[0] && keys[1] == Opening[1] && Protagonist.ContainsValue(keys[2] ?? "")
            && keys[^2] == Closing[0] && keys[^1] == Closing[1]
            && keys.Skip(3).Take(keys.Count - fixedCount).All(k => Middle.Contains(k));
        return ok ? null : "Tu Wrapped debe conservar su base: portada, «Y lo fue», el protagonista, el podio y el «Gracias».";
    }

    public static bool IsKnown(string? key) =>
        key is not null && (Opening.Contains(key) || Closing.Contains(key) || Protagonist.ContainsValue(key) || Middle.Contains(key));
}
