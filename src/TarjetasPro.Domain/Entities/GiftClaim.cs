namespace TarjetasPro.Domain.Entities;

public enum GiftClaimKind { Reserve, Contribution }

/// <summary>
/// Lo que hace un invitado en la lista de regalos: apartar un regalo o avisar que aportó a un fondo.
/// El dinero nunca pasa por KARSHA: el invitado transfiere directo a los anfitriones y aquí solo queda el aviso,
/// que los anfitriones marcan como recibido.
/// </summary>
public class GiftClaim
{
    public const int MaxAmountCents = 100_000_000; // $1,000,000
    public const int MaxNoticesPerGuest = 10;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvitationId { get; set; }
    public Guid GuestId { get; set; }
    /// <summary>Id del renglón dentro de la sección «registry» (lo pone la API al guardar las secciones).</summary>
    public string ItemId { get; set; } = "";
    public GiftClaimKind Kind { get; set; }
    /// <summary>Solo aportaciones: lo que el invitado dice que transfirió.</summary>
    public int? AmountCents { get; set; }
    public string? Note { get; set; }
    /// <summary>Solo aportaciones: los anfitriones ya vieron el dinero en su cuenta.</summary>
    public bool Received { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
