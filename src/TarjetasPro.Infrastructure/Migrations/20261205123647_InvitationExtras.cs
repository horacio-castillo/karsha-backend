using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TarjetasPro.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InvitationExtras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Extra",
                table: "Payments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InvitationExtras",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvitationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Key = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvitationExtras", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvitationExtras_Invitations_InvitationId",
                        column: x => x.InvitationId,
                        principalTable: "Invitations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvitationExtras_InvitationId_Key",
                table: "InvitationExtras",
                columns: new[] { "InvitationId", "Key" },
                unique: true);

            // La mesa de regalos pasa a ser extra: quien ya la tenía en su invitación la conserva sin costo («heredado»).
            migrationBuilder.Sql("""
                INSERT INTO InvitationExtras (Id, InvitationId, [Key], Source, PaymentId, CreatedAt)
                SELECT NEWID(), i.Id, 'regalos', 'heredado', NULL, SYSUTCDATETIME()
                FROM Invitations i
                WHERE i.SectionsJson LIKE '%"type":"registry"%' OR i.SectionsJson LIKE '%"type":"gifts"%';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvitationExtras");

            migrationBuilder.DropColumn(
                name: "Extra",
                table: "Payments");
        }
    }
}
