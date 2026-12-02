using StockAnalyzer.Api.Models.Response;
using StockAnalyzer.Api.Services;

namespace StockAnalyzer.Tests;

public class StockAnalysisV2SignalTests
{
    [Theory]
    [InlineData(-1, 0.3, -3, "Bearish")]
    [InlineData(-1, 1, -2, "Neutral")]
    [InlineData(0, 1, 0, "Neutral")]
    [InlineData(1, 1, 2, "Neutral")]
    [InlineData(1, 0.3, 3, "Bullish")]
    public void Analyze_ClassifiesDirectionAtThresholds(int direction, decimal halfRange,
        int expectedDirectionScore, string expectedSignal)
    {
        // Alternating closes give the 20- and 50-day averages the same value.
        // A narrower daily range adds a range-position point at either extreme.
        var history = Enumerable.Range(0, 50).Select(i => new StockHistory
        {
            Close = 100m + direction * (i % 2 == 0 ? 0.25m : -0.25m),
            High = 100m + halfRange,
            Low = 100m - halfRange,
            Volume = 1000
        }).ToList();

        var result = new StockAnalyseV2().Analyze(history, new StockResult());

        Assert.Equal(StockAnalyzeError.None, result.ErrorType);
        Assert.Equal(expectedDirectionScore, result.TotalScore - result.RiskScore);
        Assert.Equal(expectedSignal, result.Signal);
    }

    [Theory]
    [InlineData(0.5, 0, 4)]
    [InlineData(3, -2, 2)]
    public void Analyze_KeepsBullishDirectionAsDailyRangeIncreases(decimal halfRange,
        int expectedRiskScore, int expectedTotalScore)
    {
        var history = Enumerable.Range(0, 50).Select(i =>
        {
            var close = 100m - i * 0.001m;
            return new StockHistory
            {
                Close = close,
                High = close + halfRange,
                Low = close - halfRange,
                Volume = 1000
            };
        }).ToList();

        var result = new StockAnalyseV2().Analyze(history, new StockResult());

        Assert.Equal(StockAnalyzeError.None, result.ErrorType);
        Assert.Equal("Bullish", result.Signal);
        Assert.Equal(expectedRiskScore, result.RiskScore);
        Assert.Equal(expectedTotalScore, result.TotalScore);
    }
}
