namespace StockAnalyzer.Api.Data;
using StockAnalyzer.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options): base(options)
    {
       
    }

    public DbSet<StockHistoryEntity> StockHistories {get;set;}
    public DbSet<WatchList> Watchlist {get;set;}
    public DbSet<UpdateReportEntity> UpdateReport{get;set;}
    public DbSet<StockCacheMetadata> CacheMetadata{get;set;}
    public DbSet<AnalystConsensusCache> AnalystConsensusCaches {get;set;}
    public DbSet<StockNewsCache> StockNewsCaches {get;set;}
    public DbSet<StockNewsCacheDay> StockNewsCacheDays {get;set;}

}