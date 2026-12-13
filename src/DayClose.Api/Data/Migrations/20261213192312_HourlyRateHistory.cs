using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DayClose.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class HourlyRateHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "HourlyRateHistoryJson",
                table: "Settings",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                """
                UPDATE "Settings"
                SET "HourlyRateHistoryJson" = '[{"effectiveFrom":"2000-01","rate":' || "HourlyRateNormal"::text || '}]'
                WHERE "Id" = 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HourlyRateHistoryJson",
                table: "Settings");
        }
    }
}
