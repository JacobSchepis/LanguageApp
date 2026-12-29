using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageApp.Data.Migrations
{
    /// <inheritdoc />
    public partial class ModuleContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Databases from before this column were filled with the first edition.
            migrationBuilder.AddColumn<int>(
                name: "ContentVersion",
                table: "Settings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "Cards",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContentVersion",
                table: "Settings");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Cards");
        }
    }
}
