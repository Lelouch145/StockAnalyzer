using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Org.BouncyCastle.Ocsp;
using Org.BouncyCastle.Security;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.AlphaVantage;
using StockAnalyzer.Api.Models.Response;
using StockAnalyzer.Api.Services;

namespace StockAnalyzer.Tests;

public class UpdateReportServiceTests
{
    [Fact]
    public async Task GenerateReportAsync_WhenAnalysisExists_GeneratesAndSavesReport()
    {
        var palantir = new AlphaVantageJson
        {
            Daily = Enumerable.Range(0,50).ToDictionary(
                i => new DateOnly(2026, 8, 2).AddDays(-i).ToString("yyyy-MM-dd"),
                i =>
                {
                    decimal close = 120m - (i * 0.5m);

                    return new StockHistoryRaw
                    {
                        Open = (close - 1m).ToString(CultureInfo.InvariantCulture),
                        High = (close + 0.5m).ToString(CultureInfo.InvariantCulture),
                        Low = (close - 1.5m).ToString(CultureInfo.InvariantCulture),
                        Close = close.ToString(CultureInfo.InvariantCulture),
                        Volume = (i == 0 ? 3_000_000 : 1_000_000)
                        .ToString(CultureInfo.InvariantCulture)
                    };
                }
            )
        };
        var apple = new AlphaVantageJson
        {
            Daily = Enumerable.Range(0, 50).ToDictionary(
                i => new DateOnly(2026, 8, 2)
                    .AddDays(-i)
                    .ToString("yyyy-MM-dd"),
                i =>
                {
                    decimal close = i % 2 == 0 ? 200.5m : 199.5m;

                    return new StockHistoryRaw
                    {
                        Open = 200m.ToString(CultureInfo.InvariantCulture),
                        High = 203m.ToString(CultureInfo.InvariantCulture),
                        Low = 197m.ToString(CultureInfo.InvariantCulture),
                        Close = close.ToString(CultureInfo.InvariantCulture),
                        Volume = 2_000_000L.ToString(CultureInfo.InvariantCulture)
                    };
                })
        };

        var tesla = new AlphaVantageJson
        {
            Daily = Enumerable.Range(0, 50).ToDictionary(
                i => new DateOnly(2026, 8, 2)
                    .AddDays(-i)
                    .ToString("yyyy-MM-dd"),
                i =>
                {
                    decimal close = 250m + (i * 1.5m);

                    return new StockHistoryRaw
                    {
                        Open = (close + 4m).ToString(CultureInfo.InvariantCulture),
                        High = (close + 15m).ToString(CultureInfo.InvariantCulture),
                        Low = (close - 1m).ToString(CultureInfo.InvariantCulture),
                        Close = close.ToString(CultureInfo.InvariantCulture),
                        Volume = (i == 0 ? 500_000 : 2_000_000).ToString(CultureInfo.InvariantCulture)
                    };
                })
        };
        


        var jsonPalantir = JsonSerializer.Serialize(palantir);
        var jsonApple = JsonSerializer.Serialize(apple);
        var jsonTesla = JsonSerializer.Serialize(tesla);

        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(jsonPalantir, Encoding.UTF8, "application/json");
        HttpResponseMessage fakeDataApple = new HttpResponseMessage(HttpStatusCode.OK);
        fakeDataApple.Content = new StringContent(jsonApple, Encoding.UTF8, "application/json");
        HttpResponseMessage fakeDataTesla = new HttpResponseMessage(HttpStatusCode.OK);
        fakeDataTesla.Content = new StringContent(jsonTesla, Encoding.UTF8, "application/json");
        Dictionary<string, HttpResponseMessage> response = new Dictionary<string, HttpResponseMessage>
        {
            ["PLTR"] = fakeData,
            ["AAPL"] = fakeDataApple,
            ["TSLA"] = fakeDataTesla
        };
        var handler = new HttpHelper.ManyTickers(response);
        var httpClient = new HttpClient(handler);
        var fakeKey = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "fakeKey"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(fakeKey).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        WatchList watchListpltr = new WatchList
        {
            Id = 1,
            Ticker = "PLTR",
            CreatedAtUtc = DateTime.UtcNow
        };
        WatchList watchListapple = new WatchList
        {
            Id = 2,
            Ticker = "AAPL",
            CreatedAtUtc = DateTime.UtcNow
        };
        WatchList watchListTesla = new WatchList
        {
            Id = 3,
            Ticker = "TSLA",
            CreatedAtUtc = DateTime.UtcNow
        };

        dbContext.Watchlist.AddRange(watchListpltr, watchListapple, watchListTesla);
        dbContext.SaveChanges();

        StockService service = new StockService(httpClient, config, dbContext);

        Analyze analyze = new Analyze();
        WatchListService watchListService = new WatchListService(dbContext);
        UpdateReport updateReport = new UpdateReport(dbContext);
       
       var result = await updateReport.GenerateReportAsync(watchListService, service, analyze, CancellationToken.None);
        Assert.NotNull(result);
        var test = JsonSerializer.Deserialize<List<AnalyzeValue>>(result.ReportJson);

        
        Assert.Equal(1, dbContext.UpdateReport.Count());
        Assert.NotEmpty(result.ReportJson);
        Assert.Equal("Daily", result.PeriodType);
        Assert.NotEmpty(result.Summary);
        Assert.NotNull(test);
        Assert.Equal(3, test.Count());
        Assert.Contains(test, t=> t.Ticker == "PLTR");
        Assert.Contains(test, t=> t.Ticker == "TSLA");
        Assert.Contains(test, t=> t.Ticker == "AAPL");
        Assert.Equal($"Generated report for 3 stocks:" + Environment.NewLine +
        $"Bullish 2, Neutral 0" + Environment.NewLine +
        $"Bearish 1, High risk 1" + Environment.NewLine +
        $"Best performing: PLTR, Worst performing TSLA", result.Summary);
        
        
        


    }
}