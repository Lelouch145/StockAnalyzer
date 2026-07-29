using System.ComponentModel.DataAnnotations;

namespace StockAnalyzer.Api.Data.Entities;

public class StockNewsCacheDay
{
    [Key]
    public int Id { get; set; }

    public string Ticker { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public DateTime LastFetchedAtUtc { get; set; }
}