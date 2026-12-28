using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoldFire.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Only the dev-only sign-in has made sessions so far, and they do not say how or for what they were started.
            migrationBuilder.Sql("DELETE FROM sessions;");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "last_used_at",
                table: "sessions",
                type: "timestamp with time zone",
                nullable: false);

            migrationBuilder.AddColumn<string>(
                name: "method",
                table: "sessions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false);

            migrationBuilder.AddColumn<string>(
                name: "mode",
                table: "sessions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "can_read_reasoning",
                table: "accounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "email",
                table: "accounts",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name",
                table: "accounts",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "accounts",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Trainee");

            // The default only fills existing development rows.
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN role DROP DEFAULT;");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "set_up_at",
                table: "accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_accounts_email",
                table: "accounts",
                column: "email",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_accounts_admin_email",
                table: "accounts",
                sql: "role = 'Trainee' OR (email IS NOT NULL AND email LIKE '%@holdfire.app')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_accounts_email_lower_case",
                table: "accounts",
                sql: "email = lower(email)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_accounts_email",
                table: "accounts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_accounts_admin_email",
                table: "accounts");

            migrationBuilder.DropCheckConstraint(
                name: "ck_accounts_email_lower_case",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "last_used_at",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "method",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "mode",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "can_read_reasoning",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "email",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "name",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "role",
                table: "accounts");

            migrationBuilder.DropColumn(
                name: "set_up_at",
                table: "accounts");
        }
    }
}
