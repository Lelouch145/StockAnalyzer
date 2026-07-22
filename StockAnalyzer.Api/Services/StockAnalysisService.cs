using System.Diagnostics.Eventing.Reader;
using System.Net;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.VisualBasic;
using StockAnalyzer.Api.Models.AlphaVantage;
using StockAnalyzer.Api.Models.Response;

namespace StockAnalyzer.Api.Services;


public class Analyze
{

    public decimal? AverageDailyRange30(List<StockHistory> list)
    {
        if(list.Count < 30)
        {
            return null;
        }
        var averageDailyRange = list.Take(30)
            .Select(x => (x.High - x.Low) /x.Close * 100)
            .Average();
        return averageDailyRange;
    }
    // Samling av metoden för att skriva ut analysen
    public AnalyzeValue? StockAnalyse(StockResult result, List<StockHistory> list)
    {
        AnalyzeValue analyze = new AnalyzeValue();
        List<string> reasons = new List<string>();
        analyze.Ticker = result.Ticker;
        analyze.CreatedAt = result.CreatedAt;
        if (list.Count == 0)
        {
            return null;
        }
        analyze.MomentumScore = CalculateOneDayScore(result);

        var ma30Score = CalculateMovingScore(result, list, 30, reasons);

        var ma50Score = CalculateMovingScore(result, list, 50, reasons);

        analyze.TrendScore = ma30Score + ma50Score;
        analyze.VolumeScore = CalculateVolumeScore(result, list, reasons);
        analyze.RiskScore = CalculateRiskScore(list, reasons);
        analyze.RangePositionScore = CalculateRangePositionScore(list, reasons, result);
        analyze.TotalScore = analyze.MomentumScore + analyze.TrendScore + analyze.VolumeScore + analyze.RiskScore 
        + analyze.RangePositionScore;

        analyze.Signal = DetermineSignal(analyze.TotalScore);
        analyze.RiskLevel = DetermineRiskLevel(list);
        AddSignalReason(analyze.Signal, reasons);

        analyze.Reason = string.Join(" | ", reasons);
        return analyze;


    }
    // Bestämmer signalen beroende på vilken poäng aktien får
    public string DetermineSignal(int score)
    {
        int bullishThreshold = 3;
        int bearishThreshold = -3;
        string signal;
        if (score >= bullishThreshold)
        {
            signal = "Bullish";
        }
        else if (score <= bearishThreshold)
        {
            signal = "Bearish";
        }
        else
        {
            signal = "Neutral";
        }
        return signal;
    }
    // Beroende på procentändringen från StockResult så skrivs risknivån
    public string DetermineRiskLevel(List<StockHistory> list)
    {
        string riskLevel;
        int highRiskThreshold = 5;
        int mediumRiskThreshold = 2;

        var averageDailyRange = AverageDailyRange30(list);

        if (averageDailyRange >= highRiskThreshold)
        {
            riskLevel = "High";
        }
        else if (averageDailyRange >= mediumRiskThreshold)
        {
            riskLevel = "Medium";
        }
        else
        {
            riskLevel = "Low";
        }
        return riskLevel;
    }
    // Lägger till förkklaring bredvid signalen
    public void AddSignalReason(string signal, List<string> reasons)
    {
        if (signal == "Bullish")
        {
            reasons.Add("Bullish → Multiple indicators show positive momentum.");
        }
        else if (signal == "Bearish")
        {
            reasons.Add("Bearish → Multiple indicators show negative momentum.");
        }
        else if (signal == "Neutral")
        {
            reasons.Add("Neutral → Mixed or weak signals.");
        }
        
    }
    
    public decimal? CalculateMovingAverage(List<StockHistory> list, int period)
    {
        if (list.Count < period)
        {
            return null;
        }
        var days = list.Take(period);
        var getClose = days.Select(t => t.Close);
        var average = getClose.Average();
        return average;


    }

