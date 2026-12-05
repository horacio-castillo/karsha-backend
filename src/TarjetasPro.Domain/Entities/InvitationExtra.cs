namespace TarjetasPro.Domain.Entities;

/// <summary>Extra que una invitación ya tiene: lo pagó, o lo traía de antes de que se cobrara aparte («heredado»).
/// Los que vienen incluidos en el plan no se guardan: se calculan con <see cref="InvitationExtras.IncludedIn"/>.</summary>
public class InvitationExtra
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvitationId { get; set; }
    /// <summary>Clave del extra: <see cref="InvitationExtras.Gifts"/> o <see cref="InvitationExtras.Album"/>.</summary>
    public string Key { get; set; } = "";
    /// <summary>"pago" (se cobró) o "heredado" (la invitación ya lo usaba antes de que fuera extra).</summary>
    public string Source { get; set; } = InvitationExtras.SourcePaid;
    /// <summary>Pago con el que se activó (sin llave foránea: el historial sobrevive).</summary>
    public Guid? PaymentId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Extras que se venden aparte de la invitación (pago único por invitación). Precio y si se venden: Admin → Productos y planes, producto «extras».</summary>
public static class InvitationExtras
{
    /// <summary>Producto con el que se guardan sus precios (PlanSetting) y sus cobros (Payment).</summary>
    public const string Product = "extras";
    /// <summary>Mesa de regalos: lista que se aparta sin repetir, fondos con barra y enlaces a tiendas.</summary>
    public const string Gifts = "regalos";
    /// <summary>Álbum digital con QR para invitados (incluye el Wrapped).</summary>
    public const string Album = "album";
    public static readonly string[] Keys = [Gifts, Album];

    public const string SourcePaid = "pago";
    public const string SourceLegacy = "heredado";

    public static bool IsKey(string? key) => key is Gifts or Album;

    public static string Name(string key) => key switch { Gifts => "Mesa de regalos", Album => "Álbum digital", _ => key };

    /// <summary>La mesa de regalos viene incluida desde el plan Pro (Pro y Premium). El álbum siempre se paga aparte.</summary>
    public static bool IncludedIn(CardPlan plan, string key) => key == Gifts && plan >= CardPlan.Pro;

    /// <summary>Extra que necesita una sección de la invitación para verse publicada (null = la sección es libre).</summary>
    public static string? ForSection(string? type) => type is "registry" or "gifts" ? Gifts : null;
}
