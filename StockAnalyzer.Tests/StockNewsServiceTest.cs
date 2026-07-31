using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.Response;
using StockAnalyzer.Api.Services;

namespace StockAnalyzer.Tests;

public class StockNEwsServiceTest
{
    [Fact]
    public async Task GetNewsAsync_WhenTickerIsEmpty_ReturnsInvalidTicker()
    {
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        HttpClient httpClient = new HttpClient();
        var config = new ConfigurationBuilder().Build();

        StockNewsService service = new StockNewsService(httpClient, config, dbContext);

        var result = await service.GetNewsAsync("", new DateOnly(2026,07,20), 
        new DateOnly (2026,07,22), CancellationToken.None);

        Assert.Equal(StockApiError.InvalidTicker, result.ErrorType);

    }

    [Fact]
    public async Task GetNewsAsync_WhenApiReturnsNews_MapsResponseCorrectly()
    {
        string Json = """"
            {
                "feed": [
                    {
                        "title": "pltr best performing",
                        "summary": "good",
                        "source": "idk",
                        "url": "seems right",
                        "time_published": "20260720T143000",
                        "ticker_sentiment": [{
                            "ticker": "PLTR",
                            "relevance_score": "0.700",
                            "ticker_sentiment_score": "0.2500",
                            "ticker_sentiment_label": "Bullish" 
                        }]
                    }
                ]
            }
        """";

        var httpClient = HttpHelper.httpClientHelper(Json);
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        var configValues = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "fake-api-eky"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();

        StockNewsService service = new StockNewsService(httpClient, config, dbContext);

        var result = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,19), new DateOnly(2026,07,21), 
        CancellationToken.None);

        Assert.NotNull(result.News);

        var news = Assert.Single(result.News);
        Assert.Equal("PLTR", news.Ticker);
        Assert.Equal("good", news.Summary);
        Assert.Equal("idk", news.Source);
        Assert.Equal("seems right", news.Url);
        Assert.Equal(new DateTime(2026, 7, 20, 14, 30, 0), news.PublishedAtUtc);
        Assert.Equal(0.700m, news.RelevanceScore);
        Assert.Equal(0.2500m, news.SentimentScore);
        Assert.Equal("Bullish", news.SentimentLabel);

    }

    [Fact]
    public async Task GetNewsAsync_WhenApiReturnsNews_SavesNewsAndCacheDayToDatabase()
    {
            string Json = """"
            {
                "feed": [
                    {
                        "title": "pltr best performing",
                        "summary": "good",
                        "source": "idk",
                        "url": "seems right",
                        "time_published": "20260720T143000",
                        "ticker_sentiment": [{
                            "ticker": "PLTR",
                            "relevance_score": "0.700",
                            "ticker_sentiment_score": "0.2500",
                            "ticker_sentiment_label": "Bullish" 
                        }]
                    }
                ]
            }
        """";
        var httpClient = HttpHelper.httpClientHelper(Json);
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        var configValues = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "fake-api-eky"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(configValues).Build();

        StockNewsService service = new StockNewsService(httpClient, config, dbContext);

        var result = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,20), new DateOnly(2026,07,20), 
        CancellationToken.None);
        var test = Assert.Single(dbContext.StockNewsCaches);
        Assert.Equal("pltr best performing", test.Title);
        Assert.Equal(new DateTime(2026, 7, 20, 14, 30, 0), test.TimePublishedUtc);
        var test2 = Assert.Single(dbContext.StockNewsCacheDays);
        Assert.Equal(new DateOnly(2026,07,20), test2.Date);

    }

    [Fact]
    public async Task GetNewsAsync_WhenCacheIsFresh_ReturnsCachedNewsWithoutApiCall()
    {
        StockNewsCache stockNews = new StockNewsCache
        {
            Id = 1,
            Ticker = "PLTR",
            Title = "Performing well",
            Summary = "Good",
            Source = "Trust me bro",
            Url = "Right here",
            TimePublishedUtc = new DateTime(2026, 7, 20, 14, 30, 0),
            RelevanceScore = 0.250m,
            TickerSentimentScore = 0.579m,
            TickerSentimentLabel = "Alright"
        };

        StockNewsCacheDay cacheDay = new StockNewsCacheDay
        {
            Id = 1,
            Ticker = "PLTR",
            Date = new DateOnly(2026,07,20),
            LastFetchedAtUtc = DateTime.UtcNow
        };
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        dbContext.StockNewsCaches.Add(stockNews);
        dbContext.StockNewsCacheDays.Add(cacheDay);
        dbContext.SaveChanges();

        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        var fakeHttpHandler = new HttpHelper.FakeHttpHandler(fakeData);
        HttpClient httpClient = new HttpClient(fakeHttpHandler);
        var fakeKey = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "Fake_Key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(fakeKey).Build();

        StockNewsService service = new StockNewsService(httpClient, config, dbContext);

        var result = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,20), new DateOnly(2026,07,20), CancellationToken.None);

        Assert.NotNull(result);
       
        var news = Assert.Single(result.News);
        Assert.Equal("PLTR", news.Ticker);
        Assert.Equal(0, fakeHttpHandler.CallCount);
        Assert.Equal("Performing well", news.Title);

    }

    [Fact]
    public async Task GetNewsAsync_WhenSomeDaysAreCached_FetchesMissingDaysAndCombineResults()
    {
        string json = """"
            {
                "feed": [
                    {
                        "title": "pltr best performing",
                        "summary": "good",
                        "source": "idk",
                        "url": "seems right",
                        "time_published": "20260721T143000",
                        "ticker_sentiment": [{
                            "ticker": "PLTR",
                            "relevance_score": "0.700",
                            "ticker_sentiment_score": "0.2500",
                            "ticker_sentiment_label": "Bullish" 
                        }]
                    }
                ]
            }
        """";

        StockNewsCache cache = new StockNewsCache
        {
            Id = 1,
            Ticker = "PLTR",
            Title = "Performing well",
            Summary = "Good",
            Source = "Trust me bro",
            Url = "Right here",
            TimePublishedUtc = new DateTime(2026, 7, 20, 14, 30, 0),
            RelevanceScore = 0.250m,
            TickerSentimentScore = 0.579m,
            TickerSentimentLabel = "Alright"
        };

        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var fakeHandler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(fakeHandler);

        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        dbContext.StockNewsCaches.Add(cache);
        dbContext.SaveChanges();

        var fakeKey = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "fake_key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(fakeKey).Build();

        StockNewsService service = new StockNewsService(httpClient, config, dbContext);

        var result = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,20), new DateOnly(2026,07,21), CancellationToken.None);

        Assert.Equal(2, result.News.Count);
        Assert.Contains(result.News, news => news.Title == "Performing well");
        Assert.Contains(result.News, news => news.Title == "pltr best performing");
        



    }

    [Fact]
    public async Task GetNewsAsync_WhenCacheIsStale_FetchesFreshDataFromApi()
    {
        StockNewsCacheDay cache = new StockNewsCacheDay
        {
            Id = 1,
            Ticker = "PLTR",
            Date = new DateOnly(2026,7,21),
            LastFetchedAtUtc = DateTime.UtcNow.AddHours(-7)
        };
        var cacheLastFetchedAtUtc = cache.LastFetchedAtUtc;
        StockNewsCache cacheStock = new StockNewsCache
        {
            Id = 1,
            Ticker = "PLTR",
            Title = "Performing well",
            Summary = "good",
            Source = "idk",
            Url = "seems right",
            TimePublishedUtc = new DateTime(2026, 7, 21, 14, 30, 0),
            RelevanceScore = 0.250m,
            TickerSentimentScore = 0.579m,
            TickerSentimentLabel = "Alright"
        };

        string json = """"
            {
                "feed": [
                    {
                        "title": "pltr best performing",
                        "summary": "right",
                        "source": "chill",
                        "url": "test",
                        "time_published": "20260721T143000",
                        "ticker_sentiment": [{
                            "ticker": "PLTR",
                            "relevance_score": "0.250",
                            "ticker_sentiment_score": "0.579",
                            "ticker_sentiment_label": "Alright" 
                        }]
                    }
                ]
            }
        """";
        var fakeKey = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "fake_key"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(fakeKey).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        dbContext.StockNewsCacheDays.Add(cache);
        dbContext.StockNewsCaches.Add(cacheStock);
        dbContext.SaveChanges();
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var fakeHandler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(fakeHandler);

        StockNewsService service = new StockNewsService(httpClient, config, dbContext);

        var result = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,21), new DateOnly(2026,07,21), CancellationToken.None);

        Assert.Equal(1, fakeHandler.CallCount);
        Assert.Equal(2, dbContext.StockNewsCaches.Count());
        var test = Assert.Single(dbContext.StockNewsCacheDays);
        Assert.Contains(result.News, t => t.Title == "pltr best performing");
        Assert.True(test.LastFetchedAtUtc > cacheLastFetchedAtUtc);
        

    }

    [Fact]
    public async Task GetNewsAsync_DuplicatesAreNotSaved()
    {
        StockNewsCacheDay cacheDay = new StockNewsCacheDay
        {
            Id = 1,
            Ticker = "PLTR",
            Date = new DateOnly(2026,07,21),
            LastFetchedAtUtc = DateTime.UtcNow.AddHours(-7)
        };
        var cacheLastDayDate = cacheDay.LastFetchedAtUtc;
        StockNewsCache newsCache = new StockNewsCache
        {
            Id = 1,
            Ticker = "PLTR",
            Title = "good",
            Summary = "very good",
            Source = "trust me",
            Url = "bro",
            TimePublishedUtc = new DateTime(2026,07,21,14,30,0),
            RelevanceScore = 0.250m,
            TickerSentimentScore = 0.117m,
            TickerSentimentLabel = "fine"
        };
        string json = """"
            {
                "feed": [
                    {
                        "title": "good",
                        "summary": "very good",
                        "source": "trust me",
                        "url": "bro",
                        "time_published": "20260721T143000",
                        "ticker_sentiment": [{
                            "ticker": "PLTR",
                            "relevance_score": "0.250",
                            "ticker_sentiment_score": "0.117",
                            "ticker_sentiment_label": "fine" 
                        }]
                    }
                ]
            }
        """";
        var fakeKey = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "fakeKey"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(fakeKey).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        dbContext.StockNewsCacheDays.Add(cacheDay);
        dbContext.StockNewsCaches.Add(newsCache);
        dbContext.SaveChanges();
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var fakeHandler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(fakeHandler);

        StockNewsService service = new StockNewsService(httpClient,config,dbContext);

        var result = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,21), new DateOnly(2026,07,21), 
        CancellationToken.None);

        var test = Assert.Single(dbContext.StockNewsCacheDays);

        Assert.Equal(1, fakeHandler.CallCount);
        Assert.Equal(1, dbContext.StockNewsCaches.Count());
        Assert.Equal(1, dbContext.StockNewsCacheDays.Count());
        Assert.True(test.LastFetchedAtUtc > cacheLastDayDate);
    }

    [Fact]
    public async Task GetNewsAsync_DaysWithoutNewNews()
    {
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        var fakeKey = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "fakeKey"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(fakeKey).Build();
        string json = """"
            {
                "feed": []
            }
        """";
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.OK);
        fakeData.Content = new StringContent(json, Encoding.UTF8, "application/json");
        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);

        StockNewsService service = new StockNewsService(httpClient, config, dbContext);

        var result = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,20), new DateOnly(2026,07,20)
        ,CancellationToken.None);
        Assert.Empty(result.News);
        Assert.Equal(1, handler.CallCount);
        Assert.Equal(1, dbContext.StockNewsCacheDays.Count());
        Assert.Empty(dbContext.StockNewsCaches);

        var result2 = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,20), new DateOnly(2026,07,20)
        ,CancellationToken.None);
        Assert.Equal(1, handler.CallCount);
        Assert.Empty(result2.News);
        
    }

    [Fact]
    public async Task GetNewsAsync_WhenExternalApiReturns500_ReturnsExternalApiError()
    {
        HttpResponseMessage fakeData = new HttpResponseMessage(HttpStatusCode.InternalServerError);
        var handler = new HttpHelper.FakeHttpHandler(fakeData);
        var httpClient = new HttpClient(handler);
        var fakeKey = new Dictionary<string, string?>
        {
            ["AlphaVantage:ApiKey"] = "fakeKey"
        };
        var config = new ConfigurationBuilder().AddInMemoryCollection(fakeKey).Build();
        var (dbContext, connection) = TestDbHelper.CreateDbContext();

        StockNewsService service = new StockNewsService(httpClient,config,dbContext);

        var result = await service.GetNewsAsync("PLTR", new DateOnly(2026,07,20), new DateOnly(2026,07,20)
        ,CancellationToken.None);

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(StockApiError.ExternalApiError, result.ErrorType);
        Assert.Empty(dbContext.StockNewsCaches);
        Assert.Empty(dbContext.StockNewsCacheDays);
    }


}
