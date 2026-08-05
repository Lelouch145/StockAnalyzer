using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Services;

public interface IEmailService
{
    Task SendReportAsync(UpdateReportEntity report);
}