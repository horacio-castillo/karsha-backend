using System.Text.RegularExpressions;

namespace TarjetasPro.Domain.Cards;

/// <summary>Limpieza de lo que escribe el cliente antes de guardarlo: sin etiquetas HTML y con fotos que sí son una dirección de imagen.</summary>
public static partial class FieldSafety
{
    [GeneratedRegex(@"<\s*/?\s*[a-zA-Z!?][^>]*>")]
    private static partial Regex TagRx();

    /// <summary>Quita etiquetas HTML («&lt;script&gt;», «&lt;img …&gt;»…). El texto sin etiquetas se conserva; «a &lt; b» no se toca.</summary>
    public static string StripTags(string? s) => TagRx().Replace(s ?? "", "").Trim();

    /// <summary>Foto válida: una imagen subida a KARSHA («/uploads/…»), una de ejemplo («/gfx/…») o un enlace http(s) con dominio.</summary>
    public static bool IsImageRef(string? raw)
    {
        raw = (raw ?? "").Trim();
        if (raw.Length is 0 or > 500) return false;
        // Fotos subidas y las de ejemplo de KARSHA (/gfx: la vista previa del catálogo sin productos).
        if (raw.StartsWith("/uploads/", StringComparison.Ordinal) || raw.StartsWith("/gfx/", StringComparison.Ordinal)) return !raw.Contains("..");
        return Uri.TryCreate(raw, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && uri.Host.Contains('.');
    }
}
