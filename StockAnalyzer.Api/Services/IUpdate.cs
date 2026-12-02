using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Services;

public interface IUpdateReport
{
    Task <UpdateReportEntity?> GenerateReportAsync (WatchListService watchList, StockService stockService
    ,StockAnalyseV2 analyze, CancellationToken cancellationToken);
}