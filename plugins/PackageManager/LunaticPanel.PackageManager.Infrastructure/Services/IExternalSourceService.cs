using LunaticPanel.PackageManager.Application.Payloads;
using LunaticPanel.PackageManager.Application.Payloads.Requests;
using LunaticPanel.PackageManager.Application.Payloads.Responses;
using NuGet.Versioning;

namespace LunaticPanel.PackageManager.Infrastructure.Services;

public interface IExternalSourceService
{
    Task FindAndDownloadTo(string id, string version, string location, CancellationToken ct = default);
    Task DownloadTo(string id, string version, RepositorySourcePayload source, string location, CancellationToken ct = default);

    Task FindAndDownloadToCache(string id, string version, CancellationToken ct = default);
    Task DownloadToCache(string id, string version, RepositorySourcePayload source, CancellationToken ct = default);
    Task ClearSourceCacheForAsync(string id, string packageVersion, CancellationToken ct = default);
    Task ClearSourceCacheAsync(CancellationToken ct = default);
    Task<RepositorySourcePayload?> GetPackageCacheSourceForAsync(string id, string packageVersion, CancellationToken ct = default);
    Task<RepositorySourcePayload?> GetPackageSourceForAsync(string id, string packageVersion, CancellationToken ct = default);
    Task<PackageManifestPayload?> FindMostRecentPackage(string id, CancellationToken ct = default);
    Task<PackageManifestPayload?> FindMostRecentPackage(string id, string panelVersion, CancellationToken ct = default);
    Task<NuGetVersion[]> FindAllVersionsForAsync(string id, CancellationToken ct = default);
    Task<Dictionary<RepositorySourcePayload, SearchResponse<PackageManifestPayload>>> SearchAllSourcesAsync(SearchRequest data, CancellationToken ct = default);
    Task<SearchResponse<PackageManifestPayload>> SearchAsync(SearchRequest data, RepositorySourcePayload source, CancellationToken ct = default);
    Task<string[]> GetAPIVersionsAsync(RepositorySourcePayload source, CancellationToken ct = default);
}
