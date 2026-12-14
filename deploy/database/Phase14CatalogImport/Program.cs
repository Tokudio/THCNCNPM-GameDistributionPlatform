using System.Data;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Domain.Enums;
using GameDistributionPlatform.Infrastructure.Data;
using GameDistributionPlatform.Infrastructure.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

const string migration = "20261214013307_AddInAppNotifications";
const string backupPrefix = @"C:\Program Files\Microsoft SQL Server\MSSQL16.MSSQLSERVER\MSSQL\Backup\GDP.Main.Phase14.";
const string connectionString = "Server=lpc:LAPTOP-UI1V2NBG;Database=GameDistributionPlatformDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5;Connect Retry Count=0;Pooling=False;Application Name=GDP.Phase14.CatalogImport";
if (args is not ["--backup-id", var rawId] || !Guid.TryParseExact(rawId, "D", out var backupId) || backupId == Guid.Empty)
    throw new InvalidOperationException("Supply --backup-id with the verified Phase 14 Main backup set GUID.");

Sample[] samples =
[
    new("neon-drift", "Neon Drift", 59000, ["racing"],
        "Lướt qua các khúc cua trong thành phố rực đèn neon và giữ nhịp drift để nối chuỗi điểm. Mỗi tuyến đường có góc cua và thời tiết khác nhau, giúp bạn thử lại với cách chạy mới."),
    new("shadow-grove", "Shadow Grove", 79000, ["adventure", "horror"],
        "Theo ánh đèn yếu ớt vào khu rừng bị bỏ hoang để lần theo dấu vết của một đoàn thám hiểm. Hãy lắng nghe âm thanh quanh mình và tìm nơi trú ẩn trước khi màn sương khép lại."),
    new("pixel-forge", "Pixel Forge", 0, ["simulation"],
        "Điều hành một xưởng rèn pixel, từ chuẩn bị quặng đến giao sản phẩm cho khách trong làng. Sắp xếp lò nung và bàn chế tác để tìm nhịp làm việc phù hợp với bạn."),
    new("crimson-circuit", "Crimson Circuit", 49000, ["action"],
        "Tiến vào một nhà máy robot đang mất kiểm soát và chiến đấu qua những khu sản xuất đỏ rực. Đọc tín hiệu tấn công, né đúng lúc và tận dụng khoảng trống để phản đòn."),
    new("echoes-of-aether", "Echoes of Aether", 89000, ["rpg", "adventure"],
        "Khám phá những hòn đảo lơ lửng và lần theo ký ức còn sót lại trong các tinh thể. Mỗi đồng đội có kỹ năng riêng để bạn thử những cách vượt qua thử thách khác nhau."),
    new("horizon-strikers", "Horizon Strikers", 69000, ["sports"],
        "Xây dựng đội bóng nhỏ và bước vào những trận đấu nhanh dưới ánh đèn sân vận động. Phối hợp chuyền bóng, chọn thời điểm dứt điểm và thay đổi đội hình giữa các trận."),
    new("midnight-signal", "Midnight Signal", 39000, ["horror"],
        "Một tín hiệu lạ vang lên lúc nửa đêm từ trạm phát sóng bỏ hoang trên đồi. Dò tần số, đọc nhật ký ca trực và quyết định khi nào nên tắt máy thu để giữ an toàn."),
    new("tiny-tactics", "Tiny Tactics", 0, ["strategy"],
        "Chỉ huy các quân cờ nhỏ qua những trận chiến theo lượt trên bản đồ gọn. Tận dụng địa hình và thứ tự hành động để giành lợi thế trong mỗi lượt."),
];

using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));
var token = deadline.Token;
await using var connection = new SqlConnection(connectionString);
await connection.OpenAsync(token);
await using var identity = new SqlCommand("""
    SELECT COUNT(*) FROM sys.databases d JOIN sys.database_recovery_status r ON r.database_id=d.database_id
    WHERE d.database_id=DB_ID() AND d.database_id=30 AND d.name=N'GameDistributionPlatformDb'
      AND r.database_guid='CA3CDD46-1A97-4B70-ACBE-2B8FEDA584B3' AND d.state_desc='ONLINE' AND d.is_read_only=0
      AND @@SERVERNAME=N'LAPTOP-UI1V2NBG' AND @@SERVICENAME=N'MSSQLSERVER'
      AND CONNECTIONPROPERTY('net_transport')='Shared memory';
    """, connection) { CommandTimeout = 5 };
if (await identity.ExecuteScalarAsync(token) is not 1) throw new InvalidOperationException("Main identity mismatch.");

await using var backup = new SqlCommand("""
    SELECT TOP (1) m.physical_device_name FROM msdb.dbo.backupset b
    JOIN msdb.dbo.backupmediafamily m ON m.media_set_id=b.media_set_id
    WHERE b.backup_set_uuid=@id AND b.name=N'GDP Phase 14 Main pre-deployment' AND b.database_name=N'GameDistributionPlatformDb'
      AND b.database_guid='CA3CDD46-1A97-4B70-ACBE-2B8FEDA584B3' AND b.type='D'
      AND b.is_copy_only=1 AND b.has_backup_checksums=1 AND b.is_damaged=0;
    """, connection) { CommandTimeout = 5 };
