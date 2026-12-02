using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using StockAnalyzer.Api.Models.Response;
using StockAnalyzer.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using System.Threading.RateLimiting;
using Org.BouncyCastle.Ocsp;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpClient<StockService>();
builder.Services.AddSingleton<Analyze>();
builder.Services.AddScoped<WatchListService>();
builder.Services.AddScoped<IUpdateReport, UpdateReport>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<WeeklyReportService>();
builder.Services.AddScoped<StockAnalyseV2>();
builder.Services.AddHttpClient<StockNewsService>();
builder.Services.AddHttpClient<AnalystConsensusService>();
builder.Services.AddRateLimiter(configureOptions =>
{
    configureOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
   configureOptions.AddPolicy<string>("stockApiPolicy", httpContext =>
   {
        var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ =>  new FixedWindowRateLimiterOptions
        {
            PermitLimit = 3,
            Window = TimeSpan.FromSeconds(30),
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        });

   });
});
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlite( 
        builder.Configuration.GetConnectionString("DefaultConnection")
    );
});

var app = builder.Build();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

await using var scope = app.Services.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
await db.Database.MigrateAsync();




// Endpointen för att få enbart historiken 
app.MapGet("/stock/{ticker}", async (string ticker, StockService service, CancellationToken cancellationToken) =>
{
    // Skickar in ticker och väntar på svar
    var result = await service.GetStockHistoryAsync(ticker, cancellationToken);
    ticker = ticker.Trim().ToUpperInvariant();
    // Om result ger nån av följande fel så får de deras felmeddelande
    if(result.ErrorType == StockApiError.InvalidTicker)
    {
        return Results.BadRequest(result.Message);
    }
    if(result.ErrorType == StockApiError.ExternalApiError)
    {
        return Results.BadRequest(result.Message);
    }
    if(result.ErrorType == StockApiError.NoData)
    {
        return Results.NotFound(result.Message);
    }
    if(result.ErrorType == StockApiError.RateLimit)
    {
        return Results.BadRequest(result.Message);
    }
    if (result.History.Count < 2)
    {
        return Results.BadRequest("At least 2 days of history are required");
    }
    // Använder StockResult metoden för att Mappa och visa 
    var found = service.StockResult(result.History, ticker);
    return Results.Ok(found);

})
.RequireRateLimiting("stockApiPolicy");
// Får historiken och skickar till analysen
app.MapGet("/stock/{ticker}/analysis", async (Analyze analys, string ticker, StockService service, CancellationToken cancellationToken) =>
{

    var result = await service.GetStockHistoryAsync(ticker, cancellationToken);
    ticker = ticker.Trim().ToUpperInvariant();
    if(result.ErrorType == StockApiError.InvalidTicker)
    {
        return Results.BadRequest(result.Message);
    }
    if(result.ErrorType == StockApiError.ExternalApiError)
    {
        return Results.BadRequest(result.Message);
    }
    if(result.ErrorType == StockApiError.NoData)
    {
        return Results.NotFound(result.Message);
    }
    if(result.ErrorType == StockApiError.RateLimit)
    {
        return Results.BadRequest(result.Message);
    }
    if(result.History.Count < 30)
    {
        return Results.BadRequest("At least 30 days of history are required");
    }
    // StockResult mappar innehållet från GetStockHistoryAsync
    var found = service.StockResult(result.History, ticker);
    if (found == null)
    {
        return Results.BadRequest("Could not fetch stock data");
    }

    
    // skickar informationen till analysdelen
    var analysisResult = analys.StockAnalyse(found, result.History);
    
    if (analysisResult == null)
    {
        return Results.BadRequest("Could not analyze stock data");
    }
    // Skriver ut analysen om aktien
    return Results.Ok(analysisResult);
});
app.MapGet("/stock/{ticker}/history", async (string ticker, StockService service, CancellationToken cancellationToken) =>
{
    var found = await service.GetStockHistoryAsync(ticker, cancellationToken);
    ticker = ticker.Trim().ToUpperInvariant();
    if (found.ErrorType == StockApiError.NoData)
    {
        return Results.BadRequest();
    }
    return Results.Ok(found);
})
.RequireRateLimiting("stockApiPolicy");
app.MapPost("/watchlist/{ticker}", (string ticker, WatchListService service) =>
{
    var result = service.AddTicker(ticker);

    if(ticker == null)
    {
        return Results.BadRequest();
    }
    if(result == null)
    {
        return Results.BadRequest();
    }
    return Results.Ok(result);
});
app.MapGet("/watchlist/{ticker}", (string ticker, WatchListService service) =>
{
   var found = service.GetTicker(ticker);
   if(ticker == null)
    {
        return Results.BadRequest();
    }
    if(found == null)
    {
        return Results.BadRequest();
    }
    return Results.Ok(found);
});
app.MapDelete("/watchlist/{ticker}", (string ticker, WatchListService service) =>
{
   var found = service.RemoveTicker(ticker);
   if(found == false)
    {
        return Results.BadRequest();
    } 
    return Results.Ok();
});
app.MapGet("/watchlist/analysis", async (WatchListService watchList, StockService service, StockAnalyseV2 analyze, CancellationToken cancellationToken) =>
{
    var found = await watchList.AnalyzeWatchList(service, analyze, cancellationToken);
    if(found == null)
    {
        return Results.BadRequest();
    }
    return Results.Ok(found);
});
app.MapPost("/reports/weekly/run", async (WeeklyReportService reportService, CancellationToken cancellationToken, HttpRequest httpRequest, IConfiguration config) =>
{
    var auth = config["WeeklyReportApiKey"];
    if(string.IsNullOrWhiteSpace(auth))
    {
        return Results.Problem();
    }

    var headerExist = httpRequest.Headers.TryGetValue("X-Weekly-Report-Key", out var providedKey);
    if(!headerExist)
    {
        return Results.Unauthorized();
    }

    if(providedKey != auth)
    {
        return Results.Unauthorized();
    }
    await reportService.RunAsync(cancellationToken);
    return Results.Ok();



});
app.MapGet("/stock/{ticker}/news", async (string ticker, DateOnly? fromDate, DateOnly? toDate, StockNewsService service, CancellationToken cancellationToken) =>
{
    var result =  await service.GetNewsAsync(ticker, fromDate, toDate, cancellationToken);

    if(result.ErrorType == StockApiError.InvalidTicker)
    {
        return Results.BadRequest(result.Message);
    }
    else if(result.ErrorType == StockApiError.ValidationError)
    {
        return Results.BadRequest(result.Message);
    }
    else if(result.ErrorType == StockApiError.ConfigurationError)
    {
        return Results.Problem(detail: result.Message, statusCode: StatusCodes.Status500InternalServerError);
    }
    else if(result.ErrorType == StockApiError.ExternalApiError)
    {
        return Results.Problem(detail: result.Message, statusCode: StatusCodes.Status502BadGateway);
    }
    else if(result.ErrorType == StockApiError.RateLimit)
    {
        return Results.BadRequest(result.Message);
    }
    else if(result.ErrorType == StockApiError.NoData)
    {
        return Results.NotFound(result.Message);
    }

    return Results.Ok(result);

})
.RequireRateLimiting("stockApiPolicy");

