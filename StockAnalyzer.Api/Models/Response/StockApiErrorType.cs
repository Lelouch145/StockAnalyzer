namespace StockAnalyzer.Api.Models.Response;
using System.Diagnostics.Tracing;

public enum StockApiError
{
    None,
    InvalidTicker,
    RateLimit,
    ExternalApiError,
    NoData,
    ConfigurationError,
    ValidationError

}