namespace TarjetasPro.Domain.Entities;

/// <summary>Wrapped de un evento (parte del extra Álbum digital): historia tipo Spotify con momentos, fotos del álbum y una canción.
/// Se guarda como DATOS (qué momentos, qué fotos, qué fondo); el front lo anima con su motor de historias.
/// Puede haber uno de ella, uno de él o uno de los dos.</summary>
public class Wrapped
{
    public const int MaxScenes = 14;
    public const int MaxPhotosPerScene = 3;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvitationId { get; set; }
    /// <summary>Enlace público: /w/{Token}. Al azar para que no se pueda adivinar.</summary>
    public string Token { get; set; } = "";
    /// <summary>De quién es: «ella», «el» o «ambos».</summary>
    public string Who { get; set; } = "ambos";
    /// <summary>Nombre que aparece en «Así termina el Wrapped de…».</summary>
    public string Title { get; set; } = "";
    /// <summary>Con quién unió su vida («Uniste tu vida a la de {Partner}»).</summary>
    public string Partner { get; set; } = "";
    /// <summary>Enlace de YouTube, Spotify o Apple Music. Suena en la página; nunca se pega a un archivo.</summary>
    public string SongUrl { get; set; } = "";
    /// <summary>JSON: lista de {key, photos[], bg} en orden.</summary>
    public string ScenesJson { get; set; } = "[]";
    public bool IsPublished { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Catálogo del lado del servidor: solo valida claves. Los textos y efectos viven en el front (story-catalog.ts).</summary>
public static class WrappedCatalog
{
    public static readonly string[] Moments =
    [
        "inicio", "tres-fotos", "uniste", "alma", "ramo", "volando", "vibora", "mariachi",
        "vals", "chambelanes", "sorpresa", "muneca", "deseo", "mananitas", "amigos", "padrinos", "familia", "bendicion",
        "fotografos", "gracias",
    ];

    /// <summary>Momentos sugeridos por tipo de evento (mismo orden que STORY_KITS en el front).</summary>
    public static readonly Dictionary<string, string[]> Kits = new()
    {
        ["boda"] = ["inicio", "tres-fotos", "uniste", "alma", "ramo", "volando", "vibora", "mariachi", "fotografos", "gracias"],
        ["xv"] = ["inicio", "tres-fotos", "vals", "chambelanes", "sorpresa", "muneca", "alma", "fotografos", "gracias"],
        ["cumple"] = ["inicio", "tres-fotos", "mananitas", "deseo", "amigos", "alma", "fotografos", "gracias"],
        ["bautizo"] = ["inicio", "tres-fotos", "padrinos", "bendicion", "familia", "fotografos", "gracias"],
    };
    public static readonly string[] Backgrounds = ["noche", "guinda", "vino", "dorado", "rosa", "azul"];
    public static readonly string[] Who = ["ella", "el", "ambos"];
}
