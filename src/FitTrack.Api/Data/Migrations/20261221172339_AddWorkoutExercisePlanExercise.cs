using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitTrack.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkoutExercisePlanExercise : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PlanExerciseId",
                table: "WorkoutLogExercises",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkoutLogExercises_PlanExerciseId",
                table: "WorkoutLogExercises",
                column: "PlanExerciseId");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkoutLogExercises_PlanExercises_PlanExerciseId",
                table: "WorkoutLogExercises",
                column: "PlanExerciseId",
                principalTable: "PlanExercises",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkoutLogExercises_PlanExercises_PlanExerciseId",
                table: "WorkoutLogExercises");

            migrationBuilder.DropIndex(
                name: "IX_WorkoutLogExercises_PlanExerciseId",
                table: "WorkoutLogExercises");

            migrationBuilder.DropColumn(
                name: "PlanExerciseId",
                table: "WorkoutLogExercises");
        }
    }
}
