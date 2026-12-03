using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.AlphaVantage;
using StockAnalyzer.Api.Models.Response;

namespace StockAnalyzer.Api.Services;

public class AnalystConsensusService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;
    private readonly AppDbContext _dbContext;


    public AnalystConsensusService(HttpClient httpClient, IConfiguration config, AppDbContext dbContext)
    {
        _httpClient = httpClient;
        _config = config;
        _dbContext = dbContext;
    }

    private decimal? GetDecimal (string? value)
    {
        if(decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal result))
        {
            return result;
        }
        return null;
    }
    private int? GetInt (string? value)
    {
        if(int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result))
        {
            return result;
        }
        return null;
    }
    public async Task<AnalystConsensusResponse> GetAnalystConsensusAsync(
        string ticker, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.InvalidTicker,
                Message = "Ticker cant be empty"
            };
        }

        ticker = ticker.Trim().ToUpperInvariant();
        var fetchedAtUtc = DateTime.UtcNow;
        var cacheCutoffUtc = DateTime.UtcNow.AddHours(-6);
        var cacheData = await _dbContext.AnalystConsensusCaches
            .FirstOrDefaultAsync(entry => entry.Ticker == ticker, cancellationToken);

        if (cacheData != null && cacheData.LastFetchedAtUtc >= cacheCutoffUtc)
        {
            return MapCachedConsensus(ticker, cacheData);
        }

        var apiKey = _config["AlphaVantage:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.ConfigurationError,
                Message = "Api key is missing"
            };
        }

        var requestUrl = BuildConsensusRequestUrl(ticker, apiKey);
        using var response = await _httpClient.GetAsync(requestUrl, cancellationToken);
        var consensus = await ReadConsensusResponseAsync(response, ticker, cancellationToken);

        if (consensus.ErrorType != StockApiError.None)
        {
            return consensus;
        }

        await SaveConsensusAsync(cacheData, consensus, fetchedAtUtc, cancellationToken);
        return consensus;
    }

    private static AnalystConsensusResponse MapCachedConsensus(
        string ticker, AnalystConsensusCache cacheData)
    {
        return new AnalystConsensusResponse
        {
            Ticker = ticker,
            TargetPrice = cacheData.TargetPrice,
            StrongBuy = cacheData.StrongBuy,
            Buy = cacheData.Buy,
            Hold = cacheData.Hold,
            Sell = cacheData.Sell,
            StrongSell = cacheData.StrongSell,
            TotalAnalysts = cacheData.TotalAnalysts
        };
    }

    private static string BuildConsensusRequestUrl(string ticker, string apiKey)
    {
        return "https://www.alphavantage.co/query?function=OVERVIEW"
            + "&symbol=" + Uri.EscapeDataString(ticker)
            + "&apikey=" + Uri.EscapeDataString(apiKey);
    }

    private async Task<AnalystConsensusResponse> ReadConsensusResponseAsync(
        HttpResponseMessage response, string ticker, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "problem from aplhavantage api for AnalystConsensus"
            };
        }

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.NoData,
                Message = "Could'nt read the response content"
            };
        }

        var apiResponse = JsonSerializer.Deserialize<AlphaVantageAnalystConsensus>(responseBody);
        if (apiResponse == null)
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "response from alphavantage is empty"
            };
        }

        if (!string.IsNullOrWhiteSpace(apiResponse.Information))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.RateLimit,
                Message = apiResponse.Information
            };
        }

        if (!string.IsNullOrWhiteSpace(apiResponse.Note))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.RateLimit,
                Message = apiResponse.Note
            };
        }

        if (!string.IsNullOrWhiteSpace(apiResponse.ErrorMessage))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = apiResponse.ErrorMessage
            };
        }

        if (string.IsNullOrWhiteSpace(apiResponse.Symbol))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.NoData,
                Message = "apiResonse ticker is empty"
            };
        }

        return MapApiConsensus(ticker, apiResponse);
    }

    private AnalystConsensusResponse MapApiConsensus(
        string ticker, AlphaVantageAnalystConsensus apiResponse)
    {
        var strongBuy = GetInt(apiResponse.AnalystRatingStrongBuy);
        var buy = GetInt(apiResponse.AnalystRatingBuy);
        var hold = GetInt(apiResponse.AnalystRatingHold);
        var sell = GetInt(apiResponse.AnalystRatingSell);
        var strongSell = GetInt(apiResponse.AnalystRatingStrongSell);

        return new AnalystConsensusResponse
        {
            Ticker = ticker,
            TargetPrice = GetDecimal(apiResponse.AnalystTargetPrice),
            StrongBuy = strongBuy,
            Buy = buy,
            Hold = hold,
            Sell = sell,
            StrongSell = strongSell,
            TotalAnalysts = (strongBuy ?? 0) + (buy ?? 0) + (hold ?? 0)
                + (sell ?? 0) + (strongSell ?? 0)
        };
    }

    private async Task SaveConsensusAsync(
        AnalystConsensusCache? cacheData,
        AnalystConsensusResponse consensus,
        DateTime fetchedAtUtc,
        CancellationToken cancellationToken)
    {
        var entry = cacheData ?? new AnalystConsensusCache();
        entry.Ticker = consensus.Ticker;
        entry.TargetPrice = consensus.TargetPrice;
        entry.StrongBuy = consensus.StrongBuy;
        entry.Buy = consensus.Buy;
        entry.Hold = consensus.Hold;
        entry.Sell = consensus.Sell;
        entry.StrongSell = consensus.StrongSell;
        entry.TotalAnalysts = consensus.TotalAnalysts;
        entry.LastFetchedAtUtc = fetchedAtUtc;

        if (cacheData == null)
        {
            _dbContext.AnalystConsensusCaches.Add(entry);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}