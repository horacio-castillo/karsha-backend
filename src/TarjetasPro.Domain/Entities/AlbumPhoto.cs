namespace TarjetasPro.Domain.Entities;

public enum AlbumPhotoStatus { Pending, Approved, Hidden }

/// <summary>Foto que un invitado subió al álbum digital de la invitación (desde el QR, sin cuenta).
/// Llega como «Pending»: los anfitriones la aprueban o la esconden. Solo las aprobadas se descargan y van al Wrapped.</summary>
public class AlbumPhoto
{
    public const int MaxPerAlbum = 500;
    public const int MaxNameLength = 60;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvitationId { get; set; }
    /// <summary>Ruta «/uploads/…» (local o Drive, como el resto de la plataforma).</summary>
    public string Url { get; set; } = "";
    /// <summary>Nombre que escribió quien la subió («Tía Mari»).</summary>
    public string GuestName { get; set; } = "";
    /// <summary>Si entró con su enlace personal, el invitado.</summary>
    public Guid? GuestId { get; set; }
    public AlbumPhotoStatus Status { get; set; } = AlbumPhotoStatus.Pending;
    /// <summary>❤️ de los anfitriones: el Wrapped se arma primero con estas.</summary>
    public bool IsFavorite { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
