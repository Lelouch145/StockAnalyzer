namespace StockAnalyzer.Api.Services;

public class WeeklyReportService
{
    private readonly WatchListService _watchList;
    private readonly StockService _stockService;
    private readonly StockAnalyseV2 _analyze;
    private readonly IUpdateReport _updateReport;
    private readonly IEmailService _emailService;
    public WeeklyReportService( WatchListService watchList, StockService stockService, StockAnalyseV2 analyze, IUpdateReport updateReport, IEmailService emailService)
    {

        _watchList = watchList;
        _stockService = stockService;
        _analyze = analyze;
        _updateReport = updateReport;
        _emailService = emailService;
    }

    public async Task RunAsync (CancellationToken cancellationToken)
    {
        var report = await _updateReport.GenerateReportAsync(_watchList, _stockService, _analyze, cancellationToken);
        if(report != null)
        {
            await _emailService.SendReportAsync(report);
        }
    }


}