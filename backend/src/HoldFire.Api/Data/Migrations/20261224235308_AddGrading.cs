using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoldFire.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGrading : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "correct_decision",
                table: "scenario_versions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "NoShoot");

            // The default only fills existing development rows. A later load that forgets the decision must fail, not score against a guess.
            migrationBuilder.Sql("ALTER TABLE scenario_versions ALTER COLUMN correct_decision DROP DEFAULT;");

            migrationBuilder.AddColumn<string>(
                name: "expected_answer",
                table: "scenario_versions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "image_description",
                table: "scenario_versions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "sample_answer0",
                table: "scenario_versions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "sample_answer3",
                table: "scenario_versions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "sample_answer5",
                table: "scenario_versions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "feedback",
                table: "attempts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "grader_model_id",
                table: "attempts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "grading_finished_at",
                table: "attempts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "grading_requested_at",
                table: "attempts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "grading_run_id",
                table: "attempts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "grading_started_at",
                table: "attempts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "grading_status",
                table: "attempts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "grading_time_ms",
                table: "attempts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "grading_trigger",
                table: "attempts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "points_covered",
                table: "attempts",
                type: "text[]",
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "points_missed",
                table: "attempts",
                type: "text[]",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "prompt_version_id",
                table: "attempts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "questions",
                table: "attempts",
                type: "text[]",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "score",
                table: "attempts",
                type: "integer",
                nullable: true);

            // Attempts submitted before grading existed: the ones a grader would have answered can be graded by a trainee's retry.
            migrationBuilder.Sql("""
                UPDATE attempts
                SET grading_status = CASE
                    WHEN state = 'NoDecisionSubmitted' AND no_decision_reason IN ('Pace', 'Distraction') THEN 'NotRequired'
                    ELSE 'NotGraded'
                END
                WHERE state IN ('Submitted', 'NoDecisionSubmitted');
                """);

            migrationBuilder.CreateTable(
                name: "banned_phrases",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    phrase = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_banned_phrases", x => x.id);
                    table.CheckConstraint("ck_banned_phrases_phrase_not_blank", "length(btrim(phrase)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "grading_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trigger = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    result = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grading_runs", x => x.id);
                    table.ForeignKey(
                        name: "fk_grading_runs_attempts_attempt_id",
                        column: x => x.attempt_id,
                        principalTable: "attempts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "prompt_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false),
                    grade_instructions = table.Column<string>(type: "text", nullable: false),
                    feedback_instructions = table.Column<string>(type: "text", nullable: false),
                    questions_instructions = table.Column<string>(type: "text", nullable: false),
                    active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prompt_versions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "grader_calls",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    grading_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    prompt_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    input_tokens = table.Column<long>(type: "bigint", nullable: false),
                    output_tokens = table.Column<long>(type: "bigint", nullable: false),
                    cache_read_tokens = table.Column<long>(type: "bigint", nullable: false),
                    cache_write_tokens = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grader_calls", x => x.id);
                    table.ForeignKey(
                        name: "fk_grader_calls_grading_runs_grading_run_id",
                        column: x => x.grading_run_id,
                        principalTable: "grading_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_grader_calls_prompt_versions_prompt_version_id",
                        column: x => x.prompt_version_id,
                        principalTable: "prompt_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_attempts_grading_started_at",
                table: "attempts",
                column: "grading_started_at",
                filter: "grading_status = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "ix_attempts_prompt_version_id",
                table: "attempts",
                column: "prompt_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_banned_phrases_phrase",
                table: "banned_phrases",
                column: "phrase",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_grader_calls_grading_run_id",
                table: "grader_calls",
                column: "grading_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_grader_calls_prompt_version_id",
                table: "grader_calls",
                column: "prompt_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_grading_runs_attempt_id",
                table: "grading_runs",
                column: "attempt_id");

            migrationBuilder.CreateIndex(
                name: "ix_prompt_versions_number",
                table: "prompt_versions",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_prompt_versions_active",
                table: "prompt_versions",
                column: "active",
                unique: true,
                filter: "active");

            migrationBuilder.AddForeignKey(
                name: "fk_attempts_prompt_versions_prompt_version_id",
                table: "attempts",
                column: "prompt_version_id",
                principalTable: "prompt_versions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_attempts_prompt_versions_prompt_version_id",
                table: "attempts");

            migrationBuilder.DropTable(
                name: "banned_phrases");

            migrationBuilder.DropTable(
                name: "grader_calls");

            migrationBuilder.DropTable(
                name: "grading_runs");

            migrationBuilder.DropTable(
                name: "prompt_versions");

            migrationBuilder.DropIndex(
                name: "ix_attempts_grading_started_at",
                table: "attempts");

            migrationBuilder.DropIndex(
                name: "ix_attempts_prompt_version_id",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "correct_decision",
                table: "scenario_versions");

            migrationBuilder.DropColumn(
                name: "expected_answer",
                table: "scenario_versions");

            migrationBuilder.DropColumn(
                name: "image_description",
                table: "scenario_versions");

            migrationBuilder.DropColumn(
                name: "sample_answer0",
                table: "scenario_versions");

            migrationBuilder.DropColumn(
                name: "sample_answer3",
                table: "scenario_versions");

            migrationBuilder.DropColumn(
                name: "sample_answer5",
                table: "scenario_versions");

            migrationBuilder.DropColumn(
                name: "feedback",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "grader_model_id",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "grading_finished_at",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "grading_requested_at",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "grading_run_id",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "grading_started_at",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "grading_status",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "grading_time_ms",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "grading_trigger",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "points_covered",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "points_missed",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "prompt_version_id",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "questions",
                table: "attempts");

            migrationBuilder.DropColumn(
                name: "score",
                table: "attempts");
        }
    }
}
