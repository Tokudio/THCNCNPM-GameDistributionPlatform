using System.Data.Common;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GameDistributionPlatform.WebApi.Hosting;

public sealed class OfflineAppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=tcp:127.0.0.1,1;Database=OfflineDesignTimeOnly;Integrated Security=True")
            .AddInterceptors(new RejectConnectionOpening())
            .Options;
        return new AppDbContext(options);
    }

    private sealed class RejectConnectionOpening : DbConnectionInterceptor
    {
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result) => throw OfflineOnly();

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            throw OfflineOnly();

        private static InvalidOperationException OfflineOnly() =>
            new("This design-time context only supports offline migration operations.");
    }
}
