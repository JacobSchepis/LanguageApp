using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageApp.Data.Migrations
{
    /// <inheritdoc />
    public partial class SharedMeanings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Meaning",
                table: "Cards",
                type: "TEXT",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Cards",
                type: "TEXT",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Meaning",
                table: "Cards");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "Cards");
        }
    }
}
