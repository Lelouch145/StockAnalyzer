using Microsoft.AspNetCore.Http;
using StockAnalyzer.Api.Models.Response;

namespace StockAnalyzer.Api.Http;

internal static class StockApiErrorResults
{
    internal static IResult? From(StockApiError error, string? message)
    {
        return error switch
        {
            StockApiError.InvalidTicker
                or StockApiError.ValidationError
                or StockApiError.RateLimit => Results.BadRequest(message),

            StockApiError.NoData => Results.NotFound(message),

            StockApiError.ConfigurationError => Results.Problem(
                detail: message,
                statusCode: StatusCodes.Status500InternalServerError),

            StockApiError.ExternalApiError => Results.Problem(
                detail: message,
                statusCode: StatusCodes.Status502BadGateway),

            _ => null
        };
    }
}
