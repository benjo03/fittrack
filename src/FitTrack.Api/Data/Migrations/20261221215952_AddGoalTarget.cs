using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitTrack.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGoalTarget : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "TargetDate",
                table: "UserGoals",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TargetWeightKg",
                table: "UserGoals",
                type: "decimal(7,2)",
                precision: 7,
                scale: 2,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserGoals_TargetBothOrNeither",
                table: "UserGoals",
                sql: "([TargetWeightKg] IS NULL AND [TargetDate] IS NULL) OR ([TargetWeightKg] IS NOT NULL AND [TargetDate] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_UserGoals_TargetBothOrNeither",
                table: "UserGoals");

            migrationBuilder.DropColumn(
                name: "TargetDate",
                table: "UserGoals");

            migrationBuilder.DropColumn(
                name: "TargetWeightKg",
                table: "UserGoals");
        }
    }
}
