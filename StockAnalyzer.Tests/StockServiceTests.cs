namespace StockAnalyzer.Tests;

using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using StockAnalyzer.Api.Models;
using System.Net;
using System.Text;
using StockAnalyzer.Api.Services;
using Microsoft.Extensions.Configuration;
using System.Drawing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using StockAnalyzer.Api.Data;

public class StockServiceTests
{
    [Fact]
    public async Task GetStockHistoryAsync_ValidResponse_ReturnsHistory()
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

        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        

        FakeHttpMessageHandler handler = new FakeHttpMessageHandler(fakeData);
        HttpClient httpClient = new HttpClient(handler);
        var config = new ConfigurationBuilder().Build();

        var (dbContext, connection) = TestDbHelper.CreateDbContext();



        StockService service = new StockService(httpClient, config, dbContext);

        var result = await service.GetStockHistoryAsync("Test");
        Assert.Equal(2, result.History.Count);
        Assert.Equal(StockApiError.None, result.ErrorType);
        Assert.Equal(new DateOnly(2026, 6, 27), result.History[0].Date);
        Assert.Equal(new DateOnly(2026, 6, 26), result.History[1].Date);
        Assert.Equal(110, result.History[0].Open);
        Assert.Equal(120, result.History[0].High);
        Assert.Equal(90, result.History[0].Low);
        Assert.Equal(100, result.History[0].Close);
        Assert.Equal(20_200, result.History[0].Volume);

    }
    [Fact]
    public async Task GetStockHistoryAsync_ServerError_ReturnsExternalApiError()
    {
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.InternalServerError);

        FakeHttpMessageHandler handler = new FakeHttpMessageHandler(fakeData);

        HttpClient client = new HttpClient(handler);
        var config = new ConfigurationBuilder().Build();

        var (dbContext, connection) = TestDbHelper.CreateDbContext();


        StockService service = new StockService(client, config, dbContext);

        var result = await service.GetStockHistoryAsync("Test");

        Assert.Equal(StockApiError.ExternalApiError, result.ErrorType);
    }

    [Fact]
    public async Task GetStockHistoryAsync_ValidHttp_ButNoData()
    {

        string json = """
        {
            
                "Time Series (Daily)": {
            }
        }
        """;
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        FakeHttpMessageHandler handler = new FakeHttpMessageHandler(fakeData);

        HttpClient client = new HttpClient(handler);

        var config = new ConfigurationBuilder().Build();

        var (dbContext, connection) = TestDbHelper.CreateDbContext();

        StockService service = new StockService(client, config, dbContext);

        var result = await service.GetStockHistoryAsync("TEST");
        Assert.Equal(StockApiError.NoData, result.ErrorType);
    }

    [Fact]
    public async Task GetStockHistoryAsync_InvalidTicker()
    {
        string json = """
            {
                "Time Series (Daily)": {
                "2026-06-26":{}
                }
            }
        """;

        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        FakeHttpMessageHandler handler = new FakeHttpMessageHandler(fakeData);
        HttpClient client = new HttpClient(handler);
        var config = new ConfigurationBuilder().Build();

        var (dbContext, connection) = TestDbHelper.CreateDbContext();


        StockService service = new StockService(client, config, dbContext);

        var result = await service.GetStockHistoryAsync(" ");
        Assert.Equal(StockApiError.InvalidTicker, result.ErrorType);
    }
}