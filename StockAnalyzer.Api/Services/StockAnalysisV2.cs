using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualBasic;
using Org.BouncyCastle.Utilities.IO;
using StockAnalyzer.Api.Models.Response;

namespace StockAnalyzer.Api.Services;

public class StockAnalyseV2
{


    public (int? TrendScore, StockAnalyzeError error) CalculateTrendScore( List<StockHistory> list, List<string> reasons)
    {
        var (sma20, errorSma20) =  CalculatePriceVsSmaScore(20, reasons, list);
        var (sma50, errorSma50) =  CalculatePriceVsSmaScore(50, reasons, list);
        var (smaRelationshipScore, errorSmaRelationship) = CalculateSmaRelationshipScore(reasons, list);
        if(errorSma20 != StockAnalyzeError.None)
        {
            return (null, errorSma20);
        }
        else if(errorSma50 != StockAnalyzeError.None)
        {
            return (null, errorSma50);
        }
        else if(errorSmaRelationship != StockAnalyzeError.None)
        {
            return (null, errorSmaRelationship);
        }


        int? score = sma20 + smaRelationshipScore + sma50;

        return (score, StockAnalyzeError.None);

    }

    public (decimal? Sma, StockAnalyzeError Error) CalculateSma(List<StockHistory> list, int period)
    {

        if(period == 0)
        {
            return (null, StockAnalyzeError.InvalidPeriod);
        }
        if(list.Count < period)
        {
            return (null, StockAnalyzeError.InsufficientHistory);
        }
        
        var periodDays = list.Take(period);
        var closePrice = periodDays.Select(t => t.Close);
        var average = closePrice.Average();
        return (average, StockAnalyzeError.None);
        
    }

    public (int? score, StockAnalyzeError Error) CalculatePriceVsSmaScore(int period, List<string> reasons, List<StockHistory> list)
    {
        int score = 0;
        var (average, error) = CalculateSma(list, period);

        if(error != StockAnalyzeError.None)
        {
            return (null, error);
        }
        var price = list[0].Close;
        if(price > average)
        {
            score += 1;
            reasons.Add($"Price is higher than Sma{period}");
        }
        else if(price < average)
        {
            score -= 1;
            reasons.Add($"Price is below Sma{period}");
        }

        return (score, StockAnalyzeError.None);
    }

    public (int? score, StockAnalyzeError error) CalculateSmaRelationshipScore(List<string> reasons, List<StockHistory> list)
    {
        int score = 0;
        var (Sma20, error) = CalculateSma(list, 20);
        var (Sma50, error2) = CalculateSma(list, 50);

        if(error != StockAnalyzeError.None)
        {
            return (null, error);
        }
        else if(error2 != StockAnalyzeError.None)
        {
            return (null, error2);
        }


        if(Sma20 > Sma50)
        {
            score += 2;
            reasons.Add("Sma20 is higher than Sma50");
        }
        else if(Sma20 < Sma50)
        {
            score -= 2;
            reasons.Add("Sma20 is below Sma50");
        }
        return (score, StockAnalyzeError.None);


    }

    public (decimal? PercentChange, StockAnalyzeError error) CalculatePercentageChange(List<StockHistory> list, int days)
    {
        if(days <= 0)
        {
            return (null, StockAnalyzeError.InvalidDays);
        }
        if(list.Count < days +1)
        {
            return (null, StockAnalyzeError.InsufficientHistory);
        }
        var latestClose = list[0].Close;

        var previousClose = list[days].Close;
        if(previousClose == 0)
        {
            return (null, StockAnalyzeError.PreviousCloseIsZero);
        }
        decimal? changePercent = (latestClose - previousClose) /previousClose * 100;
        return (changePercent, StockAnalyzeError.None);

    }

