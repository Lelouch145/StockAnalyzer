namespace StockAnalyzer.Api.Models.Response;

public class ScoreCalculationResult
{
    public int? TotalScore { get; set; }
    public int? TrendScore { get; set; }
    public int? MomentumScore { get; set; }
    public int? VolumeScore { get; set; }
    public int? RangePositionScore { get; set; }
    public int? RiskScore { get; set; }

    public StockAnalyzeError ErrorType { get; set; } = StockAnalyzeError.None;
}