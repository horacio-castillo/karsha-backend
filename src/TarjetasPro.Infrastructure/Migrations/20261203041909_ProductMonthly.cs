using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TarjetasPro.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProductMonthly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MonthlySavePct",
                table: "ProductSettings",
                type: "int",
                nullable: false,
                defaultValue: 80);

            migrationBuilder.AddColumn<bool>(
                name: "SellsMonthly",
                table: "ProductSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Menús y catálogos arrancan vendiéndose también por mes; tarjetas e invitaciones, en un solo pago.
            // El Admin lo cambia en Productos (interruptor y % de ahorro del pago anual).
            migrationBuilder.Sql("UPDATE ProductSettings SET SellsMonthly = 1 WHERE [Key] IN ('menu', 'catalogo');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MonthlySavePct",
                table: "ProductSettings");

            migrationBuilder.DropColumn(
                name: "SellsMonthly",
                table: "ProductSettings");
        }
    }
}
