using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.AlphaVantage;
using StockAnalyzer.Api.Models.Response;
using StockAnalyzer.Api.Services;

namespace StockAnalyzer.Tests;

public class UpdateReportServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly SqliteConnection _connection;

    public UpdateReportServiceTests()
    {
        (_db, _connection) = TestDbHelper.CreateDbContext();
    }

    [Fact]
    public async Task GenerateReportAsync_WhenAnalysisExists_GeneratesAndSavesReport()
    {
        var result = await GenerateReportAsync(
            ("PLTR", History(50, PalantirDay)),
            ("AAPL", History(50, AppleDay)),
            ("TSLA", History(50, TeslaDay)));

        Assert.NotNull(result);
        var saved = Assert.Single(_db.UpdateReport.AsNoTracking());
        Assert.Equal(result.Id, saved.Id);
        Assert.Equal("Daily", saved.PeriodType);

        var analyses = JsonSerializer.Deserialize<List<AnalyzeValueV2>>(saved.ReportJson);
        Assert.NotNull(analyses);
        Assert.Equal(
            new[] { ("AAPL", "Neutral"), ("PLTR", "Bullish"), ("TSLA", "Bearish") },
            analyses.OrderBy(x => x.Ticker, StringComparer.Ordinal).Select(x => (x.Ticker, x.Signal)));

        var expectedSummary = string.Join(Environment.NewLine,
            "Generated report for 3 stocks:",
            "Bullish 1, Neutral 1",
            "Bearish 1",
            "High risk: TSLA (Bearish)",
            "Best performing: PLTR, Worst performing TSLA");
        Assert.Equal(expectedSummary, saved.Summary);
        Assert.Equal(saved.Summary, result.Summary);
    }

    [Fact]
    public async Task GenerateReportAsync_ListsHighRiskTickersInAlphabeticalOrderWithTheirSignals()
    {
        var result = await GenerateReportAsync(
            ("ZZZ", History(50, TeslaDay)),
            ("AAA", History(50, i =>
            {
                var close = 120m - i * 0.5m;
                return Quote(close, close + 5m, close - 5m, close, 1_000_000);
            })));

        Assert.NotNull(result);
        Assert.Contains("High risk: AAA (Bullish), ZZZ (Bearish)", result.Summary.Split(Environment.NewLine));
    }

    [Fact]
    public async Task GenerateReportAsync_WithMixedHistory_ReportsOnlyTheValidTicker()
    {
        var result = await GenerateReportAsync(
            ("SHORT", History(1, AppleDay)),
            ("PLTR", History(50, PalantirDay)),
            ("ALMOST", History(49, AppleDay)));

        Assert.NotNull(result);
        var analyses = JsonSerializer.Deserialize<List<AnalyzeValueV2>>(result.ReportJson);
        Assert.NotNull(analyses);
        Assert.Equal("PLTR", Assert.Single(analyses).Ticker);
        Assert.Contains("High risk: none", result.Summary.Split(Environment.NewLine));
    }

    [Fact]
    public async Task GenerateReportAsync_WhenAllHistoriesAreTooShort_SavesNothing()
    {
        var result = await GenerateReportAsync(("SHORT", History(2, AppleDay)));

        Assert.Null(result);
        Assert.Empty(_db.UpdateReport);
    }

    private async Task<UpdateReportEntity?> GenerateReportAsync(params (string Ticker, AlphaVantageJson History)[] stocks)
    {
        var responses = stocks.ToDictionary(s => s.Ticker, s =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(s.History) });
        using var client = new HttpClient(new HttpHelper.ManyTickers(responses));
        try
        {
            _db.Watchlist.AddRange(stocks.Select(s => new WatchList { Ticker = s.Ticker }));
            await _db.SaveChangesAsync();
            var config = new ConfigurationBuilder().Build();
            return await new UpdateReport(_db).GenerateReportAsync(new WatchListService(_db),
                new StockService(client, config, _db), new StockAnalyseV2(), CancellationToken.None);
        }
        finally
        {
            foreach (var response in responses.Values)
                response.Dispose();
        }
    }

    private static AlphaVantageJson History(int days, Func<int, StockHistoryRaw> quoteForDay) => new()
    {
        Daily = Enumerable.Range(0, days).ToDictionary(
            i => new DateOnly(2026, 8, 2).AddDays(-i).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            quoteForDay)
    };

    private static StockHistoryRaw PalantirDay(int i)
    {
        var close = 120m - i * 0.5m;
        return Quote(close - 1m, close + 0.5m, close - 1.5m, close, i == 0 ? 3_000_000 : 1_000_000);
    }

    private static StockHistoryRaw AppleDay(int i) =>
        Quote(200m, 203m, 197m, i % 2 == 0 ? 200.5m : 199.5m, 2_000_000);

    private static StockHistoryRaw TeslaDay(int i)
    {
        var close = 250m + i * 1.5m;
        return Quote(close + 4m, close + 15m, close - 1m, close, i == 0 ? 500_000 : 2_000_000);
    }

    private static StockHistoryRaw Quote(decimal open, decimal high, decimal low, decimal close, long volume) => new()
    {
        Open = open.ToString(CultureInfo.InvariantCulture),
        High = high.ToString(CultureInfo.InvariantCulture),
        Low = low.ToString(CultureInfo.InvariantCulture),
        Close = close.ToString(CultureInfo.InvariantCulture),
        Volume = volume.ToString(CultureInfo.InvariantCulture)
    };

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
