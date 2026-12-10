using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoldFire.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddImageServedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "image_served_at",
                table: "attempts",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "image_served_at",
                table: "attempts");
        }
    }
}
