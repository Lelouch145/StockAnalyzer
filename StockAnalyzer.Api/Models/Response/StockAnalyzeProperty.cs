namespace StockAnalyzer.Api.Models.Response;

public class AnalyzeValue
{
    public string Ticker { get; set; } = "";
    public string Signal { get; set; } = "";
    public string Reason { get; set; } = "";
    public string RiskLevel { get; set; } = "";
    public DateOnly CreatedAt { get; set; }

    public int TotalScore {get;set;}
    public int TrendScore {get;set;}
    public int MomentumScore {get;set;}
    public int RiskScore {get;set;}
    public int VolumeScore {get;set;}
    public int RangePositionScore{get;set;}
}