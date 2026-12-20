using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoldFire.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequireScenarioTitle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // AddScenarioTitle backfilled existing rows with an empty title, which the constraint would reject.
            migrationBuilder.Sql("UPDATE scenarios SET title = 'Untitled' WHERE length(btrim(title)) = 0;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_scenarios_title_not_blank",
                table: "scenarios",
                sql: "length(btrim(title)) > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_scenarios_title_not_blank",
                table: "scenarios");
        }
    }
}
