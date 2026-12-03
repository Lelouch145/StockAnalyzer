using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.AlphaVantage;
using StockAnalyzer.Api.Models.Response;

namespace StockAnalyzer.Api.Services;

public class StockNewsService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;
    private readonly AppDbContext _dbContext;

    public StockNewsService(HttpClient httpClient, IConfiguration config, AppDbContext dbContext)
    {
        _httpClient = httpClient;
        _config = config;
        _dbContext = dbContext;
    }

    public async Task<StockNewsResult> GetNewsAsync(string ticker, DateOnly? fromDate, DateOnly? toDate, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.InvalidTicker,
                Message = "Ticker cant be empty"
            };
        }

        ticker = ticker.Trim().ToUpperInvariant();

        var validationError = ValidateDateRange(fromDate, toDate);
        if (validationError != null)
        {
            return validationError;
        }

        var requestedFrom = fromDate!.Value;
        var requestedTo = toDate!.Value;
        var fetchedAtUtc = DateTime.UtcNow;
        var missingDays = await GetMissingCacheDaysAsync(ticker, requestedFrom, requestedTo, fetchedAtUtc.AddHours(-6), cancellationToken);

        if (missingDays.Count == 0)
        {
            return await GetCachedNewsAsync(ticker, requestedFrom, requestedTo, cancellationToken);
        }

        var apiFromDate = missingDays.Min();
        var apiToDate = missingDays.Max();
        var apiKey = _config["AlphaVantage:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ConfigurationError,
                Message = "Api key is missing!!"
            };
        }

        var requestUrl = BuildNewsRequestUrl(ticker, apiKey, apiFromDate, apiToDate);
        using var response = await _httpClient.GetAsync(requestUrl, cancellationToken);
        var apiResult = await ReadNewsResponseAsync(response, ticker, cancellationToken);
        if (apiResult.ErrorType != StockApiError.None)
        {
            return apiResult;
        }

        await SaveMissingNewsAsync(ticker, apiResult.News, missingDays, fetchedAtUtc, cancellationToken);
        return await ReadNewsAfterCacheUpdateAsync(ticker, requestedFrom, requestedTo, cancellationToken);
    }

    private static StockNewsResult? ValidateDateRange(DateOnly? fromDate, DateOnly? toDate)
    {
        if (fromDate == null)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "From date is wrong"
            };
        }

        if (toDate == null)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "To date is wrong"
            };
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var tomorrow = today.AddDays(1);
        if (toDate >= tomorrow)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "To date cant be tomorrow or a future date"
            };
        }

        if (fromDate >= tomorrow)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "From date cant be tomorrow or a future date"
            };
        }

        if (fromDate.Value > toDate.Value)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "From date cant be a later date than toDate"
            };
        }

        return null;
    }

    private async Task<List<DateOnly>> GetMissingCacheDaysAsync(
        string ticker, DateOnly fromDate, DateOnly toDate, DateTime cacheCutoffUtc, CancellationToken cancellationToken)
    {
        var cachedDates = await _dbContext.StockNewsCacheDays
            .Where(day => day.Ticker == ticker
                && day.Date >= fromDate
                && day.Date <= toDate
                && day.LastFetchedAtUtc >= cacheCutoffUtc)
            .Select(day => day.Date)
            .ToListAsync(cancellationToken);

        var dates = new List<DateOnly>();
        for (var date = fromDate; date <= toDate; date = date.AddDays(1))
        {
            dates.Add(date);
        }

        return dates.Where(date => !cachedDates.Contains(date)).ToList();
    }

    private async Task<StockNewsResult> GetCachedNewsAsync(
        string ticker, DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken)
    {
        var fromDateTime = fromDate.ToDateTime(TimeOnly.MinValue);
        var toDateTimeExclusive = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var cachedNews = await _dbContext.StockNewsCaches
            .Where(cache => cache.Ticker == ticker
                && cache.TimePublishedUtc >= fromDateTime
                && cache.TimePublishedUtc < toDateTimeExclusive)
            .Select(cache => new StockNews
            {
                Ticker = ticker,
                Title = cache.Title,
                Summary = cache.Summary,
                Source = cache.Source,
                Url = cache.Url,
                PublishedAtUtc = cache.TimePublishedUtc,
                RelevanceScore = cache.RelevanceScore,
                SentimentScore = cache.TickerSentimentScore,
                SentimentLabel = cache.TickerSentimentLabel
            })
            .ToListAsync(cancellationToken);

        if (cachedNews.Count == 0)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.NoData,
                Message = "Database no data"
            };
        }

        return new StockNewsResult { News = cachedNews };
    }

    private static string BuildNewsRequestUrl(string ticker, string apiKey, DateOnly fromDate, DateOnly toDate)
    {
        const string baseAddress = "https://www.alphavantage.co/query?";
        var queryParts = new List<string>
        {
            "function=NEWS_SENTIMENT",
            "tickers=" + Uri.EscapeDataString(ticker),
            "apikey=" + Uri.EscapeDataString(apiKey),
            "time_from=" + Uri.EscapeDataString(fromDate.ToString("yyyyMMdd") + "T0000"),
            "time_to=" + Uri.EscapeDataString(toDate.ToString("yyyyMMdd") + "T2359")
        };

        return baseAddress + string.Join("&", queryParts);
    }

    private static async Task<StockNewsResult> ReadNewsResponseAsync(
        HttpResponseMessage response, string ticker, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "Problem from AlphaVantage api"
            };
        }

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        var apiResponse = JsonSerializer.Deserialize<AlphaVantageNewsResponse>(responseBody);

        if (apiResponse == null)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "The response from api is empty"
            };
        }

        if (!string.IsNullOrWhiteSpace(apiResponse.Information))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.RateLimit,
                Message = apiResponse.Information
            };
        }

        if (apiResponse.Feed == null)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.NoData,
                Message = "The feed from AlphaVantage is missing"
            };
        }

        if (!string.IsNullOrWhiteSpace(apiResponse.Note))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.RateLimit,
                Message = apiResponse.Note
            };
        }

        if (!string.IsNullOrWhiteSpace(apiResponse.ErrorMessage))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = apiResponse.ErrorMessage
            };
        }

        return new StockNewsResult { News = MapNews(apiResponse.Feed, ticker) };
    }

    private static List<StockNews> MapNews(List<AlphaVantageNewsArticle> feed, string ticker)
    {
        var news = new List<StockNews>();
        foreach (var article in feed)
        {
            var sentiment = article.TickerSentiment.FirstOrDefault(entry => entry.Ticker == ticker);
            if (sentiment == null)
            {
                continue;
            }

            var sentimentScore = ParseDecimal(sentiment.SentimentScore);
            if (sentimentScore == null)
            {
                continue;
            }

            var relevanceScore = ParseDecimal(sentiment.RelevanceScore);
            if (relevanceScore == null)
            {
                continue;
            }

            var publishedAtUtc = ParseTime(article.TimePublished);
            if (publishedAtUtc == null)
            {
                continue;
            }

            news.Add(new StockNews
            {
                Ticker = ticker,
                Title = article.Title,
                Summary = article.Summary,
                Source = article.Source,
                PublishedAtUtc = publishedAtUtc.Value,
                SentimentScore = sentimentScore.Value,
                RelevanceScore = relevanceScore.Value,
                Url = article.Url,
                SentimentLabel = sentiment.SentimentLabel
            });
        }

        return news;
    }

    private async Task SaveMissingNewsAsync(
        string ticker, List<StockNews> news, List<DateOnly> missingDays, DateTime fetchedAtUtc, CancellationToken cancellationToken)
    {
        var existingUrls = await _dbContext.StockNewsCaches
            .Where(cache => cache.Ticker == ticker)
            .Select(cache => cache.Url)
            .ToListAsync(cancellationToken);

        var newsToSave = news.Where(article => article.PublishedAtUtc.HasValue
            && missingDays.Contains(DateOnly.FromDateTime(article.PublishedAtUtc.Value))
            && !existingUrls.Contains(article.Url)).ToList();

        var existingCacheDays = await _dbContext.StockNewsCacheDays
            .Where(day => day.Ticker == ticker)
            .ToListAsync(cancellationToken);

        foreach (var article in newsToSave)
        {
            _dbContext.StockNewsCaches.Add(new StockNewsCache
            {
                Ticker = ticker,
                Title = article.Title,
                Summary = article.Summary,
                Source = article.Source,
                Url = article.Url,
                TimePublishedUtc = article.PublishedAtUtc ?? throw new InvalidOperationException("PublishedAtUtc saknas"),
                RelevanceScore = article.RelevanceScore,
                TickerSentimentScore = article.SentimentScore,
                TickerSentimentLabel = article.SentimentLabel
            });
        }

        foreach (var missingDay in missingDays)
        {
            var existingCacheDay = existingCacheDays.FirstOrDefault(day => day.Date == missingDay);
            if (existingCacheDay != null)
            {
                existingCacheDay.LastFetchedAtUtc = fetchedAtUtc;
            }
            else
            {
                _dbContext.StockNewsCacheDays.Add(new StockNewsCacheDay
                {
                    Ticker = ticker,
                    Date = missingDay,
                    LastFetchedAtUtc = fetchedAtUtc
                });
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<StockNewsResult> ReadNewsAfterCacheUpdateAsync(
        string ticker, DateOnly fromDate, DateOnly toDate, CancellationToken cancellationToken)
    {
        var cachedNews = await _dbContext.StockNewsCaches
            .Where(cache => cache.Ticker == ticker
                && cache.TimePublishedUtc >= fromDate.ToDateTime(TimeOnly.MinValue)
                && cache.TimePublishedUtc < toDate.AddDays(1).ToDateTime(TimeOnly.MinValue))
            .ToListAsync(cancellationToken);

        var combinedNews = cachedNews.Select(cache => new StockNews
        {
            Ticker = ticker,
            Title = cache.Title,
            Summary = cache.Summary,
            Source = cache.Source,
            Url = cache.Url,
            PublishedAtUtc = cache.TimePublishedUtc,
            RelevanceScore = cache.RelevanceScore,
            SentimentScore = cache.TickerSentimentScore,
            SentimentLabel = cache.TickerSentimentLabel
        }).ToList();

        return new StockNewsResult { News = combinedNews };
    }

    private static DateTime? ParseTime(string timePublished)
    {
        if (DateTime.TryParseExact(timePublished, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var publishedAtUtc))
        {
            return publishedAtUtc;
        }

        return null;
    }

    private static decimal? ParseDecimal(string value)
    {
        if (decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var score))
        {
            return score;
        }

        return null;
    }
}