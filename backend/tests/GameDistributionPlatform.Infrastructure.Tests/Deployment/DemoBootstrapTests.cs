using GameDistributionPlatform.Deployment.Demo;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Identity;
using GameDistributionPlatform.Infrastructure.Tests.AuthService.Fixtures;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameDistributionPlatform.Infrastructure.Tests.Deployment;

public sealed class DemoBootstrapTests
{
    private static string NewPassword() => $"Aa1!{Guid.NewGuid():N}";

    [Fact]
    public async Task CreatesAdminThroughIdentityAndLeavesExistingPasswordIntactOnRerun()
    {
        using var fixture = new SqliteAuthTestDb();
        await using var db = fixture.CreateContext();
        using var identity = new RealIdentityTestHelper(db);
        var users = identity.UserManager;
        var password = NewPassword();
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            Assert.True(await DemoBootstrapData.PrepareAsync(db, users, identity.RoleManager, password));
            await transaction.CommitAsync();
        }

        var admin = await users.FindByEmailAsync(DemoBootstrapData.AdminEmail);
        Assert.NotNull(admin);
        var hash = admin.PasswordHash;
        Assert.NotNull(hash);
        Assert.NotEqual(password, hash);
        Assert.True(await users.CheckPasswordAsync(admin, password));
        Assert.True(await users.IsInRoleAsync(admin, SeedConstants.AppRoles.Admin));

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            Assert.False(await DemoBootstrapData.PrepareAsync(db, users, identity.RoleManager, NewPassword()));
            await transaction.CommitAsync();
        }

        db.ChangeTracker.Clear();
        Assert.Equal(hash, (await users.FindByEmailAsync(DemoBootstrapData.AdminEmail))!.PasswordHash);
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Equal(2, await db.Roles.CountAsync());
        Assert.Equal(SeedConstants.DefaultCategories.Count, await db.Categories.CountAsync());
    }

    [Fact]
    public async Task RefusesToPromoteExistingReservedAccount()
    {
        using var fixture = new SqliteAuthTestDb();
        await using var db = fixture.CreateContext();
        using var identity = new RealIdentityTestHelper(db);
        var email = DemoBootstrapData.AdminEmail;
        var user = new ApplicationUser { UserName = email, Email = email, DisplayName = "Demo User", IsActive = true };
        var password = NewPassword();
        Assert.True((await identity.UserManager.CreateAsync(user, password)).Succeeded);

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await Assert.ThrowsAsync<DemoPreparationException>(() =>
                DemoBootstrapData.PrepareAsync(db, identity.UserManager, identity.RoleManager, password));
        }

        Assert.Empty(await identity.UserManager.GetRolesAsync(user));
        Assert.False(await db.Categories.AnyAsync());
        Assert.False(await db.Roles.AnyAsync());
    }

    [Fact]
    public async Task RollsBackRolesAndCategoriesWhenIdentityRejectsPassword()
    {
        using var fixture = new SqliteAuthTestDb();
        await using var db = fixture.CreateContext();
        using var identity = new RealIdentityTestHelper(db);

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await Assert.ThrowsAsync<DemoPreparationException>(() =>
                DemoBootstrapData.PrepareAsync(db, identity.UserManager, identity.RoleManager, "x"));
        }

        await using var read = fixture.CreateContext();
        Assert.False(await read.Users.AnyAsync());
        Assert.False(await read.Roles.AnyAsync());
        Assert.False(await read.Categories.AnyAsync());
    }

    [Theory]
    [InlineData("lpc:LAPTOP-UI1V2NBG", "GameDistributionPlatformDb", true, true)]
    [InlineData("lpc:LAPTOP-UI1V2NBG", "GameDistributionPlatform_Test", true, true)]
    [InlineData("lpc:LAPTOP-UI1V2NBG", "GameDistributionPlatform_Demo_RestoreCheck", true, true)]
    [InlineData("tcp:sql.example.test", "GameDistributionPlatform_Demo", true, true)]
    [InlineData("lpc:LAPTOP-UI1V2NBG", "GameDistributionPlatform_Demo", false, true)]
    [InlineData("lpc:LAPTOP-UI1V2NBG", "GameDistributionPlatform_Demo", true, false)]
    public void RejectsWrongTargetOrConnectionPolicyBeforeSqlConnection(string server, string catalog, bool windows, bool encrypted)
    {
        var input = $"Server={server};Initial Catalog={catalog};Integrated Security={windows};Encrypt={encrypted}";
        Assert.Throws<DemoPreparationException>(() => DemoConnection.Validate(input));
    }

    [Fact]
    public void AcceptsExplicitEncryptedLocalDemoConnection()
    {
        var configured = DemoConnection.Validate(
            "Server=lpc:LAPTOP-UI1V2NBG;Initial Catalog=GameDistributionPlatform_Demo;Integrated Security=True;Encrypt=True");
        var connection = new SqlConnectionStringBuilder(configured);
        Assert.Equal(DemoConnection.Database, connection.InitialCatalog);
        Assert.Equal(DemoConnection.Server, connection.DataSource);
        Assert.True(connection.IntegratedSecurity);
        Assert.False(connection.TrustServerCertificate);
        Assert.Equal(SqlConnectionEncryptOption.Mandatory, connection.Encrypt);
    }
}
