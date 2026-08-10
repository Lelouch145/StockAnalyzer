namespace StockAnalyzer.Api.Models.Response;

public enum StockAnalyzeError
{
    None,
    InvalidPeriod,
    InsufficientHistory,
    SmaNotFound,
    InvalidDays,
    PreviousCloseIsZero,
    PeriodMustBeMoreThan30Days,
    ValidationProblem,



}