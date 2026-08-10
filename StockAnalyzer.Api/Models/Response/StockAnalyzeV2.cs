namespace StockAnalyzer.Api.Models.Response;

public class AnalyzeValueV2
{
    public string Ticker { get; set; } = "";
    public DateOnly LastTradingDay {get;set;}
    public string Signal { get; set; } = "";
    public int? TotalScore {get;set;} //
    public int? TrendScore {get;set;} //
    public int? MomentumScore {get;set;} //
    public int? VolumeScore {get;set;} //
    public int? RangePositionScore{get;set;} //
    public List<string> Reasons { get; set; } = [];
    public int? ConfidencePercent {get;set;} //
    public decimal? AverageDailyRangePercent {get;set;} //
    public DateTime AnalyzedAtUtc { get; set; } = DateTime.UtcNow;
    public int? RiskScore {get;set;} //
    public StockAnalyzeError ErrorType {get;set;} = StockAnalyzeError.None;
}