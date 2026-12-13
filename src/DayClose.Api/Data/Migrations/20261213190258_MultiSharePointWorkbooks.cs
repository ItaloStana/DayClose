using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace DayClose.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class MultiSharePointWorkbooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SharePointWorkbooks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "text", nullable: false),
                    DownloadUrl = table.Column<string>(type: "text", nullable: false),
                    ShareUrl = table.Column<string>(type: "text", nullable: false),
                    SheetMonthsJson = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SharePointWorkbooks", x => x.Id);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO "SharePointWorkbooks" ("Id", "Title", "DownloadUrl", "ShareUrl", "SheetMonthsJson", "UpdatedAt")
                VALUES (
                    1,
                    'Italo 2026',
                    'https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM?download=1',
                    'https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM',
                    '[]',
                    NOW()
                );
                SELECT setval('"SharePointWorkbooks_Id_seq"', 1, true);
                """);

            migrationBuilder.AddColumn<int>(
                name: "SharePointWorkbookId",
                table: "WorkDays",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql("""UPDATE "WorkDays" SET "SharePointWorkbookId" = 1 WHERE "SharePointWorkbookId" IS NULL;""");

            migrationBuilder.AlterColumn<int>(
                name: "SharePointWorkbookId",
                table: "WorkDays",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.DropIndex(
                name: "IX_WorkDays_WorkDate",
                table: "WorkDays");

            migrationBuilder.CreateIndex(
                name: "IX_WorkDays_SharePointWorkbookId_WorkDate",
                table: "WorkDays",
                columns: new[] { "SharePointWorkbookId", "WorkDate" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkDays_SharePointWorkbooks_SharePointWorkbookId",
                table: "WorkDays",
                column: "SharePointWorkbookId",
                principalTable: "SharePointWorkbooks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkDays_SharePointWorkbooks_SharePointWorkbookId",
                table: "WorkDays");

            migrationBuilder.DropTable(
                name: "SharePointWorkbooks");

            migrationBuilder.DropIndex(
                name: "IX_WorkDays_SharePointWorkbookId_WorkDate",
                table: "WorkDays");

            migrationBuilder.DropColumn(
                name: "SharePointWorkbookId",
                table: "WorkDays");

            migrationBuilder.CreateIndex(
                name: "IX_WorkDays_WorkDate",
                table: "WorkDays",
                column: "WorkDate",
                unique: true);
        }
    }
}
