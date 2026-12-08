using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShopFlow.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueActivePaymentPerOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Payments_OneActivePerOrder",
                table: "Payments",
                column: "OrderId",
                unique: true,
                filter: "\"Status\" IN ('Creating', 'Pending')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_OneActivePerOrder",
                table: "Payments");
        }
    }
}
