using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TarjetasPro.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InvitationPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Invitaciones: $299, $499 y $799 en un solo pago. Solo se cambian los planes que siguen con el precio
            // de arranque ($80, $100, $120); si el Admin ya les puso otro precio, se respeta.
            migrationBuilder.Sql("""
                UPDATE PlanSettings SET PriceCents = CASE [Plan] WHEN 'Sencilla' THEN 29900 WHEN 'Media' THEN 49900 WHEN 'Pro' THEN 79900 END,
                    UpdatedAt = SYSUTCDATETIME()
                WHERE Product = 'invitaciones' AND (([Plan] = 'Sencilla' AND PriceCents = 8000) OR ([Plan] = 'Media' AND PriceCents = 10000) OR ([Plan] = 'Pro' AND PriceCents = 12000));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
