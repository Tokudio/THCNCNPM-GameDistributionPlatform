using System.Text;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace GameDistributionPlatform.Deployment.Demo;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args is [] or ["--plan"])
        {
            Console.WriteLine($"DRY RUN. Target: {DemoConnection.Server}/{DemoConnection.Database}. " +
                $"Prepare default roles and categories and create {DemoBootstrapData.AdminEmail} through Identity.");
            return 0;
        }

        if (args is not ["--apply", DemoConnection.Database] || Console.IsInputRedirected ||
            !IsLocalEnvironment("DOTNET_ENVIRONMENT") || !IsLocalEnvironment("ASPNETCORE_ENVIRONMENT"))
        {
            Console.Error.WriteLine("Use an interactive local terminal and confirm the exact Demo target with --apply.");
            return 1;
        }

        try
        {
            var connectionString = DemoConnection.Validate(Environment.GetEnvironmentVariable("ConnectionStrings__LocalDemo"));
            Console.Write($"Type {DemoConnection.Database} to confirm the approved write: ");
            if (Console.ReadLine() != DemoConnection.Database)
                return 1;

            var services = new ServiceCollection().AddLogging();
            services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
            services.AddIdentityCore<ApplicationUser>(options => options.User.RequireUniqueEmail = true)
                .AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>();
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            var verifier = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "verify-demo-schema.sql"));

            await db.Database.OpenConnectionAsync();
            await db.Database.ExecuteSqlRawAsync(verifier);
            string? password = null;
            if (await users.FindByEmailAsync(DemoBootstrapData.AdminEmail) is null)
            {
                password = ReadPassword($"New password for {DemoBootstrapData.AdminEmail} (hidden): ");
                if (password != ReadPassword("Confirm new password (hidden): "))
                    throw new DemoPreparationException("Passwords do not match.");
            }

            await using var transaction = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlRawAsync("""
                SET XACT_ABORT ON;
                SET LOCK_TIMEOUT 5000;
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock
                    @Resource = N'GameDistributionPlatform.Demo.Preparation', @LockMode = N'Exclusive',
                    @LockOwner = N'Transaction', @LockTimeout = 5000;
                IF @result < 0
                    THROW 50157, N'Could not acquire the Demo preparation lock.', 1;
                """);
            await db.Database.ExecuteSqlRawAsync(verifier);
            var created = await DemoBootstrapData.PrepareAsync(db, users, roles, password);
            await transaction.CommitAsync();

            Console.WriteLine(created ? "Demo Admin created. Roles and categories verified." :
                "Demo Admin already exists. Roles and categories verified.");
            return 0;
        }
        catch (DemoPreparationException error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
        catch (Exception)
        {
            Console.Error.WriteLine("Demo bootstrap failed. Check the local SQL connection, schema verification and permissions.");
            return 1;
        }
    }

    private static bool IsLocalEnvironment(string name) =>
        Environment.GetEnvironmentVariable(name) is null or "" ||
        string.Equals(Environment.GetEnvironmentVariable(name), "Development", StringComparison.OrdinalIgnoreCase);

    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        var buffer = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
                break;
            if (key.Key == ConsoleKey.Backspace && buffer.Length > 0)
                buffer.Length--;
            else if (!char.IsControl(key.KeyChar))
                buffer.Append(key.KeyChar);
        }
        Console.WriteLine();
        return buffer.ToString();
    }
}
