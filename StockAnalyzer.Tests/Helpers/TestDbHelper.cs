using StockAnalyzer.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Connections;

namespace StockAnalyzer.Tests;

public class TestDbHelper
{   
    // för att returnera två saker behöver jag skriva som en tuple
    public static (AppDbContext DbContext, SqliteConnection Connection) CreateDbContext()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var dbContext = new AppDbContext(options);
        dbContext.Database.EnsureCreated();

        return (dbContext, connection);
    }

}