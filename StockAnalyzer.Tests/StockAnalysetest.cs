using StockAnalyzer.Api.Models.Response;
using StockAnalyzer.Api.Services;

namespace StockAnalyzer.Tests;


public class StockAnalyzeTest
{
    [Fact]
    public void stockAnalyse_ReturnsCombinedAnalysis()
    {
        StockResult result = new StockResult()
        {
          Price = 129,
          Open = 128,
          High = 135,
          Low = 127,
          PreviousClose = 123,
          ChangePercent = 4.88m,
          Volume = 20200,
          Ticker = "Test",
          CreatedAt = new DateOnly(2026,6,27)
        };

        var list = Enumerable.Range(1,50)
            .Select(x => new StockHistory
            {
               High = 170,
               Low = 130,
               Close = 150,
               Volume = 30300,
               Date = new DateOnly(2026,6,27)
            })
            .ToList();
        Analyze analyze = new Analyze();
        var stockAnalyse = analyze.StockAnalyse(result, list);
        Assert.NotNull(stockAnalyse);
        Assert.Equal("Test", stockAnalyse.Ticker);
        Assert.Equal(new DateOnly(2026,6,27), stockAnalyse.CreatedAt);

        var expectedTotal = stockAnalyse.MomentumScore
            +stockAnalyse.TrendScore
            +stockAnalyse.VolumeScore
            +stockAnalyse.RiskScore
            +stockAnalyse.RangePositionScore;
        Assert.Equal(expectedTotal, stockAnalyse.TotalScore);
        Assert.NotEmpty(stockAnalyse.Signal);
        Assert.NotEmpty(stockAnalyse.RiskLevel);
        Assert.NotEmpty(stockAnalyse.Reason);
        var expectedSignal = analyze.DetermineSignal(stockAnalyse.TotalScore);
        Assert.Equal(expectedSignal, stockAnalyse.Signal);

    }
}
