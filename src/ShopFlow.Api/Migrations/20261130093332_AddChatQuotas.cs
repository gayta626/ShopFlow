using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopFlow.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddChatQuotas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChatQuotas",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    MinuteWindowStartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    MinuteCount = table.Column<int>(type: "integer", nullable: false),
                    QuotaDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DailyCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatQuotas", x => x.UserId);
                    table.CheckConstraint("CK_ChatQuotas_DailyCount", "\"DailyCount\" >= 0");
                    table.CheckConstraint("CK_ChatQuotas_MinuteCount", "\"MinuteCount\" >= 0");
                    table.ForeignKey(
                        name: "FK_ChatQuotas_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChatQuotas");
        }
    }
}
