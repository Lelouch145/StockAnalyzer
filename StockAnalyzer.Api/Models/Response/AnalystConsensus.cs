namespace StockAnalyzer.Api.Models.Response;

public class AnalystConsensusResponse
{
    public string Ticker {get;set;} = string.Empty;
    public decimal? TargetPrice {get;set;}
    public int? StrongBuy {get;set;}
    public int? Buy {get;set;}
    public int? Hold {get;set;}
    public int? Sell {get;set;}
    public int? StrongSell {get;set;}
    public int? TotalAnalysts {get;set;}
    public StockApiError ErrorType {get;set;}
    public string Message {get;set;} = string.Empty;
}