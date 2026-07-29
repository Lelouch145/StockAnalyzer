using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockAnalyzer.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAnalystConsensusCache : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "analystConsensusCaches",
                columns: table => new
                {
                    Ticker = table.Column<string>(type: "TEXT", nullable: false),
                    TargetPrice = table.Column<decimal>(type: "TEXT", nullable: true),
                    StrongBuy = table.Column<int>(type: "INTEGER", nullable: true),
                    Buy = table.Column<int>(type: "INTEGER", nullable: true),
                    Hold = table.Column<int>(type: "INTEGER", nullable: true),
                    Sell = table.Column<int>(type: "INTEGER", nullable: true),
                    StrongSell = table.Column<int>(type: "INTEGER", nullable: true),
                    TotalAnalysts = table.Column<int>(type: "INTEGER", nullable: false),
                    LastFetchedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_analystConsensusCaches", x => x.Ticker);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "analystConsensusCaches");
        }
    }
}