    public decimal? CalculateMovingTrend(List<StockHistory> list, int period)
    {
        if (list.Count < period)
        {
            return null;
        }
        var latestClose = list[0].Close;
        var previousDay = list[period - 1].Close;
        if (previousDay == 0)
        {
            return null;
        }
        var procentChange = (latestClose - previousDay) / previousDay * 100;
        return procentChange;
    }
    private int CalculateMovingScore(StockResult result, List<StockHistory> list, int period, List<string> reasons)
    {
        int score = 0;
        decimal? movingAverage = CalculateMovingAverage(list, period);
        decimal? movingTrend = CalculateMovingTrend(list, period);
        var stronglyTrendThreshold = 10;
        var normalTrendThreshold = 5;
        if (movingAverage == null)
        {
            return 0;
        }
        if(movingTrend == null)
        {
            return 0;
        }
        if (result.Price > movingAverage)
        {
            score += 2;
            reasons.Add($"Price is above {period}-day trend");
        }
        else if (result.Price < movingAverage)
        {
            score -= 2;
            reasons.Add($"Price is below {period}-day trend");
        }
        if (movingTrend >= stronglyTrendThreshold)
        {
            score += 2;
            reasons.Add($"{period} days trend is strongly positive");
        }
        else if (movingTrend >= normalTrendThreshold && movingTrend < stronglyTrendThreshold)
        {
            score += 1;
            reasons.Add($"{period} days trend is positive");
        }
        else if (movingTrend <= -stronglyTrendThreshold)
        {
            score -= 2;
            reasons.Add($"{period} days trend is strongly negative");
        }
        else if (movingTrend <= -normalTrendThreshold && movingTrend > -stronglyTrendThreshold)
        {
            score -= 1;
            reasons.Add($"{period} days trend is negative");
        }

        return score;
    }
    public int CalculateOneDayScore(StockResult result)
    {
        int score = 0;
        int highScoreChangeThreshold = 2;
        int lowScoreChangeThreshold = 0;
        if (result.ChangePercent >= highScoreChangeThreshold)
        {
            score += 2;
        }
        else if (result.ChangePercent > lowScoreChangeThreshold && result.ChangePercent < highScoreChangeThreshold)
        {
            score += 1;
        }
        else if (result.ChangePercent <= -highScoreChangeThreshold)
        {
            score -= 2;
        }
        else if (result.ChangePercent < lowScoreChangeThreshold && result.ChangePercent > -highScoreChangeThreshold)
        {
            score -= 1;
        }
        if (result.Price > result.Open)
        {
            score += 1;
        }
        else if (result.Price < result.Open)
        {
            score -= 1;
        }
        decimal range = result.High - result.Low;
        decimal range25 = range * 0.25m;
        if (result.Price >= result.High - range25)
        {
            score += 1;
        }
        else if (result.Price <= result.Low + range25)
        {
            score -= 1;
        }
        if (result.Price > result.PreviousClose)
        {
            score += 1;
        }
        else if (result.Price < result.PreviousClose)
        {
            score -= 1;
        }
        return score;
    }

    public int CalculateVolumeScore(StockResult result, List<StockHistory> list, List<string> reasons)
    {
        // score, price and previousday close
        int score = 0;
        var price = result.Price;
        var close = result.PreviousClose;

        if(list.Count < 30)
        {
            return score;
        }
        
        // average calculation
        
        var volumeAverage = list.Take(30)
            .Select(x => x.Volume)
            .Average();
        
        if(volumeAverage == 0)
        {
            return score;
        }
        var oneDayVolume = result.Volume;
        var volumePercentChange = (oneDayVolume - volumeAverage) / volumeAverage * 100;
        
        var highVolumeThreshold = 50;
        var slightlyHighVolumeThreshold = 20;




        if(volumePercentChange >= highVolumeThreshold && price > close)
        {
            score += 2;
            reasons.Add("Volume is above 50% and price is over previous close");
        }

        else if(volumePercentChange >= highVolumeThreshold && price < close)
        {
            score -= 2;
            reasons.Add("Volume is above 50% and price is down previous close");
        }

        else if(volumePercentChange >= slightlyHighVolumeThreshold && 
        volumePercentChange < highVolumeThreshold && price > close)
        {
            score += 1;
            reasons.Add("Volume is slightly higher and price is over previous close");
        }

        else if(volumePercentChange >= slightlyHighVolumeThreshold && 
        volumePercentChange < highVolumeThreshold && price < close)
        {
            score -= 1;
            reasons.Add("Volume is slightly higher and price is below previous close");
        }
        else if(volumePercentChange <= -20)
        {
            reasons.Add("Low volume");
        }

        return score;
    }

    public int CalculateRiskScore(List<StockHistory> list, List<string> reasons)
    {
        int score = 0;
        if(list.Count < 30)
        {
            return score;
        }
        var averageDailyRange = AverageDailyRange30(list);
        
        if(averageDailyRange >= 5)
        {
            score -= 2;
            reasons.Add("High risk 30 days average");
        }
        else if(averageDailyRange >= 2)
        {
            score -= 1;
            reasons.Add("medium risk 30 days average");
        }
        else if (averageDailyRange < 2)
        {
            reasons.Add("low risk 30 days average");
        }
        return score;

    }

    public int CalculateRangePositionScore(List<StockHistory> list, List<string> reasons, StockResult result)
    {
        int score = 0;
        if(list.Count < 30)
        {
            return score;
        }
        var price = result.Price;
        var highestHigh = list.Take(30).Max(x => x.High);
        var lowestLow = list.Take(30).Min(x => x.Low);
        if(highestHigh == lowestLow)
        {
            return score;
        }
        var positionPercent = (price - lowestLow) / (highestHigh - lowestLow) * 100;

        if(positionPercent >= 80)
        {
            score += 1;
            reasons.Add("Current Price close to 30-day high");
        }
        else if(positionPercent <= 20)
        {
            score -= 1;
            reasons.Add("Current price is close to 30-day low");
        }
        return score;

    }
}