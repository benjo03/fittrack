using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitTrack.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentOpenIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_Payments_ClientPlanId_Open",
                table: "Payments",
                column: "ClientPlanId",
                unique: true,
                filter: "[Status] IN (0, 1)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Payments_ClientPlanId_Open",
                table: "Payments");
        }
    }
}
