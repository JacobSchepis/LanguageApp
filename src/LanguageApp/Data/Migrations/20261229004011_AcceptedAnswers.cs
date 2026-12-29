using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageApp.Data.Migrations
{
    /// <inheritdoc />
    public partial class AcceptedAnswers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Accepted",
                table: "Cards",
                type: "TEXT",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "AcceptedEnglish",
                table: "Cards",
                type: "TEXT",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "Apart",
                table: "Cards",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Accepted",
                table: "Cards");

            migrationBuilder.DropColumn(
                name: "AcceptedEnglish",
                table: "Cards");

            migrationBuilder.DropColumn(
                name: "Apart",
                table: "Cards");
        }
    }
}
