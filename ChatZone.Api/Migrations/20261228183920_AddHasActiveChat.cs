using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChatZone.Migrations
{
    /// <inheritdoc />
    public partial class AddHasActiveChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasActiveChat",
                table: "Person",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // people who are already in a chat
            migrationBuilder.Sql("""
                UPDATE Person SET HasActiveChat = 1
                WHERE IdPerson IN (
                    SELECT IdFirstPerson FROM SingleChat WHERE FinishedAt IS NULL
                    UNION SELECT IdSecondPerson FROM SingleChat WHERE FinishedAt IS NULL
                    UNION SELECT IdGroupMember FROM GroupMember);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasActiveChat",
                table: "Person");
        }
    }
}
