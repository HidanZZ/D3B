using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace D3B.Storage.Migrations
{
    /// <inheritdoc />
    public partial class SmithmagicItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SmithmagicItems",
                columns: table => new
                {
                    Uid = table.Column<int>(type: "INTEGER", nullable: false),
                    ItemId = table.Column<int>(type: "INTEGER", nullable: false),
                    Runes = table.Column<string>(type: "TEXT", nullable: false),
                    Criticals = table.Column<int>(type: "INTEGER", nullable: false),
                    Neutrals = table.Column<int>(type: "INTEGER", nullable: false),
                    Failures = table.Column<int>(type: "INTEGER", nullable: false),
                    KamasSpent = table.Column<long>(type: "INTEGER", nullable: false),
                    Unpriced = table.Column<int>(type: "INTEGER", nullable: false),
                    ExoAttempts = table.Column<int>(type: "INTEGER", nullable: false),
                    ExoKamas = table.Column<long>(type: "INTEGER", nullable: false),
                    ExoRunId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Duration = table.Column<TimeSpan>(type: "TEXT", nullable: false),
                    FirstAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    LastAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SmithmagicItems", x => new { x.Uid, x.ItemId });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SmithmagicItems");
        }
    }
}
