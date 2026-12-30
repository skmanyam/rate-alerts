using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RateAlerts.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CreateAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "alerts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    borrower_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    loan_product = table.Column<string>(type: "text", nullable: false),
                    target_rate = table.Column<decimal>(type: "numeric(5,3)", precision: 5, scale: 3, nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alerts", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_alerts_active_email_product_rate",
                table: "alerts",
                columns: new[] { "borrower_email", "loan_product", "target_rate" },
                unique: true,
                filter: "status = 'active'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alerts");
        }
    }
}
