using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageApp.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Language = table.Column<string>(type: "TEXT", maxLength: 2, nullable: false),
                    Topic = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Word = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Pronunciation = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    English = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Example = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    ExampleEnglish = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    IsStarter = table.Column<bool>(type: "INTEGER", nullable: false),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    AddedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    Progress_DueAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Progress_DueOn = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Progress_Ease = table.Column<double>(type: "REAL", nullable: false),
                    Progress_FirstStudied = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Progress_IntervalDays = table.Column<int>(type: "INTEGER", nullable: false),
                    Progress_Lapses = table.Column<int>(type: "INTEGER", nullable: false),
                    Progress_Repetitions = table.Column<int>(type: "INTEGER", nullable: false),
                    Progress_State = table.Column<int>(type: "INTEGER", nullable: false),
                    Progress_Step = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cards", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    NewCardsPerDay = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cards");

            migrationBuilder.DropTable(
                name: "Settings");
        }
    }
}
