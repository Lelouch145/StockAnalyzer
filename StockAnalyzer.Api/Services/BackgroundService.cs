
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.OpenApi;
using SQLitePCL;


namespace StockAnalyzer.Api.Services;

public class AutomaticUpdateService : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<AutomaticUpdateService> _logger;
    public AutomaticUpdateService (IServiceScopeFactory serviceScopeFactory, ILogger<AutomaticUpdateService> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // 10 min is for testing 
            using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromMinutes(10));


            while(await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using  var scope = _serviceScopeFactory.CreateAsyncScope();
                    var watchListService = scope.ServiceProvider.GetRequiredService<WatchListService>();
                    var stockService = scope.ServiceProvider.GetRequiredService<StockService>();
                    var analyze = scope.ServiceProvider.GetRequiredService<Analyze>();
                    var updateReport = scope.ServiceProvider.GetRequiredService<UpdateReport>();
                    var emailService = scope.ServiceProvider.GetRequiredService<EmailService>();

                    var report = await updateReport.GenerateReportAsync(watchListService, stockService, analyze);
                    if(report != null)
                    {
                        await emailService.SendReportAsync(report);
                    }

                }
                catch(Exception ex)
                {
                    _logger.LogError(ex, "Failed to generate automatic update report. Retrying on next interval");
                }
                
                    
            }



            
        }
        catch (OperationCanceledException ) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("Automatic update service has stopped");
        }


    }
}