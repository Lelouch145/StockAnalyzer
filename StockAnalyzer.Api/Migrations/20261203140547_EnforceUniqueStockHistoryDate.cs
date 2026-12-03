using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockAnalyzer.Api.Migrations;

/// <inheritdoc />
public partial class _20261203140547_EnforceUniqueStockHistoryDate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM "StockHistories"
            WHERE "Id" IN (
                SELECT "Id"
                FROM (
                    SELECT "Id",
                           ROW_NUMBER() OVER (
                               PARTITION BY "Ticker", "Date"
                               ORDER BY "FetchedAtUtc" DESC, "Id" DESC
                           ) AS "RowNumber"
                    FROM "StockHistories"
                ) AS "RankedHistory"
                WHERE "RowNumber" > 1
            );
            """);

        migrationBuilder.CreateIndex(
            name: "IX_StockHistories_Ticker_Date",
            table: "StockHistories",
            columns: new[] { "Ticker", "Date" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_StockHistories_Ticker_Date",
            table: "StockHistories");
    }
}
