namespace StockAnalyzer.Api.Models.AlphaVantage;
using System.Text.Json.Serialization;

public class AlphaVantageNewsResponse
{
    [JsonPropertyName("Information")]
    public string? Information {get;set;} 
    [JsonPropertyName("Note")]
    public string? Note {get;set;}
    [JsonPropertyName("Error Message")]
    public string? ErrorMessage {get;set;}
    [JsonPropertyName("feed")]
    public List<AlphaVantageNewsArticle> Feed {get;set;} = new List<AlphaVantageNewsArticle>();

}

public class AlphaVantageNewsArticle
{
        [JsonPropertyName("title")]
        public string Title {get;set;} = string.Empty;
        [JsonPropertyName("summary")]
        public string Summary {get;set;} = string.Empty;
        [JsonPropertyName("source")]
        public string Source {get;set;} = string.Empty;
        [JsonPropertyName("url")]
        public string Url {get;set;} = string.Empty;
        [JsonPropertyName("time_published")]
        public string TimePublished {get;set;} = string.Empty;
        [JsonPropertyName("ticker_sentiment")]
        public List <AlphaVantageTickerSentiment> TickerSentiment  {get;set;} = new List<AlphaVantageTickerSentiment>();
}
