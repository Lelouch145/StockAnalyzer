using System.Text.Json.Serialization;

namespace StockAnalyzer.Api.Models.AlphaVantage;

public class AlphaVantageTickerSentiment
{
    [JsonPropertyName("ticker")]
    public string Ticker {get;set;} = string.Empty;
    [JsonPropertyName("relevance_score")]
    public string RelevanceScore {get;set;} = string.Empty;
    [JsonPropertyName("ticker_sentiment_score")]
    public string SentimentScore {get;set;} = string.Empty;
    [JsonPropertyName("ticker_sentiment_label")]
    public string SentimentLabel {get;set;} = string.Empty;
}