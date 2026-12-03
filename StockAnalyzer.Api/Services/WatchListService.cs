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
        if (string.IsNullOrEmpty(ticker))
        {
            return null;
        }

        ticker = ticker.Trim().ToUpperInvariant();

        var foundTicker = _dbContext.Watchlist
            .FirstOrDefault(x => x.Ticker == ticker);
        
        return foundTicker;

    }

    public bool RemoveTicker(string ticker)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return false;
        }
        ticker = ticker.TrimEnd().ToUpperInvariant();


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

    public async  Task<List<AnalyzeValueV2>> AnalyzeWatchList(StockService service, StockAnalyseV2 analyze, CancellationToken cancellationToken)
    {
        var tickers = await _dbContext.Watchlist.Select(x => x.Ticker).ToListAsync(cancellationToken);
        var analyzeValues = new List<AnalyzeValueV2>();
        foreach (var ticker in tickers)
        {
            var historyResult = await service.GetStockHistoryAsync(ticker, cancellationToken);
            if (historyResult.ErrorType != StockApiError.None ||
                historyResult.History.Count < 2 ||
                historyResult.History[1].Close == 0m)
            {
                continue;
            }

            var stock = service.StockResult(historyResult.History, ticker);
            var analysis = analyze.Analyze(historyResult.History, stock);
            if (analysis.ErrorType == StockAnalyzeError.None)
            {
                analyzeValues.Add(analysis);
            }
        }
        return analyzeValues;
    }
}