backup.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = backupId;
if (await backup.ExecuteScalarAsync(token) is not string path || !path.StartsWith(backupPrefix, StringComparison.OrdinalIgnoreCase)
    || !string.Equals(path, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase) || !path.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("The Phase 14 Main recovery file could not be verified.");

await using (var verify = new SqlCommand("RESTORE VERIFYONLY FROM DISK=@path WITH CHECKSUM;", connection) { CommandTimeout = 30 })
{
    verify.Parameters.Add("@path", SqlDbType.NVarChar, 260).Value = path;
    await verify.ExecuteNonQueryAsync(token);
}

await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection, sql => sql.CommandTimeout(10)).Options);
await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
await using var lease = new SqlCommand("""
    DECLARE @state int;
    EXEC @state=sys.sp_getapplock @Resource=N'GDP.Main.Phase14',@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=0;
    SELECT @state;
    """, connection, (SqlTransaction)transaction.GetDbTransaction()) { CommandTimeout = 5 };
if (await lease.ExecuteScalarAsync(token) is not (0 or 1)) throw new InvalidOperationException("Phase 14 lease is busy.");

var expected = new[] { "20261108032935_InitialCreate", "20261114091110_AddUniqueIndexToNormalizedEmail",
    "20261208081356_AddUserWishlists", "20261211004854_AddWalletFoundation",
    "20261211004923_EnforceSingleSucceededPaymentPerOrder", migration };
if (!(await db.Database.GetAppliedMigrationsAsync(token)).SequenceEqual(expected))
    throw new InvalidOperationException("Unexpected migration history for Phase 14 import.");

var slugs = samples.Select(s => s.Slug).ToArray();
var titles = samples.Select(s => s.Title).ToArray();
var requiredCategories = samples.SelectMany(s => s.Categories).Distinct().ToArray();
var categories = await db.Categories.AsNoTracking().Where(category => requiredCategories.Contains(category.Slug) && category.IsActive)
    .ToDictionaryAsync(category => category.Slug, category => category.Id, token);
if (categories.Count != requiredCategories.Length || requiredCategories.Any(slug => !categories.ContainsKey(slug)))
    throw new InvalidOperationException("A required category is missing or inactive.");

var existing = await db.Games.AsNoTracking().Include(game => game.GameCategories).Include(game => game.Media)
    .Where(game => slugs.Contains(game.Slug) || titles.Contains(game.Title)).AsSplitQuery().ToListAsync(token);
var missing = new List<Sample>();
foreach (var sample in samples)
{
    var request = sample.Request(categories);
    CatalogInput.Validate(request);
    var matches = existing.Where(game => string.Equals(game.Slug, sample.Slug, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(game.Title, sample.Title, StringComparison.OrdinalIgnoreCase)).ToArray();
    if (matches.Length == 0)
    {
        missing.Add(sample);
        continue;
    }
    if (matches.Length != 1 || !Matches(matches[0], request))
        throw new InvalidOperationException($"Catalog conflict for {sample.Slug}. The transaction was not applied.");
}
if (existing.Count != samples.Length - missing.Count) throw new InvalidOperationException("Unmatched catalog collation conflict.");

var store = new GameService(db);
foreach (var sample in missing)
{
    var game = await store.CreateAsync(sample.Request(categories), token);
    await store.UpdateStatusAsync(game.Id, new UpdateGameStatusRequest { Status = GameStatus.Published }, token);
}
await transaction.CommitAsync(token);
Console.WriteLine($"Phase 14 catalog import completed. Added {missing.Count}, already matched {samples.Length - missing.Count}.");

static bool Matches(GameDistributionPlatform.Domain.Entities.Game game, SaveGameRequest request) =>
    game.Title == request.Title && game.Slug == request.Slug && game.Description == request.Description &&
    game.Price == request.Price && game.Currency == "VND" && game.DiscountPercent == 0 &&
    game.Status == GameStatus.Published && game.CoverImageUrl == request.CoverImageUrl &&
    game.DemoDownloadUrl is null && game.BannerImageUrl is null && game.TrailerUrl is null && game.Media.Count == 0 &&
    game.GameCategories.Select(link => link.CategoryId).Order().SequenceEqual(request.CategoryIds.Order());

internal sealed record Sample(string Slug, string Title, decimal Price, string[] Categories, string Description)
{
    public SaveGameRequest Request(IReadOnlyDictionary<string, Guid> categories) => new()
    {
        Slug = Slug, Title = Title, Description = Description, Price = Price, Currency = "VND",
        CoverImageUrl = $"/store/sample-games/{Slug}.svg", CategoryIds = Categories.Select(slug => categories[slug]).ToArray(),
    };
}
