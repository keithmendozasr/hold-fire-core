using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoldFire.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deletion_requested_at",
                table: "accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "deleted_user_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scenario_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduling_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    state = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    reached_ready = table.Column<bool>(type: "boolean", nullable: false),
                    decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    no_decision_reason = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    no_decision_recorded_by_system = table.Column<bool>(type: "boolean", nullable: false),
                    score = table.Column<int>(type: "integer", nullable: true),
                    grading_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    grading_time_ms = table.Column<int>(type: "integer", nullable: true),
                    prompt_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    grader_model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    grader_calls = table.Column<int>(type: "integer", nullable: false),
                    input_tokens = table.Column<long>(type: "bigint", nullable: false),
                    output_tokens = table.Column<long>(type: "bigint", nullable: false),
                    cache_read_tokens = table.Column<long>(type: "bigint", nullable: false),
                    cache_write_tokens = table.Column<long>(type: "bigint", nullable: false),
                    started_in_hour = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_deleted_user_attempts", x => x.id);
                    table.ForeignKey(
                        name: "fk_deleted_user_attempts_prompt_versions_prompt_version_id",
                        column: x => x.prompt_version_id,
                        principalTable: "prompt_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deleted_user_attempts_scenario_versions_scenario_version_id",
                        column: x => x.scenario_version_id,
                        principalTable: "scenario_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deleted_user_attempts_schedulings_scheduling_id",
                        column: x => x.scheduling_id,
                        principalTable: "schedulings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_deleted_user_attempts_prompt_version_id",
                table: "deleted_user_attempts",
                column: "prompt_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_deleted_user_attempts_scenario_version_id",
                table: "deleted_user_attempts",
                column: "scenario_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_deleted_user_attempts_scheduling_id",
                table: "deleted_user_attempts",
                column: "scheduling_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "deleted_user_attempts");

            migrationBuilder.DropColumn(
                name: "deletion_requested_at",
                table: "accounts");
        }
    }
}
