using System.Text.Json;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Application.Invitations;

/// <summary>Lo mínimo que debe tener una invitación para publicarse (o para cobrarla): así la página pública nunca sale en blanco.</summary>
public static class PublishRules
{
    /// <summary>Qué le falta, en palabras para el cliente («la fecha del evento»…). Vacío = lista para publicar.</summary>
    public static List<string> Missing(Invitation inv)
    {
        var missing = new List<string>();
        if (inv.EventDate is null) missing.Add("la fecha del evento");
        var cover = SectionRules.Parse(inv.SectionsJson)?.Cover;
        var hasCover = cover?.Fields?.Any(kv => !string.IsNullOrWhiteSpace(kv.Value)) == true;
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(inv.DataJson) ?? [];
        var hasData = data.Any(kv => !string.IsNullOrWhiteSpace(kv.Value));
        if (inv.CanvasJson is null && !hasCover && !hasData) missing.Add("los nombres o el diseño de la portada");
        return missing;
    }

    /// <summary>Mensaje listo para mostrar, o null si no falta nada.</summary>
    public static string? Message(Invitation inv, string verb) =>
        Missing(inv) is { Count: > 0 } m ? $"Antes de {verb} completa: {string.Join(" y ", m)}." : null;
}
