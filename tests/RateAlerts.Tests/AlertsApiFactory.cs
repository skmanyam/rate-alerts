using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using RateAlerts.Api.Data;

namespace RateAlerts.Tests;

/// <summary>
/// Runs the API against the <c>rate_alerts_test</c> database. Server and credentials come from
/// <c>ConnectionStrings__RateAlerts</c> when set, but the database name is always replaced:
/// these tests delete every alert, so they must never run against a development database.
/// </summary>
public sealed class AlertsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestDatabase = "rate_alerts_test";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var configured = Environment.GetEnvironmentVariable("ConnectionStrings__RateAlerts");
        var connectionString = new NpgsqlConnectionStringBuilder(
            string.IsNullOrWhiteSpace(configured) ? "Host=localhost;Port=5432" : configured)
        {
            Database = TestDatabase,
        };

        builder.UseSetting("ConnectionStrings:RateAlerts", connectionString.ConnectionString);
    }

    public async Task InitializeAsync() => await WithDbAsync(async db =>
    {
        // Checks what the app actually resolved, in case configuration precedence ever changes.
        Assert.Equal(TestDatabase, db.Database.GetDbConnection().Database);
        await db.Database.MigrateAsync();
        return true;
    });

    public Task ClearAlertsAsync() => WithDbAsync(db => db.Alerts.ExecuteDeleteAsync());

    public async Task<T> WithDbAsync<T>(Func<AlertsDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<AlertsDbContext>());
    }

    async Task IAsyncLifetime.DisposeAsync() => await base.DisposeAsync();
}