    public (int? MomentumScore, StockAnalyzeError error) CalculateMomentumScore(List<StockHistory> list, List<string> reasons)
    {
        int score = 0;

        var (percentChange5Days, error5Days) = CalculatePercentageChange(list, 5);
        var (percentChange20Days, error20Days) = CalculatePercentageChange(list, 20);

        if(error5Days != StockAnalyzeError.None)
        {
            return (null, error5Days);
        }
        else if(error20Days != StockAnalyzeError.None)
        {
            return (null, error20Days);
        }

        if(percentChange5Days >= 2m)
        {
            score += 1;
            reasons.Add($"5 days percent change is positive: Change {percentChange5Days:0.##}%");
        }
        else if(percentChange5Days <= -2m)
        {
            score -= 1;
            reasons.Add($"5 days percent change is negative: Change {percentChange5Days:0.##}%");
        }
        if(percentChange20Days >= 5m)
        {
            score += 2;
            reasons.Add($"20 days percent change is positive: Change {percentChange20Days:0.##}%");
        }
        else if(percentChange20Days <= -5m)
        {
            score -= 2;
            reasons.Add($"20 days percent change is negative: Change {percentChange20Days:0.##}%");
        }
        return (score, StockAnalyzeError.None);
    }

    public (decimal? AverageVolume, StockAnalyzeError error) CalculateAverageVolume(List<StockHistory> list, int period)
    {

        if(period == 0)
        {
            return (null, StockAnalyzeError.InvalidPeriod);
        }
        
        if(list.Count() < period + 1)
        {
            return (null, StockAnalyzeError.InvalidPeriod);
        }

        var volumePeriod = list.Skip(0).Take(period);
        var average = volumePeriod.Average(x => (decimal?)x.Volume);

        return (average, StockAnalyzeError.None);
        
    }

    public (int? VolumeScore, StockAnalyzeError error) CalculateVolumeScore(List<StockHistory> list, List<string> reasons)
    {
        int score = 0;
        var todaysVolume = list[0].Volume;
        var (averageVolume, error) = CalculateAverageVolume(list, 20);
        if(error != StockAnalyzeError.None)
        {
            return (null, error);
        }

        var volumeRatio = todaysVolume / averageVolume;
        
        var latestClose = list[0].Close;
        var previousClose = list[1].Close;

        if(volumeRatio >= 1.5m && latestClose > previousClose)
        {
            score += 2;
            reasons.Add($"Average Volume is higer at {volumeRatio:0.##}x and latest close price is higher than previous one");

        }
        else if(volumeRatio >= 1.5m && latestClose < previousClose)
        {
            score -= 2;
            reasons.Add($"Average is higher at {volumeRatio:0.##}x but latest close price is lower than previous one");
        }
        else if (volumeRatio >= 1.2m && latestClose > previousClose)
        {
            score += 1;
            reasons.Add($"Average Volume is slightly highet at {volumeRatio:0.##}x and latest close price is higher than previous one");
        }
        else if(volumeRatio >= 1.2m && latestClose < previousClose)
        {
            score -= 1;
            reasons.Add($"Average is slightly higher at {volumeRatio:0.##}x but latest close price is lower than previous one");
        }

        return (score, StockAnalyzeError.None);

        
    }

    public (decimal? DailyRange, StockAnalyzeError error) CalculateAverageDailyRange(List<StockHistory> list, int period)
    {
        if(period <= 0)
        {
            return (null, StockAnalyzeError.InvalidPeriod);
        }
        else if(list.Count < period)
        {
            return (null, StockAnalyzeError.InsufficientHistory);
        }


        var dailyRange = list.Take(period).Select(x => (x.High - x.Low) / x.Close * 100);
        
        var averageDailyrange = dailyRange.Average();

        return (averageDailyrange, StockAnalyzeError.None);
    }

