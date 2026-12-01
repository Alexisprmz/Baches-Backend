using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Baches.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CitizenReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReportedByCitizenId",
                table: "Reports",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Citizens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: false),
                    FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Citizens", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Reports_ReportedByCitizenId",
                table: "Reports",
                column: "ReportedByCitizenId");

            migrationBuilder.CreateIndex(
                name: "IX_Citizens_Email",
                table: "Citizens",
                column: "Email",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Reports_Citizens_ReportedByCitizenId",
                table: "Reports",
                column: "ReportedByCitizenId",
                principalTable: "Citizens",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Reports_Citizens_ReportedByCitizenId",
                table: "Reports");

            migrationBuilder.DropTable(
                name: "Citizens");

            migrationBuilder.DropIndex(
                name: "IX_Reports_ReportedByCitizenId",
                table: "Reports");

            migrationBuilder.DropColumn(
                name: "ReportedByCitizenId",
                table: "Reports");
        }
    }
}
