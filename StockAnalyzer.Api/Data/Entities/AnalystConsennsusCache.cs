namespace StockAnalyzer.Api.Data.Entities;
using System.ComponentModel.DataAnnotations;
public class AnalystConsensusCache
{
    [Key]
    public string Ticker { get; set; } = string.Empty;

    public decimal? TargetPrice { get; set; }
    public int? StrongBuy { get; set; }
    public int? Buy { get; set; }
    public int? Hold { get; set; }
    public int? Sell { get; set; }
    public int? StrongSell { get; set; }
    public int? TotalAnalysts { get; set; }

    public DateTime LastFetchedAtUtc { get; set; }
}