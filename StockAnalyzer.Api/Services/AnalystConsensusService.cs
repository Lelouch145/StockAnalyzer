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
    public async Task<AnalystConsensusResponse> GetAnalystConsensusAsync (string ticker, CancellationToken cancellationToken)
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
        var cacheData =  await _dbContext.AnalystConsensusCaches.FirstOrDefaultAsync(t => t.Ticker == ticker, cancellationToken);

        if(cacheData != null)
        {
            if(cacheData.LastFetchedAtUtc >= cacheCutoffUtc)
            {
                AnalystConsensusResponse cachemapping = new AnalystConsensusResponse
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
                return cachemapping;
            }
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

        string baseAddress = "https://www.alphavantage.co/query";

        List<string> queryParts = new List<string>()
        {
            "?function=OVERVIEW",
            "symbol=" + Uri.EscapeDataString(ticker),
            "apikey=" + Uri.EscapeDataString(apiKey)
        };

        string queryString = string.Join("&", queryParts);

        string completeUrl = baseAddress + queryString;

        using var response = await _httpClient.GetAsync(completeUrl, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = "problem from aplhavantage api for AnalystConsensus"
            };
        }

        var readResponse = await response.Content.ReadAsStringAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(readResponse))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.NoData,
                Message = "Could'nt read the response content"
            };
        }

        var apiResponse = JsonSerializer.Deserialize<AlphaVantageAnalystConsensus>(readResponse);

        if(apiResponse == null)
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
        else if (!string.IsNullOrWhiteSpace(apiResponse.Note))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.RateLimit,
                Message = apiResponse.Note
            };
        }
        else if (!string.IsNullOrWhiteSpace(apiResponse.ErrorMessage))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.ExternalApiError,
                Message = apiResponse.ErrorMessage
            };
        }
        if(string.IsNullOrWhiteSpace(apiResponse.Symbol))
        {
            return new AnalystConsensusResponse
            {
                ErrorType = StockApiError.NoData,
                Message = "apiResonse ticker is empty"
            };
        }

        int? strongBuy = GetInt(apiResponse.AnalystRatingStrongBuy);
        int? buy = GetInt(apiResponse.AnalystRatingBuy);
        int? hold = GetInt(apiResponse.AnalystRatingHold);
        int? sell = GetInt(apiResponse.AnalystRatingSell);
        int? strongSell = GetInt(apiResponse.AnalystRatingStrongSell);



        int totalAnalyst =  (strongBuy ?? 0) + (buy ?? 0) + (hold ?? 0) + (sell ?? 0) + (strongSell ?? 0);

        AnalystConsensusResponse analyst = new AnalystConsensusResponse()
        {
            Ticker = ticker,
            TargetPrice = GetDecimal(apiResponse.AnalystTargetPrice),
            StrongBuy = strongBuy,
            Buy = buy,
            Hold = hold,
            Sell = sell,
            StrongSell = strongSell,
            TotalAnalysts = totalAnalyst
        };
        if(cacheData == null)
        {
            AnalystConsensusCache newCacheData = new AnalystConsensusCache
            {
                Ticker = ticker,
                TargetPrice = analyst.TargetPrice,
                StrongBuy = analyst.StrongBuy,
                Buy = analyst.Buy,
                Hold = analyst.Hold,
                Sell = analyst.Sell,
                StrongSell = analyst.StrongSell,
                TotalAnalysts = analyst.TotalAnalysts,
                LastFetchedAtUtc = fetchedAtUtc

            };
            _dbContext.AnalystConsensusCaches.Add(newCacheData);
        }
        else
        {
            cacheData.Ticker = ticker;
            cacheData.TargetPrice = analyst.TargetPrice;
            cacheData.StrongBuy = analyst.StrongBuy;
            cacheData.Buy = analyst.Buy;
            cacheData.Hold = analyst.Hold;
            cacheData.Sell = analyst.Sell;
            cacheData.StrongSell = analyst.StrongSell;
            cacheData.TotalAnalysts = analyst.TotalAnalysts;
            cacheData.LastFetchedAtUtc = fetchedAtUtc;

        }
        await _dbContext.SaveChangesAsync(cancellationToken);

        return analyst;

    }
}