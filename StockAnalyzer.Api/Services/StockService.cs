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
    // Hämtar Stock historik från extärn api. Ticker är aktire förkortning
    public async Task<StockHistoryResult> GetStockHistoryAsync(string ticker, CancellationToken cancellationToken)
    {
        
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return new StockHistoryResult
            {
                ErrorType = StockApiError.InvalidTicker,
                Message = "Ticker cannot be empty"  
            };
        }
        // gör case normalisering
        ticker = ticker.Trim().ToUpperInvariant();
        // Sparar tiden
        var fetchedAtUtc = DateTime.UtcNow;
        // Hämtar tickern från CacheMetadata
        var metaData = await _dbContext.CacheMetadata
            .FirstOrDefaultAsync(x => x.Ticker == ticker, cancellationToken);
        // Kontrollerar om meta data inte är null
        if(metaData != null)
        {
            // om dagens datum stämmer med metaData datumet
            if(fetchedAtUtc.Date == metaData.LastFetchedAtUtc.Date)
            {
                
                Console.WriteLine("Using database cache");
                // Hämtar Tickern med datumet nyast först och gör till en lista
                var databasAktie = await _dbContext.StockHistories
                    .Where(x => x.Ticker == ticker)
                    .OrderByDescending(x => x.Date)
                    .ToListAsync(cancellationToken);
                
                List<StockHistory> listForDatabas = new List<StockHistory>();
                // loopar igenom listan som jag har skapat i databasAktie
                foreach (var  databas in databasAktie)
                {
                    StockHistory historyDay = new StockHistory
                    {
                        Date = databas.Date,
                        Open = databas.Open,
                        High = databas.High,
                        Low = databas.Low,
                        Close = databas.Close,
                        Volume = databas.Volume

                    };
                    listForDatabas.Add(historyDay);
                }
                // returnerar den hittade informationen
                return new StockHistoryResult
                {
                    History = listForDatabas,
                    ErrorType = StockApiError.None,
                    
                };
            }
        }

        
        // _configuration läser apikey som står i AlphaVantage
        string? apiKey = _configuration["AlphaVantage:ApiKey"];
        Console.WriteLine("Calling Alpha Vantage API");
        // Skickar ApiKey och ticker till extärna api för aktie data
        string url = $"https://www.alphavantage.co/query?function=TIME_SERIES_DAILY&symbol={ticker}&apikey={apiKey}";
        // Väntar på response från extärna api
        var response = await _httpClient.GetAsync(url, cancellationToken);
        // Om extärna api inte ger en success status kod
        if (!response.IsSuccessStatusCode)
        {
            // returnerar StockHistoryResult med Enum och en meddelande
            return new StockHistoryResult
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "External api error"
            };
        }
        // väntar på response så den innehåll skas läsas som sträng
        var json = await response.Content.ReadAsStringAsync(cancellationToken);

        // av serialiserar json så den matchar AlphaVantageJson annars går det inte
        var answer = JsonSerializer.Deserialize<AlphaVantageJson>(json);
        if (answer == null)
        {
            return new StockHistoryResult
            {
                ErrorType = StockApiError.NoData,
                Message = "No data found"
            };
        }
        if (!string.IsNullOrWhiteSpace(answer.Information))
        {
            return new StockHistoryResult
            {
                ErrorType = StockApiError.RateLimit,
                Message = answer.Information
            };
        }
        

        // Skapar lista som är baserat på StockHistory
        List<StockHistory> stockHistory = new List<StockHistory>();
        // Sakapar listan som ska sparas in i databasem
        List<StockHistoryEntity> entityList = new List<StockHistoryEntity>();
        
        if (answer.Daily.Count == 0 )
        {
            return new StockHistoryResult
            {
                ErrorType = StockApiError.NoData,
                Message = "No data found"
            };
        }
    
        var existingRows = await _dbContext.StockHistories
            .Where(x => x.Ticker == ticker)
            .ToListAsync(cancellationToken);

        // for-loop som tar daglig data från answer
        foreach (var data in answer.Daily)
        {
            var parsedDate = ParsedDate(data.Key);
            // Skapar en ny StockHistory och lägger till data som den behöver
            StockHistory historyDay = new StockHistory
            {
                Date = parsedDate,
                Open = ParseDecimal(data.Value.Open),
                High = ParseDecimal(data.Value.High),
                Low = ParseDecimal(data.Value.Low),
                Close = ParseDecimal(data.Value.Close),
                Volume = ParseLong(data.Value.Volume),

            };
            var existingDate = existingRows
                .FirstOrDefault(x => x.Date == parsedDate);
            
            if(existingDate != null)
            {
                
            }
            else
            {
                // Information för att läggas till i databasen
                StockHistoryEntity entity = new StockHistoryEntity
                {
                    Ticker = ticker,
                    Date = parsedDate,
                    Open = ParseDecimal(data.Value.Open),
                    High = ParseDecimal(data.Value.High),
                    Low = ParseDecimal(data.Value.Low),
                    Close = ParseDecimal(data.Value.Close),
                    Volume = ParseLong(data.Value.Volume),
                    FetchedAtUtc = fetchedAtUtc,

                    
                };
                entityList.Add(entity);
            }
            
            // Sparar den till listan
            stockHistory.Add(historyDay);
        }

        if(metaData == null)
        {
            StockCacheMetadata newMetaData = new StockCacheMetadata()
            {
                Ticker = ticker,
                LastFetchedAtUtc = fetchedAtUtc
            };
            _dbContext.CacheMetadata.Add(newMetaData);
        }
        else
        {
            metaData.LastFetchedAtUtc = fetchedAtUtc;
        }
        _dbContext.StockHistories.AddRange(entityList);
        var stockHistories = stockHistory.OrderByDescending(t => t.Date).ToList();
        // Om allt går bra så returnerar listan och assignar den som History
        // Och History är baserat på StockHistory modellen.
        await _dbContext.SaveChangesAsync(cancellationToken);
        return new StockHistoryResult
        {
            History = stockHistories,
            ErrorType = StockApiError.None,
            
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