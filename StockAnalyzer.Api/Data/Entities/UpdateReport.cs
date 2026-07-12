namespace StockAnalyzer.Api.Data;
using System.Text.Json;

public class UpdateReportEntity
{
    public int Id {get;set;}

    public DateTime GeneratedAtUtc{get;set;}
    public string PeriodType{get;set;} = string.Empty;
    public string Summary {get;set;} = string.Empty;
    public string ReportJson {get;set;} = string.Empty;

}