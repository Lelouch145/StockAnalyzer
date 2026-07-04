

namespace StockAnalyzer.Api.Data.Entities;

public class StockHistoryEntity
{
    public int Id {get;set;}
    public string Ticker {get;set;} = string.Empty;
    public DateOnly Date {get;set;}
    public decimal Open {get;set;}
    public decimal High {get;set;}
    public decimal Low {get;set;}
    public decimal Close {get;set;}
    public long Volume {get;set;}
    public DateTime FetchedAtUtc{get;set;} = DateTime.UtcNow;
}