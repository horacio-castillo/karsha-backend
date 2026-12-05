using Microsoft.EntityFrameworkCore;
using TarjetasPro.Application.Invitations;
using TarjetasPro.Domain.Entities;

namespace TarjetasPro.Infrastructure.Payments;

/// <summary>Qué extras tiene una invitación (pagados, heredados o incluidos en su plan) y qué secciones deja ver.</summary>
public static class ExtraAccess
{
    public static async Task<HashSet<string>> OfAsync(AppDbContext db, Invitation inv, CancellationToken ct = default)
    {
        var has = (await db.InvitationExtras.AsNoTracking().Where(x => x.InvitationId == inv.Id).Select(x => x.Key).ToListAsync(ct)).ToHashSet();
        foreach (var k in InvitationExtras.Keys)
            if (InvitationExtras.IncludedIn(inv.Plan, k)) has.Add(k);
        return has;
    }

    /// <summary>Quita las secciones de un extra que la invitación no tiene (la mesa de regalos sin el extra no se publica).</summary>
    public static InvitationSections? Filter(InvitationSections? s, IReadOnlySet<string> has) =>
        s?.Sections is null ? s : s with { Sections = s.Sections.Where(x => InvitationExtras.ForSection(x.Type) is not { } k || has.Contains(k)).ToList() };
}
