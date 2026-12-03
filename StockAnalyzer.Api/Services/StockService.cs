namespace StockAnalyzer.Api.Services;

using System.ComponentModel;
using System.Globalization;
using System.IO.Compression;
using System.Net.Quic;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.AlphaVantage;
using StockAnalyzer.Api.Models.Response;




public class StockService
{
    // Di för config, http och databas
    private readonly IConfiguration _configuration;
    private readonly HttpClient _httpClient;

    private readonly AppDbContext _dbContext;

    // contuctor för DI
    public StockService(HttpClient httpClient, IConfiguration configuration, AppDbContext dbContext)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _dbContext = dbContext;
    }
    // olika typer av parsing för att undivka göra koden mer repetetiv
    private decimal ParseDecimal(string value)
    {
        decimal.TryParse(value, CultureInfo.InvariantCulture, out decimal result);
        return result;
    }
    private long ParseLong(string value)
    {
        long.TryParse(value, out long result);
        return result;
    }
    private DateOnly ParsedDate(string value)
    {
        DateOnly.TryParse(value, CultureInfo.InvariantCulture, out DateOnly result);
        return result;
    }
    public async Task<StockHistoryResult> GetStockHistoryAsync(
        string ticker, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return new StockHistoryResult
            {
                ErrorType = StockApiError.InvalidTicker,
                Message = "Ticker cannot be empty"
            };
        }

        ticker = ticker.Trim().ToUpperInvariant();
        var fetchedAtUtc = DateTime.UtcNow;
        var metadata = await _dbContext.CacheMetadata
            .FirstOrDefaultAsync(entry => entry.Ticker == ticker, cancellationToken);

        if (metadata?.LastFetchedAtUtc.Date == fetchedAtUtc.Date)
        {
            return await ReadCachedHistoryAsync(ticker, cancellationToken);
        }

        var (daily, error) = await FetchDailyHistoryAsync(ticker, cancellationToken);
        if (error != null)
        {
            return error;
        }

        return await SaveHistoryAsync(ticker, daily!, metadata, fetchedAtUtc, cancellationToken);
    }

    private async Task<StockHistoryResult> ReadCachedHistoryAsync(
        string ticker, CancellationToken cancellationToken)
    {
        var rows = await _dbContext.StockHistories
            .Where(row => row.Ticker == ticker)
            .OrderByDescending(row => row.Date)
            .ToListAsync(cancellationToken);

        return new StockHistoryResult
        {
            History = rows.Select(MapHistoryDay).ToList(),
            ErrorType = StockApiError.None
        };
    }

    private async Task<(Dictionary<string, StockHistoryRaw>? Daily, StockHistoryResult? Error)>
        FetchDailyHistoryAsync(string ticker, CancellationToken cancellationToken)
    {
        var apiKey = _configuration["AlphaVantage:ApiKey"];
        var url = $"https://www.alphavantage.co/query?function=TIME_SERIES_DAILY&symbol={ticker}&apikey={apiKey}";
        var response = await _httpClient.GetAsync(url, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return (null, new StockHistoryResult
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "External api error"
            });
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var answer = JsonSerializer.Deserialize<AlphaVantageJson>(json);

        if (answer == null)
        {
            return (null, new StockHistoryResult
            {
                ErrorType = StockApiError.NoData,
                Message = "No data found"
            });
        }

        if (!string.IsNullOrWhiteSpace(answer.Information))
        {
            return (null, new StockHistoryResult
            {
                ErrorType = StockApiError.RateLimit,
                Message = answer.Information
            });
        }

        if (answer.Daily.Count == 0)
        {
            return (null, new StockHistoryResult
            {
                ErrorType = StockApiError.NoData,
                Message = "No data found"
            });
        }

        return (answer.Daily, null);
    }

    private async Task<StockHistoryResult> SaveHistoryAsync(
        string ticker,
        Dictionary<string, StockHistoryRaw> daily,
        StockCacheMetadata? metadata,
        DateTime fetchedAtUtc,
        CancellationToken cancellationToken)
    {
        var savedDates = await _dbContext.StockHistories
            .Where(row => row.Ticker == ticker)
            .Select(row => row.Date)
            .ToListAsync(cancellationToken);

        HashSet<DateOnly> knownDates = savedDates.ToHashSet();

        var rows = new List<StockHistoryEntity>();
        foreach (var (date, day) in daily)
        {
            rows.Add(new StockHistoryEntity
            {
                Ticker = ticker,
                Date = ParsedDate(date),
                Open = ParseDecimal(day.Open),
                High = ParseDecimal(day.High),
                Low = ParseDecimal(day.Low),
                Close = ParseDecimal(day.Close),
                Volume = ParseLong(day.Volume),
                FetchedAtUtc = fetchedAtUtc
            });
        }

        if (metadata == null)
        {
            _dbContext.CacheMetadata.Add(new StockCacheMetadata
            {
                Ticker = ticker,
                LastFetchedAtUtc = fetchedAtUtc
            });
        }
        else
        {
            metadata.LastFetchedAtUtc = fetchedAtUtc;
        }

        var rowsToInsert = rows.Where(row => knownDates.Add(row.Date)).ToList();
        _dbContext.StockHistories.AddRange(rowsToInsert);
        
        var history = rows.OrderByDescending(row => row.Date)
            .Select(MapHistoryDay)
            .ToList();

        await _dbContext.SaveChangesAsync(cancellationToken);

        return new StockHistoryResult
        {
            History = history,
            ErrorType = StockApiError.None
        };
    }

    private static StockHistory MapHistoryDay(StockHistoryEntity row)
    {
        return new StockHistory
        {
            Date = row.Date,
            Open = row.Open,
            High = row.High,
            Low = row.Low,
            Close = row.Close,
            Volume = row.Volume
        };
    }

    // Använder informationen som finns i history listan
    public StockResult StockResult(List<StockHistory> history, string ticker)
    {
        // Använder StockResult modellen för att kunna mappa innehållet
        StockResult result = new StockResult();

        var latestDay = history[0];
        var previousDay = history[1];

        result.Ticker = ticker;
        result.Price = latestDay.Close;
        result.Open = latestDay.Open;
        result.High = latestDay.High;
        result.Low = latestDay.Low;
        result.Volume = latestDay.Volume;
        result.PreviousClose = previousDay.Close;
        result.Change = latestDay.Close - previousDay.Close;
        result.ChangePercent = (latestDay.Close - previousDay.Close) / previousDay.Close * 100;
        result.LatestTradingDay =latestDay.Date;
        result.CreatedAt = DateOnly.FromDateTime(DateTime.Now);
        // Efter att jag har mappat allt så returnerar jag det
        return result;
    }
}