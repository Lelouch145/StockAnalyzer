using Microsoft.Extensions.Configuration;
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
}
