using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DayClose.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class WorkbookHourlyRates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "HourlyRateHistoryJson",
                table: "SharePointWorkbooks",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "HourlyRateNormal",
                table: "SharePointWorkbooks",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql(
                """
                UPDATE "SharePointWorkbooks" w
                SET "HourlyRateNormal" = s."HourlyRateNormal",
                    "HourlyRateHistoryJson" = CASE
                        WHEN s."HourlyRateHistoryJson" IS NULL OR s."HourlyRateHistoryJson" IN ('', '[]')
                        THEN '[{"effectiveFrom":"2000-01","rate":' || s."HourlyRateNormal"::text || '}]'
                        ELSE s."HourlyRateHistoryJson"
                    END
                FROM "Settings" s
                WHERE s."Id" = 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HourlyRateHistoryJson",
                table: "SharePointWorkbooks");

            migrationBuilder.DropColumn(
                name: "HourlyRateNormal",
                table: "SharePointWorkbooks");
        }
    }
}