    public (int? RiskScore, StockAnalyzeError error) CalculateRiskScore (List<StockHistory> list, List<string> reasons)
    {
        var score = 0;
        var (dailyRange, error) = CalculateAverageDailyRange(list, 30);

        if(error != StockAnalyzeError.None)
        {
            return (null, error);
        }
        if(dailyRange >= 5m)
        {
            score -= 2;
            reasons.Add($"High daily range at {dailyRange:0.##}%");
        }
        else if (dailyRange >= 2m)
        {
            score -= 1;
            reasons.Add($"Slightly high daily range at {dailyRange:0.##}%");
        }

        return (score, StockAnalyzeError.None);
    }

    public (decimal? RangePosition, StockAnalyzeError error) CalculateRangePosition (List<StockHistory> list, int period)
    {
        if(period <= 0)
        {
            return (null, StockAnalyzeError.InvalidPeriod);
        }
        if(list.Count() < period)
        {
            return (null, StockAnalyzeError.PeriodMustBeMoreThan30Days);
        }
        var latestClose = list[0].Close;
        var high = list.Take(period).MaxBy(x => x.High);
        if(high == null)
        {
            return (null, StockAnalyzeError.ValidationProblem);
        }
        var highestHigh = high.High;
        var low = list.Take(period).MinBy(x => x.Low);
        if(low == null)
        {
            return (null, StockAnalyzeError.ValidationProblem);
        }
        var lowestLow = low.Low;
        if(highestHigh == lowestLow)
        {
            return (null, StockAnalyzeError.ValidationProblem);
        }

        var position = (latestClose - lowestLow) / (highestHigh - lowestLow) * 100;

        return (position, StockAnalyzeError.None);
        

    }

    public (int? RangePositionScore, StockAnalyzeError error) CalculateRangePositionScore (List<StockHistory> list, List<string> reasons)
    {
        int score = 0;
        var (rangePosition, error) = CalculateRangePosition(list, 30);

        if(error != StockAnalyzeError.None)
        {
            return (null, error);
        }

        if(rangePosition >= 80)
        {
            score += 1;
            reasons.Add($"Price is above 30-days position {rangePosition:0.##}%");
        }
        else if(rangePosition <= 20)
        {
            score -= 1;
            reasons.Add($"Price is below 30-days position {rangePosition:0.##}% ");
        }

        return (score, StockAnalyzeError.None);
    }

    public ScoreCalculationResult TotalScoreCalculate (List<StockHistory> list, List<string> reasons)
    {
        int? totalScore = 0;
        var (trendScore, error) = CalculateTrendScore(list, reasons);
        if(error != StockAnalyzeError.None)
        {
            return new ScoreCalculationResult
            {
                ErrorType = error
            };
        }
        var (momentumScore, error2) = CalculateMomentumScore(list, reasons);
        if(error2 != StockAnalyzeError.None)
        {
            return new ScoreCalculationResult
            {
                ErrorType = error2
            };
        }
        var (volumeScore, error3) = CalculateVolumeScore(list, reasons);
        if(error3 != StockAnalyzeError.None)
        {
            return new ScoreCalculationResult
            {
                ErrorType = error3
            };
        }
        var (riskScore, error4) = CalculateRiskScore(list, reasons);
        if(error4 != StockAnalyzeError.None)
        {
            return new ScoreCalculationResult
            {
                ErrorType = error4
            };
        }
        var (rangePosition, error5) = CalculateRangePositionScore(list, reasons);
        if(error5 != StockAnalyzeError.None)
        {
            return new ScoreCalculationResult
            {
                ErrorType = error5
            };
        }
        totalScore = trendScore + momentumScore + volumeScore + riskScore + rangePosition;
        return new ScoreCalculationResult
        {
            TotalScore = totalScore,
            TrendScore = trendScore,
            MomentumScore = momentumScore,
            VolumeScore = volumeScore,
            RangePositionScore = rangePosition,
            RiskScore = riskScore
        };

    }

