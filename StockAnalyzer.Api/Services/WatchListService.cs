using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.Response;

namespace StockAnalyzer.Api.Services;

public class WatchListService
{
    private readonly AppDbContext _dbContext;
    
    public WatchListService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public WatchList? AddTicker(string ticker)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return null;
        }
        ticker = ticker.Trim().ToUpperInvariant();
        var foundTicker = _dbContext.Watchlist
            .Any(x => x.Ticker == ticker);
        if (foundTicker)
        {
            return null;
        }
        
        WatchList watchList = new WatchList()
        {
            Ticker = ticker,
            CreatedAtUtc = DateTime.UtcNow

        };
        _dbContext.Watchlist.Add(watchList);
        _dbContext.SaveChanges();

        return watchList;

        
        
    }

    public WatchList? GetTicker(string ticker)
    {
        ticker = ticker.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(ticker))
        {
            return null;
        }

        var foundTicker = _dbContext.Watchlist
            .FirstOrDefault(x => x.Ticker == ticker);
        
        return foundTicker;

    }

    public bool RemoveTicker(string ticker)
    {
        ticker = ticker.TrimEnd().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(ticker))
        {
            return false;
        }

        var foundTicker = _dbContext.Watchlist
            .FirstOrDefault(x => x.Ticker == ticker);
        if(foundTicker == null)
        {
            return false;
        }
        if(ticker == foundTicker.Ticker)
        {
            _dbContext.Watchlist.Remove(foundTicker);
            _dbContext.SaveChanges();
            return true;
        }
        else
        {
            return false;
        }

    }

    public async  Task<List<AnalyzeValue>> AnalyzeWatchList(StockService service, Analyze analyze, CancellationToken cancellationToken)
    {
        var foundTicker = _dbContext.Watchlist.Select(x => x.Ticker).ToList();
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        List<AnalyzeValue> analyzeValues = new List<AnalyzeValue>();
        foreach(var data in foundTicker)
        {
            var historyResult = await service.GetStockHistoryAsync(data, cancellationToken);
            if(historyResult.ErrorType == StockApiError.None)
            {
                if(historyResult.History.Count < 2)
                {
                    return [];
                }
                var latestDay = historyResult.History[0];
                var previousDay = historyResult.History[1];
                var changePercent = (latestDay.Close - previousDay.Close) / previousDay.Close * 100;
                StockResult stockResult = new StockResult()
                {
                    Ticker = data,
                    Price = latestDay.Close,
                    Open = latestDay.Open,
                    High = latestDay.High,
                    Low = latestDay.Low,
                    PreviousClose = previousDay.Close,
                    ChangePercent = changePercent,
                    Volume = latestDay.Volume,
                    CreatedAt = today
                };
                
                var dataFeed = analyze.StockAnalyse(stockResult, historyResult.History);
                if(dataFeed != null)
                {
                    analyzeValues.Add(dataFeed);
                }
            }
        }
        return analyzeValues;
    }
}