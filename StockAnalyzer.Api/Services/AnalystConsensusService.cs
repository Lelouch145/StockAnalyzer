using System.Globalization;
using System.Text.Json;
using StockAnalyzer.Api.Models.AlphaVantage;
using StockAnalyzer.Api.Models.Response;

namespace StockAnalyzer.Api.Services;

public class AnalystConsensusService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;

    public AnalystConsensusService(HttpClient httpClient, IConfiguration config)
    {
        _httpClient = httpClient;
        _config = config;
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


        return analyst;

    }
}