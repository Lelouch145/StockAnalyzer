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

        var test = await stockService.GetStockHistoryAsync("TEST", CancellationToken.None);
        Assert.Equal(2, dbContext.StockHistories.Count());
        var rows = dbContext.StockHistories
            .Where(x => x.Ticker == "TEST")
            .ToList();
        foreach(var row in rows)
        {
            row.FetchedAtUtc = DateTime.UtcNow.AddDays(-1);
        }
        dbContext.SaveChanges();
        var test2 = await stockService.GetStockHistoryAsync("TEST", CancellationToken.None);
        Assert.Equal(2, dbContext.StockHistories.Count());
    }
}