app.MapGet("/stock/{ticker}/analystConsensus", async (string ticker, CancellationToken cancellationToken, AnalystConsensusService service) =>
{
   var result = await service.GetAnalystConsensusAsync(ticker, cancellationToken); 

    if(result.ErrorType == StockApiError.ConfigurationError)
    {
        return Results.Problem(detail: result.Message, statusCode: StatusCodes.Status500InternalServerError);
    }
    else if(result.ErrorType == StockApiError.ExternalApiError)
    {
        return Results.Problem(detail: result.Message, statusCode: StatusCodes.Status502BadGateway);
    }
    else if(result.ErrorType == StockApiError.InvalidTicker)
    {
        return Results.BadRequest(result.Message);
    }
    else if(result.ErrorType == StockApiError.NoData)
    {
        return Results.NotFound(result.Message);
    }
    else if(result.ErrorType == StockApiError.RateLimit)
    {
        return Results.BadRequest(result.Message);
    }


   return Results.Ok(result);
})
.RequireRateLimiting("stockApiPolicy");

app.MapGet("/stock/{ticker}/analysV2", async (StockService service, string ticker, CancellationToken cancellationToken, StockAnalyseV2 analys ) =>
{
    ticker = ticker.Trim().ToUpperInvariant();
    var result = await service.GetStockHistoryAsync(ticker, cancellationToken);
        if(result.ErrorType == StockApiError.InvalidTicker)
    {
        return Results.BadRequest(result.Message);
    }
    if(result.ErrorType == StockApiError.ExternalApiError)
    {
        return Results.BadRequest(result.Message);
    }
    if(result.ErrorType == StockApiError.NoData)
    {
        return Results.NotFound(result.Message);
    }
    if(result.ErrorType == StockApiError.RateLimit)
    {
        return Results.BadRequest(result.Message);
    }
    if(result.History.Count < 30)
    {
        return Results.BadRequest("At least 30 days of history are required");
    }
    var found = service.StockResult(result.History, ticker);
    if(found == null)
    {
        return Results.BadRequest("Could not fetch stock data");
    }
    var analysisResult = analys.Analyze(result.History, found);
    if(analysisResult.ErrorType != StockAnalyzeError.None)
    {
        return Results.BadRequest(analysisResult.ErrorType);
    }
    return Results.Ok(analysisResult);
})
.RequireRateLimiting("stockApiPolicy");

app.Run();
public partial class Program { }
