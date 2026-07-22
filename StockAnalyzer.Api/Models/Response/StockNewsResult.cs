namespace StockAnalyzer.Api.Models.Response;

public class StockNewsResult
{
    public List<StockNews> News {get;set;} = new List<StockNews>();
    public StockApiError ErrorType {get;set;}
    public string? Message {get;set;}
}