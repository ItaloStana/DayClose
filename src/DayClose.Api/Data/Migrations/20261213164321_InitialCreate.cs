using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DayClose.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    HourlyRateNormal = table.Column<decimal>(type: "numeric", nullable: false),
                    FixedExpenses = table.Column<decimal>(type: "numeric", nullable: false),
                    DefaultProject = table.Column<string>(type: "text", nullable: false),
                    LastAdoPollUtc = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WorkDays",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<string>(type: "text", nullable: true),
                    EndTime = table.Column<string>(type: "text", nullable: true),
                    BreakMinutes = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SharePointDoubled = table.Column<bool>(type: "boolean", nullable: true),
                    SharePointHours = table.Column<decimal>(type: "numeric", nullable: true),
                    SharePointIds = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkDays", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClosedWorkItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WorkDayId = table.Column<int>(type: "integer", nullable: false),
                    WiId = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    WorkItemType = table.Column<string>(type: "text", nullable: false),
                    CompletedWork = table.Column<decimal>(type: "numeric", nullable: true),
                    OriginalEstimate = table.Column<decimal>(type: "numeric", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsEstimativa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClosedWorkItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClosedWorkItems_WorkDays_WorkDayId",
                        column: x => x.WorkDayId,
                        principalTable: "WorkDays",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Settings",
                columns: new[] { "Id", "DefaultProject", "FixedExpenses", "HourlyRateNormal", "LastAdoPollUtc" },
                values: new object[] { 1, "Implantação", 150m, 22m, null });

            migrationBuilder.CreateIndex(
                name: "IX_ClosedWorkItems_WorkDayId_WiId",
                table: "ClosedWorkItems",
                columns: new[] { "WorkDayId", "WiId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkDays_WorkDate",
                table: "WorkDays",
                column: "WorkDate",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClosedWorkItems");

            migrationBuilder.DropTable(
                name: "Settings");

            migrationBuilder.DropTable(
                name: "WorkDays");
        }
    }
}
