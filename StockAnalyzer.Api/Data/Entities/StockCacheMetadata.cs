using System.ComponentModel.DataAnnotations;

namespace StockAnalyzer.Api.Data;

public class StockCacheMetadata
{
    [Key]
    public string Ticker {get;set;} = string.Empty;
    public DateTime LastFetchedAtUtc {get;set;}
}