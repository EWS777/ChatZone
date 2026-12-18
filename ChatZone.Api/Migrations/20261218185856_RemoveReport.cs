using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChatZone.Migrations
{
    /// <inheritdoc />
    public partial class RemoveReport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Report");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Report",
                columns: table => new
                {
                    IdReport = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdGroupMessageReport = table.Column<int>(type: "int", nullable: true),
                    IdReported = table.Column<int>(type: "int", nullable: false),
                    IdReporter = table.Column<int>(type: "int", nullable: false),
                    IdSingleMessageReport = table.Column<int>(type: "int", nullable: true),
                    ReportMessage = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    ReportTheme = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Report", x => x.IdReport);
                    table.ForeignKey(
                        name: "FK_Report_GroupMessage_IdGroupMessageReport",
                        column: x => x.IdGroupMessageReport,
                        principalTable: "GroupMessage",
                        principalColumn: "IdGroupMessage",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Report_Person_IdReported",
                        column: x => x.IdReported,
                        principalTable: "Person",
                        principalColumn: "IdPerson",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Report_Person_IdReporter",
                        column: x => x.IdReporter,
                        principalTable: "Person",
                        principalColumn: "IdPerson",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Report_SingleMessage_IdSingleMessageReport",
                        column: x => x.IdSingleMessageReport,
                        principalTable: "SingleMessage",
                        principalColumn: "IdSingleMessage",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Report_IdGroupMessageReport",
                table: "Report",
                column: "IdGroupMessageReport",
                unique: true,
                filter: "[IdGroupMessageReport] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Report_IdReported",
                table: "Report",
                column: "IdReported");

            migrationBuilder.CreateIndex(
                name: "IX_Report_IdReporter",
                table: "Report",
                column: "IdReporter");

            migrationBuilder.CreateIndex(
                name: "IX_Report_IdSingleMessageReport",
                table: "Report",
                column: "IdSingleMessageReport",
                unique: true,
                filter: "[IdSingleMessageReport] IS NOT NULL");
        }
    }
}
