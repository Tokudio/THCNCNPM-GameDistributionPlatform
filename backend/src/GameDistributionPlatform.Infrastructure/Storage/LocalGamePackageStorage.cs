using System.IO.Compression;
using GameDistributionPlatform.Application.Interfaces;

namespace GameDistributionPlatform.Infrastructure.Storage;

public sealed class LocalGamePackageStorage : IGamePackageStorage
{
    private const long MaxDemoPackageBytes = 8 * 1024 * 1024;
    public const long MaxCustomPackageBytes = 50L * 1024 * 1024;

    private readonly string _demoRoot;
    private readonly string _customRoot;
    private readonly Dictionary<Guid, string> _packages = new();

    public LocalGamePackageStorage(
        string contentRoot,
        IReadOnlyDictionary<string, string> mappings,
        string? customPackagesDirectory = null)
    {
        _demoRoot = Path.Combine(contentRoot, "DemoPackages");
        _customRoot = string.IsNullOrWhiteSpace(customPackagesDirectory)
            ? Path.Combine(contentRoot, "App_Data", "game-packages")
            : customPackagesDirectory;

        foreach (var (key, name) in mappings)
        {
            if (!Guid.TryParseExact(key, "D", out var gameId) || gameId == Guid.Empty ||
                !IsPackageName(name) || !_packages.TryAdd(gameId, name))
                throw new InvalidOperationException("Cấu hình gói tải demo không hợp lệ.");
        }
    }

    public GamePackage? Open(Guid gameId)
    {
        if (!_packages.TryGetValue(gameId, out var name)) return null;
        return OpenValidatedZip(_demoRoot, Path.Combine(_demoRoot, name), name, MaxDemoPackageBytes);
    }

    public GamePackage? OpenCustom(Guid gameId, string downloadFileName)
    {
        if (gameId == Guid.Empty) return null;
        var path = CustomPackagePath(gameId);
        if (!File.Exists(path)) return null;
        return OpenValidatedZip(_customRoot, path, downloadFileName, MaxCustomPackageBytes);
    }

    public AdminGamePackageInfo GetCustomInfo(Guid gameId, string defaultFileName)
    {
        if (gameId == Guid.Empty) return new(false, defaultFileName, null, null);
        var path = CustomPackagePath(gameId);
        try
        {
            if (!File.Exists(path) || IsLink(_customRoot) || IsLink(path))
            {
                return new(false, defaultFileName, null, null);
            }

            var info = new FileInfo(path);
            if (info.Length is <= 0 or > MaxCustomPackageBytes)
            {
                return new(false, defaultFileName, null, null);
            }

            return new(true, defaultFileName, info.Length, DateTime.SpecifyKind(info.LastWriteTimeUtc, DateTimeKind.Utc));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return new(false, defaultFileName, null, null);
        }
    }

    public async Task<AdminGamePackageInfo> SaveCustomAsync(
        Guid gameId,
        Stream content,
        string downloadFileName,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);
        Directory.CreateDirectory(_customRoot);

        var finalPath = CustomPackagePath(gameId);
        var tempPath = Path.Combine(_customRoot, $"{gameId:D}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var target = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 81_920, FileOptions.Asynchronous))
            {
                await content.CopyToAsync(target, cancellationToken);
            }

            File.Move(tempPath, finalPath, overwrite: true);
            var info = new FileInfo(finalPath);
            return new(true, downloadFileName, info.Length, DateTime.SpecifyKind(info.LastWriteTimeUtc, DateTimeKind.Utc));
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore cleanup failure */ }
            }
        }
    }

    public AdminGamePackageInfo DeleteCustom(Guid gameId, string defaultFileName)
    {
        if (gameId != Guid.Empty)
        {
            var path = CustomPackagePath(gameId);
            if (File.Exists(path) && !IsLink(_customRoot) && !IsLink(path))
            {
                File.Delete(path);
            }
        }

        return new(false, defaultFileName, null, null);
    }

    private string CustomPackagePath(Guid gameId) => Path.Combine(_customRoot, $"{gameId:D}.zip");

    private static GamePackage? OpenValidatedZip(string root, string path, string downloadName, long maxBytes)
    {
        FileStream? stream = null;
        try
        {
            if (!Directory.Exists(root) || !File.Exists(path) || IsLink(root) || IsLink(path)) return null;
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                bufferSize: 16_384, FileOptions.Asynchronous | FileOptions.SequentialScan);
            if (stream.Length <= 0 || stream.Length > maxBytes) return null;

            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (zip.Entries.Count == 0 && stream.Length < 22) return null;
            }

            stream.Position = 0;
            var package = new GamePackage(downloadName, stream);
            stream = null;
            return package;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
        finally
        {
            stream?.Dispose();
        }
    }

    private static bool IsPackageName(string name) =>
        name.Length is >= 5 and <= 120 && char.IsAsciiLetterOrDigit(name[0]) &&
        name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
        name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_');

    private static bool IsLink(string path) =>
        (Directory.Exists(path) || File.Exists(path)) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
}
