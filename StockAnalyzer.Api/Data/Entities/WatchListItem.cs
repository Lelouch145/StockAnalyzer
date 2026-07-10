using Microsoft.AspNetCore.Mvc;

namespace StockAnalyzer.Api.Data.Entities;

public class WatchList
{
    public int Id {get;set;}
    public string Ticker {get;set;} = string.Empty;
    public DateTime CreatedAtUtc {get;set;} = DateTime.UtcNow;
}