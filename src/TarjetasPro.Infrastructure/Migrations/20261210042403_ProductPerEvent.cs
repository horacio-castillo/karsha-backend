using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TarjetasPro.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProductPerEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EventGraceDays",
                table: "ProductSettings",
                type: "int",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<bool>(
                name: "PerEvent",
                table: "ProductSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Invitaciones ya se cobraban por evento (con 7 días después de la fiesta): ahora queda escrito en el producto.
            migrationBuilder.Sql("UPDATE ProductSettings SET PerEvent = 1 WHERE [Key] = 'invitaciones'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EventGraceDays",
                table: "ProductSettings");

            migrationBuilder.DropColumn(
                name: "PerEvent",
                table: "ProductSettings");
        }
    }
}
