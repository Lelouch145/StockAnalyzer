namespace StockAnalyzer.Api.Services;

public class WeeklyReportService
{
    private readonly ILogger<WeeklyReportService> _logger;
    private readonly WatchListService _watchList;
    private readonly StockService _stockService;
    private readonly Analyze _analyze;
    private readonly UpdateReport _updateReport;
    private readonly EmailService _emailService;
    public WeeklyReportService(ILogger<WeeklyReportService> logger, WatchListService watchList, StockService stockService, Analyze analyze, UpdateReport updateReport, EmailService emailService)
    {
        _logger = logger;
        _watchList = watchList;
        _stockService = stockService;
        _analyze = analyze;
        _updateReport = updateReport;
        _emailService = emailService;
    }

    public async Task RunAsync (CancellationToken cancellationToken)
    {
        var report = await _updateReport.GenerateReportAsync(_watchList, _stockService, _analyze);
        if(report != null)
        {
            await _emailService.SendReportAsync(report);
        }
    }


}