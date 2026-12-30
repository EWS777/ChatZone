using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChatZone.Migrations
{
    /// <inheritdoc />
    public partial class AddSingleGroupAdminIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // groups that already have several admins keep the longest-standing one
            migrationBuilder.Sql("""
                WITH Admins AS (
                    SELECT IsAdmin, ROW_NUMBER() OVER (PARTITION BY IdChat ORDER BY JoinedAt, IdGroupMember) AS Position
                    FROM GroupMember WHERE IsAdmin = 1
                )
                UPDATE Admins SET IsAdmin = 0 WHERE Position > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_GroupMember_IdChat",
                table: "GroupMember",
                column: "IdChat",
                unique: true,
                filter: "[IsAdmin] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GroupMember_IdChat",
                table: "GroupMember");
        }
    }
}
