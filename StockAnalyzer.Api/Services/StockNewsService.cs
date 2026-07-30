using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic;
using SQLitePCL;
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


    private DateTime? parsedTime(string timePublished)
    {
        if(DateTime.TryParseExact(timePublished, "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal
            |DateTimeStyles.AdjustToUniversal, out DateTime publishedAtUtc))
        {
            return publishedAtUtc;
        }
        return null;
    }
    private decimal? parsedDecimal(string value)
    {
        if(decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal score))
        {
            return score;
        }
        return null;
        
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

        if(fromDate == null)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "From date is wrong"
            };
        }
        else if(toDate == null)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "To date is wrong"
            };
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var tomorrow = today.AddDays(1);
        if(toDate == tomorrow ||toDate > tomorrow)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "To date cant be tomorrow or a future date"
            };
        }
        if(fromDate == tomorrow || fromDate > tomorrow)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "From date cant be tomorrow or a future date"
            };
        }
        if(fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ValidationError,
                Message = "From date cant be a later date than toDate"
            };
        }

        var fetchedAtUtc = DateTime.UtcNow;
        var cacheCutOffUtc = fetchedAtUtc.AddHours(-6);


        var apiFromDate = fromDate;
        var apiToDate = toDate;
        List<DateOnly>? missingDays = null;
        if(fromDate.HasValue && toDate.HasValue)
        {
            var cacheData =  await _dbContext.StockNewsCacheDays.Where(t => t.Ticker == ticker 
            && t.Date >= fromDate.Value && t.Date <= toDate.Value
            && t.LastFetchedAtUtc >= cacheCutOffUtc).Select(t => t.Date).ToListAsync(cancellationToken);
            List<DateOnly> dates = new List<DateOnly>();

            var from_Date = fromDate.Value;
            while(from_Date <= toDate.Value)
            {
                dates.Add(from_Date);
                from_Date = from_Date.AddDays(1);
            }
            var daysMissing = dates.Where(date => !cacheData.Contains(date)).ToList();

            missingDays = daysMissing;
            if(missingDays.Count == 0)
            {
                var fromDateTime = fromDate.Value.ToDateTime(TimeOnly.MinValue);
                var toDateTimeExclusive = toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
                var cacheNews = await _dbContext.StockNewsCaches.Where(t => t.Ticker == ticker && 
                t.TimePublishedUtc >= fromDateTime 
                && t.TimePublishedUtc < toDateTimeExclusive).Select(cache => new StockNews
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
                }).ToListAsync(cancellationToken);
                if(cacheNews.Count == 0)
                {
                    return new StockNewsResult
                    {
                        ErrorType = StockApiError.NoData,
                        Message = "Database no data"
                    };
                }
                else
                {
                    return new StockNewsResult
                    {
                        News = cacheNews
                    };
                }

            }
            apiFromDate = missingDays.Min();
            apiToDate = missingDays.Max();


        }




        string? apiKey = _config["AlphaVantage:ApiKey"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ConfigurationError,
                Message = "Api key is missing!!"
            };
        }

        string baseAddress = $"https://www.alphavantage.co/query?";

        List<string> queryParts = new List<string>()
        {
            "function=NEWS_SENTIMENT",
            "tickers=" + Uri.EscapeDataString(ticker),
            "apikey=" + Uri.EscapeDataString(apiKey)

        };

        if (apiFromDate.HasValue)
        {
            string timeFrom = apiFromDate.Value.ToString("yyyyMMdd") + "T0000";
            queryParts.Add("time_from=" + Uri.EscapeDataString(timeFrom));
        }
        if (apiToDate.HasValue)
        {
            string dateTo = apiToDate.Value.ToString("yyyyMMdd") + "T2359";
            queryParts.Add("time_to=" + Uri.EscapeDataString(dateTo));
        }
        string queryStrings = string.Join("&", queryParts);

        string completeUrl = baseAddress + queryStrings;

        using var response = await _httpClient.GetAsync(completeUrl, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "Problem from AlphaVantage api"
            };
        }

        var readResponse = await response.Content.ReadAsStringAsync(cancellationToken);

        var apiResponse = JsonSerializer.Deserialize<AlphaVantageNewsResponse>(readResponse);

        if(apiResponse == null)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "The response from api is empty"
            };
        }
        else if (!string.IsNullOrWhiteSpace(apiResponse.Information))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.RateLimit,
                Message = apiResponse.Information
            };
        }
        else if(apiResponse.Feed == null || apiResponse.Feed.Count == 0)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.NoData,
                Message = "The feed from AlphaVantage is empty"
            };
        }

        else if (!string.IsNullOrWhiteSpace(apiResponse.Note))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.RateLimit,
                Message = apiResponse.Note
            };
        }
        else if (!string.IsNullOrWhiteSpace(apiResponse.ErrorMessage))
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = apiResponse.ErrorMessage
            };
        }

        List<StockNews> stockNews = new List<StockNews>();

        foreach(var data in apiResponse.Feed)
        {
            var sentiment = data.TickerSentiment.FirstOrDefault(t => t.Ticker == ticker);

            if(sentiment == null)
            {
                continue;
            }
            var parsedScore = parsedDecimal(sentiment.SentimentScore);
            if(parsedScore == null)
            {
                continue;
            }
            var relevanceScore = parsedDecimal(sentiment.RelevanceScore);
            if(relevanceScore == null)
            {
                continue;
            }
            var publishedTime = parsedTime(data.TimePublished);
            
            if(publishedTime == null)
            {
                continue;
            }
            
            StockNews news = new StockNews
            {
                Ticker = ticker,
                Title = data.Title,
                Summary = data.Summary,
                Source = data.Source,
                PublishedAtUtc = publishedTime.Value,
                SentimentScore = parsedScore.Value,
                RelevanceScore = relevanceScore.Value,
                Url = data.Url,
                SentimentLabel = sentiment.SentimentLabel
                
                
            };
            stockNews.Add(news);
        }
        if(missingDays != null)
        {
            var existingUrls = await _dbContext.StockNewsCaches.Where(t => t.Ticker == ticker).Select(t => t.Url)
            .ToListAsync(cancellationToken);
            var newsToSave = stockNews.Where(t => t.PublishedAtUtc.HasValue && 
            missingDays.Contains(DateOnly.FromDateTime(t.PublishedAtUtc.Value)) && !existingUrls.Contains(t.Url)).ToList();

            var existingCacheDays = await _dbContext.StockNewsCacheDays.Where(t => t.Ticker == ticker).ToListAsync(cancellationToken);

            foreach(var data in newsToSave)
            {
                StockNewsCache newsCache = new StockNewsCache
                {
                    Ticker = ticker,
                    Title = data.Title,
                    Summary = data.Summary,
                    Source = data.Source,
                    Url = data.Url,
                    TimePublishedUtc = data.PublishedAtUtc ?? throw new InvalidOperationException("PublishedAtUtc saknas"),
                    RelevanceScore = data.RelevanceScore,
                    TickerSentimentScore = data.SentimentScore,
                    TickerSentimentLabel = data.SentimentLabel
                };
                _dbContext.StockNewsCaches.Add(newsCache);

            }

            foreach(var update in missingDays)
            {
                var existingCacheDate = existingCacheDays.FirstOrDefault(t => t.Date == update);

                if(existingCacheDate != null)
                {
                    existingCacheDate.LastFetchedAtUtc = fetchedAtUtc;
                }
                else
                {
                    StockNewsCacheDay cacheDay = new StockNewsCacheDay
                    {
                        Ticker = ticker,
                        Date = update,
                        LastFetchedAtUtc = fetchedAtUtc
                    };
                    _dbContext.StockNewsCacheDays.Add(cacheDay);
                }
            }
            await _dbContext.SaveChangesAsync(cancellationToken);

        
            var getStockNewsCaches = await _dbContext.StockNewsCaches.Where(t => t.Ticker == ticker && 
            t.TimePublishedUtc >= fromDate.Value.ToDateTime(TimeOnly.MinValue) 
            && t.TimePublishedUtc < toDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue)).ToListAsync(cancellationToken);

            var combinedNews = getStockNewsCaches.Select(t => new StockNews
            {
                Ticker = ticker,
                Title = t.Title,
                Summary = t.Summary,
                Source = t.Source,
                Url = t.Url,
                PublishedAtUtc = t.TimePublishedUtc,
                RelevanceScore = t.RelevanceScore,
                SentimentScore = t.TickerSentimentScore,
                SentimentLabel = t.TickerSentimentLabel
            }).ToList();
            return new StockNewsResult
            {
                News = combinedNews
            };

        }



        if(stockNews.Count == 0)
        {
            return new StockNewsResult
            {
                ErrorType = StockApiError.NoData,
                Message = "No data has been added"
            };
        }
        return new StockNewsResult
        {
            News = stockNews
        };




    }


}