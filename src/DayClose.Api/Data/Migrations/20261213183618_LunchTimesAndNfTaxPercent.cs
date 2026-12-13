using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DayClose.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class LunchTimesAndNfTaxPercent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LunchInTime",
                table: "WorkDays",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LunchOutTime",
                table: "WorkDays",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "NfTaxPercent",
                table: "Settings",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.UpdateData(
                table: "Settings",
                keyColumn: "Id",
                keyValue: 1,
                column: "NfTaxPercent",
                value: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LunchInTime",
                table: "WorkDays");

            migrationBuilder.DropColumn(
                name: "LunchOutTime",
                table: "WorkDays");

            migrationBuilder.DropColumn(
                name: "NfTaxPercent",
                table: "Settings");
        }
    }
}
