using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Infrastructure.Auth;

/// <summary>Cómo se le llama a lo que compró el cliente en correos y recibos: «tu menú ya está publicado», «tu invitación ya está publicada»…</summary>
public sealed record ProductKind(string Noun, bool Feminine, string Label)
{
    public static ProductKind Of(string? product) => product switch
    {
        Products.Menu => new("menú", false, "Menú digital"),
        Products.Catalog => new("catálogo", false, "Catálogo en línea"),
        Products.Invitations => new("invitación", true, "Invitación digital"),
        InvitationExtras.Product => new("invitación", true, "Extra de invitación"),
        _ => new("tarjeta", true, "Tarjeta digital"),
    };

    /// <summary>«publicada» o «publicado», según el género.</summary>
    public string Published => Feminine ? "publicada" : "publicado";
    /// <summary>«Tarjeta», «Menú»… con mayúscula inicial.</summary>
    public string Cap => char.ToUpperInvariant(Noun[0]) + Noun[1..];
}
