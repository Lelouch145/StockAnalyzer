using Microsoft.Extensions.Configuration;
using Moq;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Services;
using StockAnalyzer.Tests;

public class WeeklyReportServiceTests
{
    [Fact]
    public async Task RunAsync_WhenReportExists_SendsEmailOnce()
    {
        var updateReportMock = new Mock<IUpdateReport>();
        var emailServiceMock = new Mock<IEmailService>();

        var fakeReport = new UpdateReportEntity
        {
            Summary = "Test report"
        };
        
        updateReportMock.Setup(x => x.GenerateReportAsync(It.IsAny<WatchListService>(), It.IsAny<StockService>()
        , It.IsAny<StockAnalyseV2>(), It.IsAny<CancellationToken>())).ReturnsAsync(fakeReport);

        emailServiceMock.Setup(x => x.SendReportAsync(fakeReport)).Returns(Task.CompletedTask);
        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        var config = new ConfigurationBuilder().Build();
        var httpClient = new HttpClient();
        var watchList = new WatchListService(dbContext);
        var stockService = new StockService(httpClient,config,dbContext);
        var analyze = new StockAnalyseV2();

        var service = new WeeklyReportService(watchList, stockService, analyze, updateReportMock.Object, emailServiceMock.Object);
        await service.RunAsync(CancellationToken.None);
        
        emailServiceMock.Verify(x => x.SendReportAsync(fakeReport), Times.Once());
        emailServiceMock.Verify(x => x.SendReportAsync(It.IsAny<UpdateReportEntity>()), Times.Once());
    }

    [Fact]
    public async Task RunAsync_WhenReportIsNull_DoesNotSendEmail()
    {
        var updateReportMock = new Mock<IUpdateReport>();
        var emailServiceMock = new Mock<IEmailService>();

        updateReportMock.Setup(x => x.GenerateReportAsync(It.IsAny<WatchListService>(), It.IsAny<StockService>()
        , It.IsAny<StockAnalyseV2>(), It.IsAny<CancellationToken>())).ReturnsAsync((UpdateReportEntity?)null);

        var (dbContext, connection) = TestDbHelper.CreateDbContext();
        var config = new ConfigurationBuilder().Build();
        var httpClient = new HttpClient();
        var watchList = new WatchListService(dbContext);
        var stockService = new StockService(httpClient,config,dbContext);
        var analyze = new StockAnalyseV2();

        var service = new WeeklyReportService(watchList, stockService, analyze, updateReportMock.Object, emailServiceMock.Object);
        await service.RunAsync(CancellationToken.None);
        
        emailServiceMock.Verify(x => x.SendReportAsync(It.IsAny<UpdateReportEntity>()), Times.Never());
    }

}