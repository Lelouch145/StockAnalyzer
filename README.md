## Azure Deployment

The project targets .NET 11 and can be deployed to Azure App Service with the following configuration:

The API runs with:

- Azure App Service
- Linux
- .NET 11
- F1 Free plan
- SQLite

Set the Azure App Service Linux runtime stack to .NET 11 as well; the project target alone does not change the hosted runtime.

The SQLite database is stored here in Azure:

```text
/home/stockanalyzer.db
```

### Environment variables

Secrets are not stored in the code or uploaded to GitHub.

The following environment variables are added in Azure App Service:

```text
AlphaVantage__ApiKey
Email__Sender
Email__Password
Email__Recipient
ConnectionStrings__DefaultConnection
```

The Azure connection string is:

```text
Data Source=/home/stockanalyzer.db
```

In .NET, double underscores work like a colon.

For example:

```text
Email__Sender
```

is read in the code as:

```text
Email:Sender
```

### Database migrations

The application automatically runs Entity Framework migrations when it starts.

This creates or updates the database in Azure without manually running:

```text
dotnet ef database update
```

### Automatic reports

The application has a background service that:

1. Gets all stocks from the watchlist.
2. Gets stock history from Alpha Vantage or the database cache.
3. Analyzes the stocks.
4. Creates and saves a report.
5. Sends the report by email using Gmail and MailKit.

The background service only runs while the application is running.

The Azure F1 plan is free and works for testing. The application may go to sleep when it is not being used, so it is not reliable for real weekly reports.
