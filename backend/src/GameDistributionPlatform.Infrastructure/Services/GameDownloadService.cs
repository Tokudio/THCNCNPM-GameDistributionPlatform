using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GameDistributionPlatform.Infrastructure.Services;

public sealed class GameDownloadService(AppDbContext db, IGamePackageStorage storage) : IGameDownloadService
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<LibraryDownloadInfoResponse> GetInfoAsync(Guid userId, Guid gameId, CancellationToken cancellationToken)
    {
        var owned = await LoadOwnedGameAsync(userId, gameId, cancellationToken);
        var defaultFileName = BuildPackageFileName(owned.Slug);

        // Tầng 1: Gói .zip tùy chỉnh do Admin tải lên (lưu ngoài wwwroot).
        var customInfo = storage.GetCustomInfo(gameId, defaultFileName);
        if (customInfo.HasCustomPackage)
        {
            return new(gameId, true, customInfo.FileName, customInfo.SizeBytes, null, HasCustomPackage: true);
        }

        // Tầng 2: Gói cấu hình sẵn trong LocalGamePackageStorage (GameDownloads:Packages).
        var demo = storage.Open(gameId);
        if (demo is not null)
        {
            await using var demoContent = demo.Content;
            return new(gameId, true, demo.FileName, demoContent.Length, null, HasCustomPackage: false);
        }

        // Tầng 3: Gói cài đặt mặc định đóng gói in-memory bằng ZipArchive.
        var fallback = BuildFallbackPackage(owned, defaultFileName);
        await using var fallbackContent = fallback.Content;
        return new(gameId, true, fallback.FileName, fallbackContent.Length, null, HasCustomPackage: false);
    }

    public async Task<GamePackage> OpenAsync(Guid userId, Guid gameId, CancellationToken cancellationToken)
    {
        var owned = await LoadOwnedGameAsync(userId, gameId, cancellationToken);
        var defaultFileName = BuildPackageFileName(owned.Slug);

        // Ưu tiên 1: Gói .zip do Admin tải lên riêng cho game.
        var custom = storage.OpenCustom(gameId, defaultFileName);
        if (custom is not null) return custom;

        // Ưu tiên 2: Gói cấu hình sẵn trong LocalGamePackageStorage.
        var demo = storage.Open(gameId);
        if (demo is not null) return demo;

        // Ưu tiên 3: Gói cài đặt mặc định sinh in-memory sạch chứa README.txt & game-manifest.json.
        return BuildFallbackPackage(owned, defaultFileName);
    }

    public static string BuildPackageFileName(string? slug)
    {
        var normalized = string.IsNullOrWhiteSpace(slug)
            ? "game"
            : new string(slug.Trim().ToLowerInvariant()
                .Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-')
                .ToArray()).Trim('-');
        if (string.IsNullOrWhiteSpace(normalized)) normalized = "game";
        if (normalized.Length > 80) normalized = normalized[..80].TrimEnd('-');
        return $"{normalized}-GameVault.zip";
    }

    private async Task<OwnedDownloadRecord> LoadOwnedGameAsync(Guid userId, Guid gameId, CancellationToken cancellationToken)
    {
        // Quyền tải dựa trên sở hữu thực tế trong UserLibraries (tự động từ chối nếu chưa mua hoặc đã hoàn tiền).
        var record = await (
            from ownership in db.UserLibraries.AsNoTracking()
            where ownership.UserId == userId && ownership.GameId == gameId
            join game in db.Games.AsNoTracking() on ownership.GameId equals game.Id
            join user in db.Users.AsNoTracking() on ownership.UserId equals user.Id
            select new OwnedDownloadRecord(
                game.Id,
                game.Title,
                game.Slug,
                game.Developer,
                game.Publisher,
                game.ReleaseDate,
                game.MinimumRequirements,
                game.RecommendedRequirements,
                user.DisplayName,
                DateTime.SpecifyKind(ownership.AcquiredAt, DateTimeKind.Utc)))
            .SingleOrDefaultAsync(cancellationToken);

        return record ?? throw new NotFoundException("Không tìm thấy game trong thư viện của bạn.")
        {
            Code = "library_game_not_found"
        };
    }

    private static GamePackage BuildFallbackPackage(OwnedDownloadRecord owned, string fileName)
    {
        var acquiredVietnam = new DateTimeOffset(owned.AcquiredAtUtc, TimeSpan.Zero).ToOffset(VietnamOffset);
        var acquiredFormatted = acquiredVietnam.ToString("dd/MM/yyyy HH:mm:ss 'UTC+07:00'");

        var readme = new StringBuilder()
            .AppendLine("============================================================")
            .AppendLine("  GAMEVAULT — GÓI TẢI XUỐNG & CÀI ĐẶT TRÒ CHƠI")
            .AppendLine("============================================================")
            .AppendLine()
            .AppendLine($"Tên trò chơi     : {owned.Title}")
            .AppendLine($"Mã định danh     : {owned.Slug}")
            .AppendLine($"Chủ sở hữu       : {owned.OwnerDisplayName}")
            .AppendLine($"Ngày sở hữu      : {acquiredFormatted}")
            .AppendLine($"Nhà phát triển   : {owned.Developer ?? "Đang cập nhật"}")
            .AppendLine($"Nhà phát hành    : {owned.Publisher ?? "Đang cập nhật"}")
            .AppendLine()
            .AppendLine("HƯỚNG DẪN CÀI ĐẶT TỪ GAMEVAULT:")
            .AppendLine("1. Giải nén toàn bộ tệp .zip này vào thư mục bạn muốn lưu trữ.")
            .AppendLine("2. Kiểm tra tệp game-manifest.json để xem thông tin cấu hình và phiên bản.")
            .AppendLine("3. Đăng nhập tài khoản GameVault để nhận các bản cập nhật mới nhất.")
            .AppendLine()
            .AppendLine("Cảm ơn bạn đã đồng hành cùng GameVault!")
            .ToString();

        var manifest = JsonSerializer.Serialize(new
        {
            platform = "GameVault",
            packageType = "default-installer",
            gameId = owned.GameId,
            title = owned.Title,
            slug = owned.Slug,
            developer = owned.Developer,
            publisher = owned.Publisher,
            releaseDate = owned.ReleaseDate?.ToString("yyyy-MM-dd"),
            minimumRequirements = owned.MinimumRequirements,
            recommendedRequirements = owned.RecommendedRequirements,
            ownerDisplayName = owned.OwnerDisplayName,
            acquiredAtUtc = owned.AcquiredAtUtc.ToString("O"),
            acquiredAtVietnam = acquiredVietnam.ToString("O")
        }, ManifestJsonOptions);

        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteUtf8Entry(archive, "README.txt", readme);
            WriteUtf8Entry(archive, "game-manifest.json", manifest);
        }

        stream.Position = 0;
        return new GamePackage(fileName, stream);
    }

    private static void WriteUtf8Entry(ZipArchive archive, string entryName, string text)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var entryStream = entry.Open();
        using var writer = new StreamWriter(entryStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(text);
    }

    private sealed record OwnedDownloadRecord(
        Guid GameId,
        string Title,
        string Slug,
        string? Developer,
        string? Publisher,
        DateTime? ReleaseDate,
        string? MinimumRequirements,
        string? RecommendedRequirements,
        string OwnerDisplayName,
        DateTime AcquiredAtUtc);
}
