using System.ComponentModel.DataAnnotations;

namespace StockAnalyzer.Api.Data.Entities;

public class StockNewsCache
{
    [Key]
    public int Id { get; set; }

    public string Ticker { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public DateTime TimePublishedUtc { get; set; }

    public decimal RelevanceScore { get; set; }
    public decimal? TickerSentimentScore { get; set; }
    public string TickerSentimentLabel { get; set; } = string.Empty;
}