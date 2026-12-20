using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitTrack.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanSetRepsMax : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TargetRepsMax",
                table: "PlanExerciseSets",
                type: "int",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PlanExerciseSets_RepsRange",
                table: "PlanExerciseSets",
                sql: "[TargetRepsMax] IS NULL OR [TargetRepsMax] >= [TargetReps]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PlanExerciseSets_RepsRange",
                table: "PlanExerciseSets");

            migrationBuilder.DropColumn(
                name: "TargetRepsMax",
                table: "PlanExerciseSets");
        }
    }
}
