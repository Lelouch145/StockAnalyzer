using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Models;
using System.Net;
using System.Net.Mail;

namespace StockAnalyzer.Api.Services;

public class UpdateReport : IUpdateReport
{
    private readonly AppDbContext _dbContext;

    public UpdateReport(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }
    public  async Task<UpdateReportEntity?> GenerateReportAsync(WatchListService watchList, StockService service, Analyze analyze, CancellationToken cancellationToken)
    {
        var analyzeValues = await watchList.AnalyzeWatchList(service, analyze, cancellationToken);

        if(analyzeValues == null)
        {
            return null;
        }
        if(analyzeValues.Count == 0)
        {
            return null;
        }
        var totalAnalysis = analyzeValues.Count();
        var totalBullish = analyzeValues.Count(x => x.Signal == "Bullish");
        var totalNeutral = analyzeValues.Count(x => x.Signal == "Neutral");
        var totalBearish = analyzeValues.Count(x => x.Signal == "Bearish");
        var totalHighRisk = analyzeValues.Count(x => x.RiskLevel == "High");
        var highestTotalScore = analyzeValues.MaxBy(x => x.TotalScore)!
            .Ticker;
        var lowestTotalScore = analyzeValues.MinBy(x => x.TotalScore)!
            .Ticker;
        var summary = $"Generated report for {totalAnalysis} stocks:" + Environment.NewLine +
        $"Bullish {totalBullish}, Neutral {totalNeutral}" + Environment.NewLine +
        $"Bearish {totalBearish}, High risk {totalHighRisk}" + Environment.NewLine +
        $"Best performing: {highestTotalScore}, Worst performing {lowestTotalScore}";
        var json = JsonSerializer.Serialize(analyzeValues);
        
        UpdateReportEntity entity = new UpdateReportEntity()
        {
            ReportJson = json,
            GeneratedAtUtc = DateTime.UtcNow,
            Summary = summary,
            PeriodType = "Daily"

        };
        _dbContext.UpdateReport.Add(entity);
        await _dbContext.SaveChangesAsync();
        return entity;

    }
}