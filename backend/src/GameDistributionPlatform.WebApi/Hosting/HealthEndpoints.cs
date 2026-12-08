using System.Data;
using System.Data.Common;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GameDistributionPlatform.WebApi.Hosting;

internal static class HealthEndpoints
{
    private const string ReadyTag = "ready";

    public static void AddHealthProbes(this IServiceCollection services, bool verifyOnly)
    {
        var checks = services.AddHealthChecks();
        if (verifyOnly)
        {
            checks.AddCheck("database", () => HealthCheckResult.Unhealthy("Database is disabled in Verify mode."),
                tags: [ReadyTag]);
        }
        else
        {
            checks.AddCheck<DatabaseReadinessCheck>("database", tags: [ReadyTag], timeout: TimeSpan.FromSeconds(3));
        }
    }

    public static void MapHealthProbes(this WebApplication app)
    {
        // Run after HTTPS and before JWT authentication, which can query Identity.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]))
            .AllowAnonymous()
            .ShortCircuit();

        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) })
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]))
            .AllowAnonymous()
            .ShortCircuit();
    }
}

internal sealed class DatabaseReadinessCheck(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        try
        {
            var connection = db.Database.GetDbConnection();
            var openForProbe = connection.State != ConnectionState.Open;
            try
            {
                if (openForProbe)
                    await connection.OpenAsync(cancellationToken);

                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT 1";
                command.CommandTimeout = 2;
                var value = await command.ExecuteScalarAsync(cancellationToken);
                return value is 1 or 1L
                    ? HealthCheckResult.Healthy()
                    : HealthCheckResult.Unhealthy("Database probe returned an unexpected result.");
            }
            finally
            {
                if (openForProbe && connection.State != ConnectionState.Closed)
                    await connection.CloseAsync();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Database probe was cancelled.");
        }
        catch (Exception error) when (error is DbException or InvalidOperationException or ArgumentException)
        {
            // HealthChecks logs the result. Keep provider exceptions out of that result.
            return HealthCheckResult.Unhealthy("Database probe failed.");
        }
    }
}
