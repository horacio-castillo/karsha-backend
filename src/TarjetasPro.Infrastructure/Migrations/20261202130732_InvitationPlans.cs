using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TarjetasPro.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InvitationPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Product",
                table: "Payments",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "tarjetas");

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "Invitations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PaidAt",
                table: "Invitations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Plan",
                table: "Invitations",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Sencilla");

            // Los pagos de menús y catálogos ya existentes quedan con su producto real.
            migrationBuilder.Sql("UPDATE p SET p.Product = c.Product FROM Payments p INNER JOIN Cards c ON c.Id = p.CardId");

            // Decisión del dueño: las invitaciones que ya estaban publicadas pasan a borrador y se vuelven a publicar al contratar un plan.
            migrationBuilder.Sql("UPDATE Invitations SET Status = 'Draft' WHERE Status = 'Published'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Product",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "Invitations");

            migrationBuilder.DropColumn(
                name: "PaidAt",
                table: "Invitations");

            migrationBuilder.DropColumn(
                name: "Plan",
                table: "Invitations");
        }
    }
}
