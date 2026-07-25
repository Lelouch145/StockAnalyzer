using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;

namespace StockAnalyzer.Api.Models.AlphaVantage;

public class AlphaVantageAnalystConsensus
{
    [JsonPropertyName("Information")]
    public string? Information {get;set;}
    [JsonPropertyName("Note")]
    public string? Note {get;set;}
    [JsonPropertyName("Error Message")]
    public string? ErrorMessage {get;set;}
    [JsonPropertyName("Symbol")]
    public string? Symbol {get;set;}
    [JsonPropertyName("AnalystTargetPrice")]
    public string? AnalystTargetPrice {get;set;}
    [JsonPropertyName("AnalystRatingStrongBuy")]
    public string? AnalystRatingStrongBuy {get;set;}
    [JsonPropertyName("AnalystRatingBuy")]
    public string? AnalystRatingBuy {get;set;}
    [JsonPropertyName("AnalystRatingHold")]
    public string? AnalystRatingHold {get;set;}
    [JsonPropertyName("AnalystRatingSell")]
    public string? AnalystRatingSell {get;set;}
    [JsonPropertyName("AnalystRatingStrongSell")]
    public string? AnalystRatingStrongSell {get;set;}
}