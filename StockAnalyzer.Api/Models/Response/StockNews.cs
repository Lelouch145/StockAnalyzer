namespace StockAnalyzer.Api.Models.Response;

public class StockNews
{
    public string Ticker {get;set;} = string.Empty;
    public string Title {get;set;} = string.Empty;
    public string Summary {get;set;} = string.Empty;
    public string Source {get;set;} = string.Empty;
    public string Url {get;set;} = string.Empty;
    public DateTime? PublishedAtUtc {get;set;}
    public decimal RelevanceScore {get;set;}
    public decimal? SentimentScore {get;set;}
    public string SentimentLabel {get;set;} = string.Empty;
}