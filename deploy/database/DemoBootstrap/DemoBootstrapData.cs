using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;

namespace GameDistributionPlatform.Deployment.Demo;

internal static class DemoBootstrapData
{
    public const string AdminEmail = "demo-admin@example.test";

    public static async Task<bool> PrepareAsync(AppDbContext db, UserManager<ApplicationUser> users,
        RoleManager<IdentityRole<Guid>> roles, string? password)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Demo preparation requires a transaction.");

        var adminRole = SeedConstants.AppRoles.Admin;
        var existing = await users.FindByEmailAsync(AdminEmail);
        if (existing is not null && (!existing.IsActive || !await users.IsInRoleAsync(existing, adminRole)))
            throw new DemoPreparationException("The reserved Demo account is inactive or lacks the Admin role. Review it before continuing.");

        if (existing is null && await roles.RoleExistsAsync(adminRole) &&
            (await users.GetUsersInRoleAsync(adminRole)).Count > 0)
            throw new DemoPreparationException("An Admin already exists in the Demo database. Review the existing ownership before continuing.");
        if (existing is null && string.IsNullOrEmpty(password))
            throw new DemoPreparationException("A new password is required to create the Demo Admin.");

        await DatabaseSeeder.SeedRolesAsync(roles, NullLogger.Instance);
        await DatabaseSeeder.SeedCategoriesAsync(db, NullLogger.Instance);
        if (existing is not null)
            return false;

        var user = new ApplicationUser
        {
            UserName = AdminEmail,
            Email = AdminEmail,
            DisplayName = "Demo Admin",
            EmailConfirmed = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        var creation = await users.CreateAsync(user, password!);
        if (!creation.Succeeded)
        {
            var codes = string.Join(", ", creation.Errors.Select(error => error.Code));
            throw new DemoPreparationException($"Identity refused to create the Demo Admin ({codes}).");
        }

        if (!(await users.AddToRoleAsync(user, adminRole)).Succeeded)
            throw new DemoPreparationException("Identity refused to assign the Admin role.");

        return true;
    }
}
