using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.Response;
using StockAnalyzer.Api.Services;

namespace StockAnalyzer.Tests;

public class AnalystConsensusTests
{
    [Fact]
    public async Task GetAnalystConsensusAsync_WhenCacheIsEmpty_FetchesFromApiAndSavesCache()
    {
        string json = """"
        {
            "Symbol": "PLTR",
            "AnalystTargetPrice": "100",
            "AnalystRatingStrongBuy": "30",
            "AnalystRatingBuy": "15",
            "AnalystRatingHold": "10",
            "AnalystRatingSell": "5",
            "AnalystRatingStrongSell": "15"
        }
        """";

        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        var key = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "secret_key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(key).Build();
        
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");

        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);

        AnalystConsensusService service = new AnalystConsensusService(httpClient,config,dbContext);

        var result = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal("PLTR", result.Ticker);
        Assert.Equal(100, result.TargetPrice);
        Assert.Equal(30, result.StrongBuy);
        Assert.Equal(15, result.Buy);
        Assert.Equal(10, result.Hold);
        Assert.Equal(5, result.Sell);
        Assert.Equal(15, result.StrongSell);
        Assert.Equal(75, result.TotalAnalysts);
        Assert.Single(dbContext.AnalystConsensusCaches);
    }

    [Fact]
    public async Task GetAnalystConsensusAsync_WhenCacheIsFresh_ReturnsCachedDataWithoutApiCall()
    {
        AnalystConsensusCache cache = new AnalystConsensusCache
        {
            Ticker = "PLTR",
            TargetPrice = 100m,
            StrongBuy = 15,
            Buy = 10,
            Hold = 20,
            Sell = 10,
            StrongSell = 10,
            TotalAnalysts = 55,
            LastFetchedAtUtc = DateTime.UtcNow
        };
        var config = new ConfigurationBuilder().Build();
        HttpResponseMessage fake = new HttpResponseMessage(HttpStatusCode.OK);
        var handler = new HttpHelper.FakeHttpHandler(fake);
        var httpClient = new HttpClient(handler);
        var (dbContext, connection) = TestDbHelper.CreateDbContext(); 
        dbContext.AnalystConsensusCaches.Add(cache);
        dbContext.SaveChanges();

        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);
        var result = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        var test = Assert.Single(dbContext.AnalystConsensusCaches);
        Assert.Equal(0, handler.CallCount);
        Assert.Equal(55, test.TotalAnalysts);
        Assert.Equal(15, test.StrongBuy);
    }


    [Fact]
    public async Task GetAnalystConsensusAsync_WhenCacheIsStale_UpdatesCacheFromApi()
    {
        AnalystConsensusCache cache = new AnalystConsensusCache
        {
            Ticker = "PLTR",
            TargetPrice = 100m,
            StrongBuy = 15,
            Buy = 10,
            Hold = 20,
            Sell = 10,
            StrongSell = 10,
            TotalAnalysts = 55,
            LastFetchedAtUtc = DateTime.UtcNow.AddHours(-7)
        };
        var cacheLastFetchedAtUtc = cache.LastFetchedAtUtc;
        string json = """"
        {
            "Symbol": "PLTR",
            "AnalystTargetPrice": "100",
            "AnalystRatingStrongBuy": "30",
            "AnalystRatingBuy": "15",
            "AnalystRatingHold": "10",
            "AnalystRatingSell": "5",
            "AnalystRatingStrongSell": "15"
        }
        """";
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);
        var fakeKey = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "Test"
        };
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        var config = new ConfigurationBuilder().AddInMemoryCollection(fakeKey).Build();
        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);

        var result = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        var test = Assert.Single(dbContext.AnalystConsensusCaches);
        Assert.Equal(1, handler.CallCount);
        Assert.True(test.LastFetchedAtUtc > cacheLastFetchedAtUtc);
        Assert.Equal(1, dbContext.AnalystConsensusCaches.Count());
        Assert.Equal(30, result.StrongBuy);
        Assert.Equal(30, test.StrongBuy);


    }
    [Fact]
    public async Task GetAnalystConsensusAsync_WhenTickerEmpty_GetInvalidTicker()
    {
        string json = "";
        var httpClient = HttpHelper.httpClientHelper(json);
        var config = new ConfigurationBuilder().Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);
        var response = await service.GetAnalystConsensusAsync("", CancellationToken.None);
        Assert.Equal(StockApiError.InvalidTicker, response.ErrorType);
    }
    [Fact]
    public async Task GetAnalystConsensusAsync_WhenApiKeyMissing_GetConfigurationError()
    {
        string json = "";
        var httpClient = HttpHelper.httpClientHelper(json);
        var config = new ConfigurationBuilder().Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);
        var response = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        Assert.Equal(StockApiError.ConfigurationError, response.ErrorType);
        
    }
     [Fact]
    public async Task GetAnalystConsensusAsync_Http500_GetExternalApiError()
    {
        string json = "";
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.InternalServerError);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);
        var key = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(key).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);
        var response = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal(StockApiError.ExternalApiError, response.ErrorType);
        
    }
    [Fact]
    public async Task GetAnalystConsensusAsync_JsonHasInformationFromApi_GetRateLimit()
    {
        string json = """
            {
                "Information" : "blä"
            }
        """;
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);
        var key = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(key).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);
        var response = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal(StockApiError.RateLimit, response.ErrorType);
        
    }
    [Fact]
    public async Task GetAnalystConsensusAsync_JsonHasNoteFromApi_GetRateLimit()
    {
        string json = """
            {
                "Note" : "blä"
            }
        """;
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);
        var key = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(key).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);
        var response = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal(StockApiError.RateLimit, response.ErrorType);
        
    }
    [Fact]
    public async Task GetAnalystConsensusAsync_JsonErrorMessage_GetExternalApiError()
    {
        string json = """
            {
                "Error Message" : "blä"
            }
        """;
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);
        var key = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(key).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);
        var response = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal(StockApiError.ExternalApiError, response.ErrorType);
        
    }
    [Fact]
    public async Task GetAnalystConsensusAsync_InvalidAnalystRatingStrongBuy_GetNull_TotalAnalystCountItAsZero()
    {
        string json = """"
        {
            "Symbol": "PLTR",
            "AnalystTargetPrice": "100",
            "AnalystRatingStrongBuy": "z",
            "AnalystRatingBuy": "15",
            "AnalystRatingHold": "10",
            "AnalystRatingSell": "5",
            "AnalystRatingStrongSell": "15"
        }
        """";
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);
        var key = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(key).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        AnalystConsensusService service = new AnalystConsensusService(httpClient, config, dbContext);
        var response = await service.GetAnalystConsensusAsync("PLTR", CancellationToken.None);
        Assert.Null(response.StrongBuy);
        Assert.Equal(45, response.TotalAnalysts);
    }
}