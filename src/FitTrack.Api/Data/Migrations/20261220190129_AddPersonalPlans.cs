using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitTrack.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPersonalPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "TrainerId",
                table: "Plans",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "DurationWeeks",
                table: "Plans",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "OwnerClientId",
                table: "Plans",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plans_OwnerClientId",
                table: "Plans",
                column: "OwnerClientId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Plans_Owner",
                table: "Plans",
                sql: "([TrainerId] IS NOT NULL AND [OwnerClientId] IS NULL AND [DurationWeeks] IS NOT NULL) OR ([TrainerId] IS NULL AND [OwnerClientId] IS NOT NULL AND [DurationWeeks] IS NULL AND [IsTemplate] = 0 AND [IsPublished] = 0 AND [Price] = 0 AND [SourcePlanId] IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_Plans_Users_OwnerClientId",
                table: "Plans",
                column: "OwnerClientId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Plans_Users_OwnerClientId",
                table: "Plans");

            migrationBuilder.DropIndex(
                name: "IX_Plans_OwnerClientId",
                table: "Plans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Plans_Owner",
                table: "Plans");

            migrationBuilder.DropColumn(
                name: "OwnerClientId",
                table: "Plans");

            migrationBuilder.AlterColumn<int>(
                name: "TrainerId",
                table: "Plans",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "DurationWeeks",
                table: "Plans",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
