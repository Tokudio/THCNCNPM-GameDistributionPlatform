using System.IO.Compression;
using GameDistributionPlatform.Application.DTOs;
using GameDistributionPlatform.Application.Exceptions;
using GameDistributionPlatform.Application.Interfaces;
using GameDistributionPlatform.Infrastructure.Data.Seeding;
using GameDistributionPlatform.Infrastructure.Services;
using GameDistributionPlatform.Infrastructure.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameDistributionPlatform.WebApi.Controllers;

[ApiController]
[Authorize(Roles = SeedConstants.AppRoles.Admin)]
[Route("api/v1/admin/games")]
public sealed class AdminGamesController(
    IGameService games,
    IGamePackageStorage packageStorage,
    IWebHostEnvironment environment) : ControllerBase
{
    private const long MaxImageBytes = 5 * 1024 * 1024;
    private const long MaxZipPackageBytes = LocalGamePackageStorage.MaxCustomPackageBytes;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    public sealed record UploadedGameMediaResponse(string Url);

    [HttpGet]
    public async Task<ActionResult<PageResponse<GameSummaryResponse>>> GetAll(
        [FromQuery] AdminGameQuery query, CancellationToken cancellationToken) =>
        await games.GetAdminGamesAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GameResponse>> GetById(Guid id, CancellationToken cancellationToken) =>
        await games.GetByIdAsync(id, true, cancellationToken);

    [HttpPost]
    [ProducesResponseType<GameResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<GameResponse>> Create(SaveGameRequest request, CancellationToken cancellationToken)
    {
        var created = await games.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GameResponse>> Update(
        Guid id, SaveGameRequest request, CancellationToken cancellationToken) =>
        await games.UpdateAsync(id, request, cancellationToken);

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<GameResponse>> UpdateStatus(
        Guid id, UpdateGameStatusRequest request, CancellationToken cancellationToken) =>
        await games.UpdateStatusAsync(id, request, cancellationToken);

    [HttpGet("{id:guid}/package")]
    public async Task<ActionResult<AdminGamePackageInfo>> GetPackage(Guid id, CancellationToken cancellationToken)
    {
        var game = await games.GetByIdAsync(id, true, cancellationToken);
        var defaultFileName = GameDownloadService.BuildPackageFileName(game.Slug);
        return Ok(packageStorage.GetCustomInfo(id, defaultFileName));
    }

    [HttpPost("{id:guid}/package")]
    [RequestSizeLimit(55_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55_000_000)]
    [ProducesResponseType<AdminGamePackageInfo>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminGamePackageInfo>> UploadPackage(
        Guid id, IFormFile? file, CancellationToken cancellationToken)
    {
        var game = await games.GetByIdAsync(id, true, cancellationToken);

        if (file is null || file.Length == 0)
        {
            throw new BadRequestException("Vui lòng chọn tệp cài đặt (.zip) để tải lên.");
        }

        if (file.Length > MaxZipPackageBytes)
        {
            throw new BadRequestException("Dung lượng tệp cài đặt không được vượt quá 50 MB.");
        }

        var extension = Path.GetExtension(file.FileName)?.ToLowerInvariant();
        if (!string.Equals(extension, ".zip", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("Chỉ hỗ trợ tệp cài đặt định dạng .zip.");
        }

        await using var buffer = new MemoryStream((int)Math.Min(file.Length, int.MaxValue));
        await file.CopyToAsync(buffer, cancellationToken);

        if (buffer.Length < 4 || !MatchesZipMagicBytes(buffer.GetBuffer().AsSpan(0, 4)))
        {
            throw new BadRequestException("Nội dung tệp không phải định dạng nén ZIP hợp lệ.");
        }

        buffer.Position = 0;
        try
        {
            using var archive = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true);
            _ = archive.Entries.Count;
        }
        catch (InvalidDataException)
        {
            throw new BadRequestException("Tệp ZIP bị hỏng hoặc không thể đọc cấu trúc nén.");
        }

        buffer.Position = 0;
        var defaultFileName = GameDownloadService.BuildPackageFileName(game.Slug);
        var saved = await packageStorage.SaveCustomAsync(id, buffer, defaultFileName, cancellationToken);
        return Ok(saved);
    }

    [HttpDelete("{id:guid}/package")]
    public async Task<ActionResult<AdminGamePackageInfo>> DeletePackage(Guid id, CancellationToken cancellationToken)
    {
        var game = await games.GetByIdAsync(id, true, cancellationToken);
        var defaultFileName = GameDownloadService.BuildPackageFileName(game.Slug);
        return Ok(packageStorage.DeleteCustom(id, defaultFileName));
    }

    [HttpPost("media")]
    [RequestSizeLimit(6_000_000)]
    [ProducesResponseType<UploadedGameMediaResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UploadedGameMediaResponse>> UploadMedia(
        IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new BadRequestException("Vui lòng chọn tệp hình ảnh để tải lên.");
        }

        if (file.Length > MaxImageBytes)
        {
            throw new BadRequestException("Dung lượng hình ảnh không được vượt quá 5 MB.");
        }

        var extension = Path.GetExtension(file.FileName)?.ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
        {
            throw new BadRequestException("Chỉ hỗ trợ định dạng ảnh JPG, PNG hoặc WebP.");
        }

        byte[] header = new byte[12];
        await using (var readStream = file.OpenReadStream())
        {
            var bytesRead = 0;
            while (bytesRead < header.Length)
            {
                var chunk = await readStream.ReadAsync(header.AsMemory(bytesRead, header.Length - bytesRead), cancellationToken);
                if (chunk == 0) break;
                bytesRead += chunk;
            }

            if (!MatchesImageMagicBytes(extension, header.AsSpan(0, bytesRead)))
            {
                throw new BadRequestException("Nội dung tệp không khớp với định dạng hình ảnh hợp lệ (JPG, PNG, WebP).");
            }
        }

        var webRoot = string.IsNullOrWhiteSpace(environment.WebRootPath)
            ? Path.Combine(environment.ContentRootPath, "wwwroot")
            : environment.WebRootPath;
        var uploadsFolder = Path.Combine(webRoot, "uploads", "games");
        Directory.CreateDirectory(uploadsFolder);

        var normalizedExt = extension == ".jpeg" ? ".jpg" : extension;
        var fileName = $"{Guid.NewGuid():N}{normalizedExt}";
        var destinationPath = Path.Combine(uploadsFolder, fileName);

        await using (var target = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await file.CopyToAsync(target, cancellationToken);
        }

        return Ok(new UploadedGameMediaResponse($"/uploads/games/{fileName}"));
    }

    private static bool MatchesZipMagicBytes(ReadOnlySpan<byte> header) =>
        header.Length >= 4 &&
        header[0] == 0x50 && header[1] == 0x4B &&
        ((header[2] == 0x03 && header[3] == 0x04) || (header[2] == 0x05 && header[3] == 0x06));

    private static bool MatchesImageMagicBytes(string extension, ReadOnlySpan<byte> header) => extension switch
    {
        ".jpg" or ".jpeg" => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
        ".png" => header.Length >= 8 &&
                  header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                  header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
        ".webp" => header.Length >= 12 &&
                   header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                   header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
        _ => false
    };
}