    private Dictionary<string, List<int>> scoreRules = new Dictionary<string, List<int>>
    {
        {"RangePosition", new List<int>
            {
                -1, 0, 1
            }
            
        },
        {"TrendScore", new List<int>
            {
                -4, 0, 4
            }  
        },
        {"VolumeScore", new List<int>
            {
                -2, 0, 2
            }
        },
        {"RiskScore", new List<int>
            {
                -2, 0
            }
        },
        {"MomentumScore5Days", new List<int>
            {
                -1, 0, 1
            }
        },
        {"MomentumScore20Days", new List<int>
            {
                -2, 0, 2
            }
        }

    };

    public (int? ConfidencePercent, StockAnalyzeError error) ConfidencePercentCalculate(int? totalScore ,List<string> reasons)
    {
        var maxPoints = scoreRules.Sum(x => x.Value.Max());
        var minPoints = scoreRules.Sum(x => x.Value.Min());
        decimal? ConfidencePercent = 0;
        

        if(totalScore > 0)
        {
            ConfidencePercent = (decimal)totalScore/maxPoints * 100;
            reasons.Add($"Confidence Percent is {ConfidencePercent:0##}%");

        }
        else if(totalScore < 0)
        {
            ConfidencePercent = (decimal)totalScore/minPoints * 100;
            reasons.Add($"Confidence Percent is {ConfidencePercent:0##}%");

        }
        else if(totalScore == 0)
        {
            ConfidencePercent = totalScore;
            reasons.Add($"Confidence Percent is {ConfidencePercent:0##}%");

        }

        return ((int)ConfidencePercent, StockAnalyzeError.None);
        
    }

    public AnalyzeValueV2 Analyze(List<StockHistory> list,  StockResult result)
    {
        List<string> reasons = new List<string>();
        if(list.Count == 0)
        {
            return new AnalyzeValueV2
            {
                ErrorType = StockAnalyzeError.InsufficientHistory
            };
        }
        var totalScore = TotalScoreCalculate(list, reasons);
        if(totalScore.ErrorType != StockAnalyzeError.None)
        {
            return new AnalyzeValueV2
            {
                ErrorType = totalScore.ErrorType
            };
        }
        var (ConfidencePercent, error) = ConfidencePercentCalculate(totalScore.TotalScore, reasons);
        AnalyzeValueV2 analyzeValue = new AnalyzeValueV2();
        if(error != StockAnalyzeError.None)
        {
            return new AnalyzeValueV2
            {
                ErrorType = error
            };
        }
        var (averageDailyRangePercent, error7) = CalculateAverageDailyRange(list, 30);
        if(error7 != StockAnalyzeError.None)
        {
            return new AnalyzeValueV2
            {
                ErrorType = error7
            };
        }

        

        var directionScore = totalScore.TrendScore + totalScore.MomentumScore
            + totalScore.VolumeScore + totalScore.RangePositionScore;
        if (directionScore is null)
        {
            return new AnalyzeValueV2 { ErrorType = StockAnalyzeError.ValidationProblem };
        }

        analyzeValue.Signal = directionScore.Value switch
        {
            >= 3 => "Bullish",
            <= -3 => "Bearish",
            _ => "Neutral"
        };
        analyzeValue.TrendScore = totalScore.TrendScore;
        analyzeValue.TotalScore = totalScore.TotalScore;
        analyzeValue.MomentumScore = totalScore.MomentumScore;
        analyzeValue.VolumeScore = totalScore.VolumeScore;
        analyzeValue.RangePositionScore = totalScore.RangePositionScore;
        analyzeValue.ConfidencePercent = ConfidencePercent;
        analyzeValue.AverageDailyRangePercent = averageDailyRangePercent;
        analyzeValue.RiskScore = totalScore.RiskScore;
        analyzeValue.AnalyzedAtUtc = DateTime.UtcNow;
        analyzeValue.Ticker = result.Ticker;
        analyzeValue.LastTradingDay = result.LatestTradingDay;
        analyzeValue.Reasons = reasons;

        return analyzeValue;


        



    }
}
