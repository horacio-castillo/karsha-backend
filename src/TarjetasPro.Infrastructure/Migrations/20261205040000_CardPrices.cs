using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TarjetasPro.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppDbContext))]
    [Migration("20261205040000_CardPrices")]
    public partial class CardPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Tarjetas: $99, $149, $199 y $299 al año. Solo se cambian los planes que siguen con el precio
            // de arranque ($80, $100, $120, $200); si el Admin ya les puso otro precio, se respeta.
            // Lo que ya se pagó no cambia: el precio se toma al cobrar.
            migrationBuilder.Sql("""
                UPDATE PlanSettings SET PriceCents = CASE [Plan] WHEN 'Sencilla' THEN 9900 WHEN 'Media' THEN 14900 WHEN 'Pro' THEN 19900 WHEN 'ProMax' THEN 29900 END,
                    UpdatedAt = SYSUTCDATETIME()
                WHERE Product = 'tarjetas' AND (([Plan] = 'Sencilla' AND PriceCents = 8000) OR ([Plan] = 'Media' AND PriceCents = 10000)
                    OR ([Plan] = 'Pro' AND PriceCents = 12000) OR ([Plan] = 'ProMax' AND PriceCents = 20000));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
