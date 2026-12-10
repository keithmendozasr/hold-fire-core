using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoldFire.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class OneRunningAttemptPerScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ux_attempts_running_per_scheduling",
                table: "attempts",
                columns: new[] { "account_id", "scheduling_id" },
                unique: true,
                filter: "state NOT IN ('Submitted', 'NoDecisionSubmitted', 'Abandoned')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_attempts_running_per_scheduling",
                table: "attempts");
        }
    }
}
