namespace TarjetasPro.Domain.Entities;

public enum TestimonialStatus { Pending, Approved, Rejected }

/// <summary>Opinión de un cliente sobre KARSHA (la deja en /opinion con su cuenta).
/// Solo se muestra en la portada cuando el Admin la aprueba y el cliente dio su permiso.
/// Una por cuenta: si la edita, vuelve a revisión.</summary>
public class Testimonial
{
    public const int QuoteMax = 300;
    public const int NameMax = 60;
    public const int BusinessMax = 80;
    public const int CityMax = 60;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Quote { get; set; } = "";
    /// <summary>Nombre como quiere aparecer («Ana Ruiz»).</summary>
    public string Name { get; set; } = "";
    public string Business { get; set; } = "";
    public string City { get; set; } = "";
    /// <summary>Foto o logo: ruta «/uploads/…» o vacío (se usan las iniciales).</summary>
    public string PhotoUrl { get; set; } = "";
    /// <summary>Calificación de 1 a 5 (interna; ayuda a decidir cuáles publicar).</summary>
    public int Rating { get; set; } = 5;
    /// <summary>Cuándo autorizó publicarla con su nombre, negocio y foto. Sin esto no se puede aprobar.</summary>
    public DateTime ConsentAt { get; set; }
    public TestimonialStatus Status { get; set; } = TestimonialStatus.Pending;
    /// <summary>Orden en la portada (menor primero).</summary>
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }
}
