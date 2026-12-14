using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Data;

internal static class CheckoutAccountLock
{
    // Checkout, top-up, and reviews acquire this lock before reading or writing financial state.
    public static Task<bool> IsActiveAsync(AppDbContext db, Guid userId, CancellationToken token)
    {
        var users = db.Database.IsSqlServer()
            ? db.Users.FromSqlInterpolated($"SELECT * FROM [dbo].[AspNetUsers] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {userId}")
            : db.Users.Where(user => user.Id == userId);
        return users.AsNoTracking().AnyAsync(user => user.IsActive, token);
    }
}
