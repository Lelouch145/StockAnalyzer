using System.Diagnostics.Tracing;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models;
using StockAnalyzer.Api.Models.Response;
using StockAnalyzer.Api.Services;

namespace StockAnalyzer.Tests;

public class DatabasTest
{
    [Fact]
    public async Task GetStockHistoryAsync_ValidResponse_SaveHistoryToDatabase()
    {
        var json = """
        {

                "Time Series (Daily)": {
                "2026-06-26": {
                    "1. open": "120",
                    "2. high": "160",
                    "3. low": "80",
                    "4. close": "115",
                    "5. volume": "30300"
                },
                "2026-06-27": {
                    "1. open": "110",
                    "2. high": "120",
                    "3. low": "90",
                    "4. close": "100",
                    "5. volume": "20200"
                }
        
            }
        }
        """;

        var alphaVantageJson = HttpHelper.httpClientHelper(json);
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        var config = new ConfigurationBuilder().Build();

        StockService stockService = new StockService(alphaVantageJson, config, dbContext);

        
        var test = await stockService.GetStockHistoryAsync("TEST", CancellationToken.None);
        DateOnly expectedDate = new DateOnly(2026, 06, 26);
        Assert.Equal(2, dbContext.StockHistories.Count());
        var foundRow = dbContext.StockHistories.FirstOrDefault(x => x.Ticker == "TEST" && x.Date == expectedDate);
        Assert.NotNull(foundRow);
        Assert.Equal("TEST", foundRow.Ticker);
        Assert.Equal(115, foundRow.Close);
        Assert.Equal(expectedDate, foundRow.Date);
        Assert.Equal(30300, foundRow.Volume);


    }
    
    [Fact]
    public async Task GetStockHistoryAsync_Fresh_Cache_Use()
    {

        StockHistoryEntity entity = new StockHistoryEntity()
        {
            Ticker = "TEST",
            Open = 120,
            High = 160,
            Low = 80,
            Close = 100,
            Volume = 30300,
            Date = new DateOnly(2026, 6, 27),
            FetchedAtUtc = DateTime.UtcNow

        };
        StockCacheMetadata metaData = new StockCacheMetadata()
        {
            Ticker = "TEST",
            LastFetchedAtUtc = DateTime.UtcNow
        };

        var config = new ConfigurationBuilder().Build();

        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.InternalServerError);
        
        FakeHttpMessageHandler handler = new FakeHttpMessageHandler(fakeData);
        HttpClient httpClient = new HttpClient(handler);
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        dbContext.StockHistories.AddRange(entity);
        dbContext.CacheMetadata.Add(metaData);
        dbContext.SaveChanges();


        StockService stockService = new StockService(httpClient, config, dbContext);
        var result = await stockService.GetStockHistoryAsync("TEST", CancellationToken.None);
        var row = dbContext.StockHistories.FirstOrDefault(x => x.Ticker == "TEST");
        Assert.NotNull(result);
        Assert.Single(dbContext.StockHistories);
        Assert.Single(result.History);
        Assert.Equal(100, result.History[0].Close);
        Assert.NotNull(row);
        



    }
    [Fact]
    public async Task GetStockHistoryAsync_Duplicate_Rows_Test()
    {
        string json = """
        {

                "Time Series (Daily)": {
                "2026-06-26": {
                    "1. open": "120",
                    "2. high": "160",
                    "3. low": "80",
                    "4. close": "115",
                    "5. volume": "30300"
                },
                "2026-06-27": {
                    "1. open": "110",
                    "2. high": "120",
                    "3. low": "90",
                    "4. close": "100",
                    "5. volume": "20200"
                }
        
            }
        }
        """;
        var config = new ConfigurationBuilder().Build();

        HttpClient httpClient = HttpHelper.httpClientHelper(json);
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        StockService stockService = new StockService(httpClient, config, dbContext);

        await stockService.GetStockHistoryAsync("TEST", CancellationToken.None);
        Assert.Equal(2, await dbContext.StockHistories.CountAsync());

        var metadata = await dbContext.CacheMetadata.SingleAsync(row => row.Ticker == "TEST");
        metadata.LastFetchedAtUtc = metadata.LastFetchedAtUtc.AddDays(-1);
        await dbContext.SaveChangesAsync();

        var refreshed = await stockService.GetStockHistoryAsync("TEST", CancellationToken.None);

        Assert.Equal(StockApiError.None, refreshed.ErrorType);
        Assert.Equal(2, refreshed.History.Count);
        Assert.Equal(2, await dbContext.StockHistories.CountAsync());
    }

    [Fact]
    public async Task GetStockHistoryAsync_WhenApiReturnsExistingAndNewDates_SavesOnlyNewDate()
    {
        var existingDate = new DateOnly(2026, 6, 26);
        var newDate = new DateOnly(2026, 6, 29);
        var previousFetch = DateTime.UtcNow.AddDays(-1);
        var (context, connection) = TestDbHelper.CreateDbContext();
        await using var sqliteConnection = connection;
        await using var dbContext = context;

        dbContext.StockHistories.Add(new StockHistoryEntity
        {
            Ticker = "TEST",
            Date = existingDate,
            Close = 100m,
            FetchedAtUtc = previousFetch
        });
        dbContext.CacheMetadata.Add(new StockCacheMetadata
        {
            Ticker = "TEST",
            LastFetchedAtUtc = previousFetch
        });
        await dbContext.SaveChangesAsync();

        var json = """
            {
                "Time Series (Daily)": {
                    "2026-06-26": {
                        "1. open": "100",
                        "2. high": "106",
                        "3. low": "98",
                        "4. close": "105",
                        "5. volume": "1000"
                    },
                    "2026-06-29": {
                        "1. open": "110",
                        "2. high": "116",
                        "3. low": "108",
                        "4. close": "115",
                        "5. volume": "1200"
                    }
                }
            }
            """;

        using var httpClient = HttpHelper.httpClientHelper(json);
        var config = new ConfigurationBuilder().Build();
        var stockService = new StockService(httpClient, config, dbContext);

        var result = await stockService.GetStockHistoryAsync("TEST", CancellationToken.None);

        Assert.Equal(StockApiError.None, result.ErrorType);

        var savedRows = await dbContext.StockHistories
            .AsNoTracking()
            .Where(row => row.Ticker == "TEST")
            .OrderBy(row => row.Date)
            .ToListAsync();

        Assert.Collection(savedRows,
            row =>
            {
                Assert.Equal(existingDate, row.Date);
                Assert.Equal(100m, row.Close);
            },
            row =>
            {
                Assert.Equal(newDate, row.Date);
                Assert.Equal(115m, row.Close);
            });
    }
}