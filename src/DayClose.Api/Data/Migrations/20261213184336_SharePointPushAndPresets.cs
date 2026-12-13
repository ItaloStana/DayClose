using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DayClose.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SharePointPushAndPresets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProjectName",
                table: "WorkDays",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SharePointSentAt",
                table: "WorkDays",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MsalTokenCache",
                table: "Settings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProjectPresetsJson",
                table: "Settings",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "Settings",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "MsalTokenCache", "ProjectPresetsJson" },
                values: new object[] { null, "[\"Implantação\"]" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProjectName",
                table: "WorkDays");

            migrationBuilder.DropColumn(
                name: "SharePointSentAt",
                table: "WorkDays");

            migrationBuilder.DropColumn(
                name: "MsalTokenCache",
                table: "Settings");

            migrationBuilder.DropColumn(
                name: "ProjectPresetsJson",
                table: "Settings");
        }
    }
}
