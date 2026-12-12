namespace TarjetasPro.Domain.Entities;

/// <summary>Gasto de Azure de un mes, por servicio (el mes en curso se va actualizando). Azure solo deja consultar un año hacia atrás;
/// aquí se guarda cada mes para que el total «desde siempre» de Reportes no se pierda con los años.</summary>
public class AzureCostMonth
{
    public const int ServiceMax = 100;

    public int Id { get; set; }
    /// <summary>Primer día del mes (calendario, como la factura de Azure).</summary>
    public DateOnly Month { get; set; }
    public string Service { get; set; } = "";
    public decimal Cost { get; set; }
    public string Currency { get; set; } = "USD";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
