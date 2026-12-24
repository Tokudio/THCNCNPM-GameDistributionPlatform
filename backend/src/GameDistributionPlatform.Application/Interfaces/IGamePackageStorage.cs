namespace GameDistributionPlatform.Application.Interfaces;

public interface IGamePackageStorage
{
    GamePackage? Open(Guid gameId);
    GamePackage? OpenCustom(Guid gameId, string downloadFileName);
    AdminGamePackageInfo GetCustomInfo(Guid gameId, string defaultFileName);
    Task<AdminGamePackageInfo> SaveCustomAsync(Guid gameId, Stream content, string downloadFileName, CancellationToken cancellationToken);
    AdminGamePackageInfo DeleteCustom(Guid gameId, string defaultFileName);
}

public sealed record GamePackage(string FileName, Stream Content);

public sealed record AdminGamePackageInfo(
    bool HasCustomPackage,
    string FileName,
    long? SizeBytes,
    DateTime? UpdatedAt);
