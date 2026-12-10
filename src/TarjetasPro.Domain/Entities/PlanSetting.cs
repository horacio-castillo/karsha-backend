namespace TarjetasPro.Domain.Entities;

/// <summary>Producto que se vende (Tarjetas, Invitaciones…). Los alta el Admin; cada plan pertenece a uno.</summary>
public class ProductSetting
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Identificador estable (minúsculas, sin espacios). No cambia una vez creado.</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsActive { get; set; } = true;
    /// <summary>Visible para los clientes pero deshabilitado: se muestra como «Próximamente» y no admite altas ni pagos.</summary>
    public bool ComingSoon { get; set; }
    public int SortOrder { get; set; }

    /// <summary>Se cobra por evento: un solo pago y queda activo hasta <see cref="EventGraceDays"/> días después del evento
    /// (o el periodo del plan, si dura más). No se vende por mes. Es el caso de Invitaciones.</summary>
    public bool PerEvent { get; set; }
    /// <summary>Días que sigue activo después del evento (para el álbum, las fotos y el agradecimiento). 1–90.</summary>
    public int EventGraceDays { get; set; } = DefaultEventGraceDays;
    public const int DefaultEventGraceDays = 7;
    public const int MinEventGraceDays = 1;
    public const int MaxEventGraceDays = 90;

    /// <summary>Además del pago normal de cada plan, se puede pagar un solo mes (cobro único, sin cargo automático). Nunca si es por evento.</summary>
    public bool SellsMonthly { get; set; }
    /// <summary>Cuánto se ahorra con el pago normal frente a pagar mes a mes (1–95 %). El precio mensual de cada plan sale de aquí.</summary>
    public int MonthlySavePct { get; set; } = 60;

    /// <summary>Precio mensual mínimo: por debajo la comisión del cobro se come el pago.</summary>
    public const int MinMonthlyCents = 4000;

    /// <summary>Precio de un mes para un plan: lo que cuesta un mes del plan normal ÷ (1 − ahorro),
    /// redondeado al peso hacia arriba y nunca menos de $40. Ej.: $800 al año con 60 % → $167 al mes.</summary>
    public int? MonthlyCents(int priceCents, int months)
    {
        if (!SellsMonthly || PerEvent || priceCents <= 0) return null;
        var perMonth = priceCents / (double)Math.Max(1, months);
        var raw = perMonth / ((100 - Math.Clamp(MonthlySavePct, 1, 95)) / 100.0);
        return Math.Max(MinMonthlyCents, (int)Math.Ceiling(raw / 100) * 100);
    }
}

/// <summary>Claves de los productos que el sistema ya sabe cobrar.</summary>
public static class Products
{
    public const string Cards = "tarjetas";
    public const string Invitations = "invitaciones";
    public const string Menu = "menu";
    public const string Catalog = "catalogo";

    /// <summary>Productos que se arman con el editor de tarjetas (una página pública con enlace y QR).</summary>
    public static bool IsCardLike(string product) => product is Cards or Menu or Catalog;
}

/// <summary>Datos comerciales de un plan, editables por el Admin: nombre, precio y qué incluye.
/// Para el producto Tarjetas, <see cref="Plan"/> liga el plan con sus capacidades técnicas (temas, galería, estadísticas).
/// Los planes de otros productos no tienen <see cref="Plan"/>.</summary>
public class PlanSetting
{
    public const int MinPriceCents = 1000;
    public const int MaxPriceCents = 10_000_000;
    public const int MinMonths = 1;
    public const int MaxMonths = 36;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Product { get; set; } = Products.Cards;
    /// <summary>Identificador estable dentro del producto (minúsculas, sin espacios).</summary>
    public string Code { get; set; } = "";
    public CardPlan? Plan { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Frase corta bajo el nombre ("Para empezar").</summary>
    public string Tagline { get; set; } = "";
    /// <summary>Precio por periodo, en centavos.</summary>
    public int PriceCents { get; set; }
    /// <summary>Vigencia que se compra con el plan, en meses (1–36). Por defecto un año.</summary>
    public int Months { get; set; } = 12;
    /// <summary>Una ventaja por línea.</summary>
    public string Features { get; set; } = "";
    /// <summary>Se marca como "Más popular" en la web.</summary>
    public bool IsHighlighted { get; set; }
    /// <summary>Un plan apagado no se ofrece a clientes nuevos.</summary>
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string[] FeatureList() =>
        Features.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
