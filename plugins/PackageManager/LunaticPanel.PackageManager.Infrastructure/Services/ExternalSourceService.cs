using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Abstraction.Plugin;
using LunaticPanel.Core.Utils.Abstraction.IO;
using LunaticPanel.Core.Utils.Abstraction.Logging;

using LunaticPanel.PackageManager.Application.Payloads;
using LunaticPanel.PackageManager.Application.Payloads.Enums;
using LunaticPanel.PackageManager.Application.Payloads.Requests;
using LunaticPanel.PackageManager.Application.Payloads.Responses;
using LunaticPanel.PackageManager.Infrastructure.Exceptions;
using LunaticPanel.PackageManager.Infrastructure.Repositories.Payloads;
using LunaticPanel.PackageManager.Infrastructure.Repositories.Payloads.Enums;
using LunaticPanel.PackageManager.Infrastructure.Repositories.Payloads.Mapping;
using LunaticPanel.PackageManager.Infrastructure.Services.Payloads;
using LunaticPanel.PackageManager.Infrastructure.Services.Payloads.Mapping;
using LunaticPanel.PackageManager.Keys;
using Microsoft.Extensions.DependencyInjection;
using NuGet.Versioning;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using static LunaticPanel.PackageManager.Infrastructure.Extensions.PackageFileExt;
namespace LunaticPanel.PackageManager.Infrastructure.Services;

internal class ExternalSourceService : IExternalSourceService, IDisposable
{
    private readonly string _sourceFile;
    private readonly string _sourceCached;
    private readonly string _sourceApiCached;
    private readonly ICrazyReport<PackageDownloader> _crazyReport;
    private readonly IAtomicFileSystem _atomicFileSystem;
    private static JsonSerializerOptions _jsonSerializerOptions = new()
    {
#if DEBUG
        WriteIndented = true,
#endif
        ReferenceHandler = ReferenceHandler.IgnoreCycles,
        PropertyNameCaseInsensitive = true,
    };
    private HttpClient _client;
    private bool _disposedValue;
    private readonly IPluginSystemLocation _pluginSystemLocation;
    public ExternalSourceService(IPluginLocation pluginLocation, ICrazyReport<PackageDownloader> crazyReport, IAtomicFileSystem AtomicFileSystem,
        IServiceProvider serviceProvider)
    {
        _crazyReport = crazyReport;
        _atomicFileSystem = AtomicFileSystem;
        _crazyReport.SetModule(LPPackageManagerKeys.MODULE_NAME);

        _sourceFile = pluginLocation.GetConfigFor(LPPackageManagerKeys.MODULE_NAME, "sources.json");
        _sourceCached = pluginLocation.GetAppDataBase(".pkg_source_cache");
        _sourceApiCached = pluginLocation.GetAppDataBase(".pkg_api_cache");
        _client = serviceProvider.GetService<IHttpClientFactory>()?.CreateClient() ??
            new HttpClient(new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.All
            });
        _pluginSystemLocation = pluginLocation;
    }

    public Task FindAndDownloadToCache(string id, string version, CancellationToken ct = default)
        => FindAndDownloadTo(id, version, _sourceCached, ct);

    public async Task FindAndDownloadTo(string id, string version, string location, CancellationToken ct = default)
    {
        var source = await GetPackageSourceForAsync(id, version, ct);
        if (source == default)
            throw new PackageNotFoundException(id, version);
        await DownloadTo(id, version, source, location, ct);
    }
    private async Task DownloadFromRemoteAsync(string id, string version, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
    {
        var relative = "lpkg/v1/package/download";
        var apiEndpoint = source.Source.EndsWith("/") ? $"{source.Source}{relative}" : $"/{source.Source}/{relative}";
        var httpResponse = await _client.GetAsync($"{apiEndpoint}/{id}/{version}");
        string content = await httpResponse.Content.ReadAsStringAsync(ct);
        if (!httpResponse.IsSuccessStatusCode)
        {
            _crazyReport.ReportError($"Failed to Hit '{apiEndpoint}/{id}/{version}'");
            httpResponse.EnsureSuccessStatusCode();

        }
        var target = JsonSerializer.Deserialize<PluginDownloadExtTargetPayload>(content, JsonCommonExt.Options);
        if (target == default)
            throw new Exception(""); // TODO: THROW Deserialize Error

        var tempPath = Path.GetTempFileName();

        using var response = await _client.GetAsync(target.Target, HttpCompletionOption.ResponseHeadersRead);
        if (!response.IsSuccessStatusCode)
        {
            _crazyReport.ReportError($"Failed to Download '{target.Target}'");
            response.EnsureSuccessStatusCode();

        }

        await using (var input = await response.Content.ReadAsStreamAsync())
        {
            await using (var output = File.Create(tempPath))
            {
                await input.CopyToAsync(output);
            }
        }
        var finalOutput = Pathf.CombineReadyFile(_sourceApiCached, $"{id}.{version}.lpkg");
        await _atomicFileSystem.MoveAsync(tempPath, finalOutput, overwrite: true);
    }
    public Task DownloadToCache(string id, string version, RepositorySourcePayload source, CancellationToken ct = default)
        => DownloadTo(id, version, source, _sourceCached, ct);

    public async Task DownloadTo(string id, string version, RepositorySourcePayload source, string location, CancellationToken ct = default)
    {
        if (source.SourceType == RepositorySourceTypePayload.Remote)
            await DownloadFromRemoteAsync(id, version, source.ToInfrastructurePayload(), ct);
        else
            await CopyFromLocalAsync(id, version, source.ToInfrastructurePayload(), ct);
        // _sourceCached
        string file = Pathf.CombineReadyFile(location, $"{id}.{version}.json");
        await _atomicFileSystem.WriteAtomicAsync(file, JsonSerializer.Serialize(source, JsonCommonExt.Options), ct);
    }

    public async Task<PluginManifestExtPayload?> GetPackageInfoForAsync(string id, string version, RepositorySourcePayload source, CancellationToken ct = default)
    {
        if (source.SourceType == RepositorySourceTypePayload.Remote)
            return await GetRemotePackageInfoAsync(id, version, source.ToInfrastructurePayload(), ct);
        else
            return await GetPackageInfoForFromLocalAsync(id, version, source.ToInfrastructurePayload(), ct);
    }
    public async Task<NuGetVersion[]> FindAllVersionsForAsync(string id, CancellationToken ct = default)
    {
        if (!File.Exists(_sourceFile))
            return Array.Empty<NuGetVersion>();
        string sourceJson = File.ReadAllText(_sourceFile);
        List<ExternalSourceRepositoryPayload>? configSources = JsonSerializer.Deserialize<List<ExternalSourceRepositoryPayload>>(sourceJson, JsonCommonExt.Options);
        if (configSources == default)
            throw new SourceCorruptedException();
        if (configSources.Count <= 0)
            throw new SourceEmptyException();
        List<NuGetVersion> result = new();
        foreach (var item in configSources)
        {
            if (item.State != Repositories.Payloads.Enums.ExternalSourceRepositoryStatePayload.Enabled)
                continue;

            var versions = await GetVersionsForAsync(id, item.ToApplicationPayload(), ct);
            foreach (var version in versions)
            {
                if (result.Contains(version)) continue;
                result.Add(version);
            }
        }
        return result.ToArray();
    }
    public async Task<NuGetVersion[]> GetVersionsForAsync(string id, RepositorySourcePayload source, CancellationToken ct = default)
    {
        if (source.SourceType == RepositorySourceTypePayload.Remote)
            return await GetRemoteVersionsAsync(id, source.ToInfrastructurePayload(), ct);
        else
            return await GetVersionsForFromLocalAsync(id, source.ToInfrastructurePayload(), ct);
    }
    public Task ClearSourceCacheForAsync(string id, string packageVersion, CancellationToken ct = default)
    {
        string file = Path.Combine(_sourceCached, $"{id}.{packageVersion}.json");
        if (File.Exists(file))
            File.Delete(file);
        return Task.CompletedTask;
    }
    public Task ClearSourceCacheAsync(CancellationToken ct = default)
    {
        if (Directory.Exists(_sourceCached))
            Directory.Delete(_sourceCached, true);
        Directory.CreateDirectory(_sourceCached);
        return Task.CompletedTask;
    }
    public async Task<RepositorySourcePayload?> GetPackageCacheSourceForAsync(string id, string packageVersion, CancellationToken ct = default)
    {
        string file = Path.Combine(_sourceCached, $"{id}.{packageVersion}.json");
        if (File.Exists(file))
        {
            string json = File.ReadAllText(file);
            ExternalSourceRepositoryPayload? result = JsonSerializer.Deserialize<ExternalSourceRepositoryPayload>(json, JsonCommonExt.Options);
            if (result != default)
                return result.ToApplicationPayload();
        }
        return await GetPackageSourceForAsync(id, packageVersion, ct);
    }

    public async Task<RepositorySourcePayload?> GetPackageSourceForAsync(string id, string version, CancellationToken ct = default)
    {
        string file = Path.Combine(_sourceCached, $"{id}.{version}.json");
        string sourceJson = File.ReadAllText(_sourceFile);
        List<ExternalSourceRepositoryPayload>? configSources = JsonSerializer.Deserialize<List<ExternalSourceRepositoryPayload>>(sourceJson, JsonCommonExt.Options);
        if (configSources == default)
            throw new SourceCorruptedException();
        if (configSources.Count <= 0)
            throw new SourceEmptyException();

        foreach (var item in configSources)
        {
            if (item.State != ExternalSourceRepositoryStatePayload.Enabled)
                continue;
            var package = await GetPackageInfoForAsync(id, version, item.ToApplicationPayload(), ct);
            if (package == default) continue;
            await _atomicFileSystem.WriteAtomicAsync(file, JsonSerializer.Serialize(item, JsonCommonExt.Options), ct);
            return item.ToApplicationPayload();
        }
        return default;
    }


    private async Task<PluginManifestExtPayload?> GetLocalLatestVersionFromAsync(string packageId, ExternalSourceRepositoryPayload source, CancellationToken ct)
    {
        var versions = await GetPackageInfoFromLocalAsync(packageId, source);
        if (versions == null || !versions.Any())
            return default;
        var lastVersion = versions.Max(p => NuGetVersion.Parse(p.Version))!;
        return versions.FirstOrDefault(p => NuGetVersion.Parse(p.Version) == lastVersion);
    }
    private List<ExternalSourceRepositoryPayload> LoadSources()
    {
        string sourceJson = File.ReadAllText(_sourceFile);
        List<ExternalSourceRepositoryPayload>? configSources = JsonSerializer.Deserialize<List<ExternalSourceRepositoryPayload>>(sourceJson, JsonCommonExt.Options);
        if (configSources == default)
            throw new SourceCorruptedException();
        if (configSources.Count <= 0)
            throw new SourceEmptyException();
        return configSources;
    }
    public async Task<PackageManifestPayload?> FindMostRecentPackage(string id, string panelVersion, CancellationToken ct = default)
    {
        var configSources = LoadSources();
        PluginManifestExtPayload? result = default;
        foreach (var item in configSources)
        {
            if (item.State != ExternalSourceRepositoryStatePayload.Enabled)
                continue;

            PluginManifestExtPayload? package = default;
            if (item.SourceType == ExternalSourceRepositoryTypePayload.Remote)
                package = await GetRemoteLatestVersionFromAsync(id, item, ct);
            else
                package = await GetLocalLatestVersionFromAsync(id, item, ct);

            if (package == default) continue;
            if (result != default)
            {
                var currentV = NuGetVersion.Parse(result.Version);
                var nextV = NuGetVersion.Parse(package.Version);
                if (currentV > nextV)
                    continue;
            }

            result = package;
        }
        return result?.ToApplicationManifest();
    }

    public async Task<PackageManifestPayload?> FindMostRecentPackage(string id, CancellationToken ct = default)
    {
        string sourceJson = File.ReadAllText(_sourceFile);
        List<ExternalSourceRepositoryPayload>? configSources = JsonSerializer.Deserialize<List<ExternalSourceRepositoryPayload>>(sourceJson, JsonCommonExt.Options);
        if (configSources == default)
            throw new SourceCorruptedException();
        if (configSources.Count <= 0)
            throw new SourceEmptyException();
        PluginManifestExtPayload? result = default;
        foreach (var item in configSources)
        {
            if (item.State != ExternalSourceRepositoryStatePayload.Enabled)
                continue;

            PluginManifestExtPayload? package = default;
            if (item.SourceType == ExternalSourceRepositoryTypePayload.Remote)
                package = await GetRemoteLatestVersionFromAsync(id, item, ct);
            else
                package = await GetLocalLatestVersionFromAsync(id, item, ct);

            if (package == default) continue;
            if (result != default)
            {
                var currentV = NuGetVersion.Parse(result.Version);
                var nextV = NuGetVersion.Parse(package.Version);
                if (currentV > nextV)
                    continue;
            }

            result = package;
        }
        return result?.ToApplicationManifest();
    }


    private async Task<PluginManifestExtPayload?> GetRemoteLatestVersionFromAsync(string id, ExternalSourceRepositoryPayload source, CancellationToken ct)
    {
        try
        {
            var relative = "lpkg/v1/package/latest";
            var apiEndpoint = source.Source.EndsWith("/") ? $"{source.Source}{relative}" : $"/{source.Source}/{relative}";
            var httpResponse = await _client.GetAsync($"{apiEndpoint}/{id}");
            string content = await httpResponse.Content.ReadAsStringAsync(ct);
            if (!httpResponse.IsSuccessStatusCode)
            {
                _crazyReport.ReportError($"Failed to Hit '{apiEndpoint}/{id}'");
                httpResponse.EnsureSuccessStatusCode();

            }
            var manifest = JsonSerializer.Deserialize<PluginManifestExtPayload>(content, JsonCommonExt.Options);
            if (manifest == default)
                throw new Exception(""); // TODO: THROW Deserialize Error
            return manifest;
        }
        catch (Exception ex)
        {
            _crazyReport.ReportErrorException(ex.Message, ex);
            return default;
        }



    }
    private async Task CopyFromLocalAsync(string id, string version, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
    {
        string outputPath = Path.Combine(_sourceApiCached, $"{id}.{version}.lpkg");
        string inputPath = Path.Combine(source.Source, $"{id}.{version}.lpkg");
        if (!File.Exists(inputPath)) return;
        File.Copy(inputPath, outputPath, true);
    }



    private async Task<NuGetVersion[]> GetRemoteVersionsAsync(string id, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
    {
        var relative = "lpkg/v1/package/info";
        var apiEndpoint = source.Source.EndsWith("/") ? $"{source.Source}{relative}" : $"/{source.Source}/{relative}";
        var httpResponse = await _client.GetAsync($"{apiEndpoint}/{id}");
        if (!httpResponse.IsSuccessStatusCode)
        {
            _crazyReport.ReportError($"Failed to Hit '{apiEndpoint}/{id}'");
            httpResponse.EnsureSuccessStatusCode();

        }
        string content = await httpResponse.Content.ReadAsStringAsync(ct);
        var manifest = JsonSerializer.Deserialize<List<PluginManifestExtPayload>>(content, JsonCommonExt.Options);
        if (manifest == default)
            throw new Exception(""); // TODO: THROW Deserialize Error
        return manifest.Select(p => NuGetVersion.Parse(p.Version)).ToArray();
    }

    private async Task<PluginManifestExtPayload?> GetRemotePackageInfoAsync(string id, string version, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
    {
        var relative = "lpkg/v1/package/info";
        var apiEndpoint = source.Source.EndsWith("/") ? $"{source.Source}{relative}" : $"/{source.Source}/{relative}";
        var httpResponse = await _client.GetAsync($"{apiEndpoint}/{id}/{version}");
        if (!httpResponse.IsSuccessStatusCode)
        {
            _crazyReport.ReportError($"Failed to Hit '{apiEndpoint}/{id}'");
            httpResponse.EnsureSuccessStatusCode();

        }
        string content = await httpResponse.Content.ReadAsStringAsync(ct);
        var manifest = JsonSerializer.Deserialize<PluginManifestExtPayload>(content, JsonCommonExt.Options);
        if (manifest == default)
            throw new Exception(""); // TODO: THROW Deserialize Error
        return manifest;
    }

    private string[] GetLocalFileNamesFor(string id, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
        => Directory.Exists(source.Source) ?
            Directory.GetFiles(source.Source, "*.lpkg", SearchOption.AllDirectories).Where(f => Path.GetFileName(f).StartsWith(id + ".", StringComparison.OrdinalIgnoreCase))
            .ToArray() : Array.Empty<string>();

    private async Task<PluginManifestExtPayload?> GetPackageInfoForFromLocalAsync(string id, string version, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
        => GetLocalFileNamesFor(id, source).Select(ReadManifestFromArchive).FirstOrDefault(p => p.Version == version);
    private async Task<IEnumerable<PluginManifestExtPayload>> GetPackageInfoFromLocalAsync(string id, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
    => GetLocalFileNamesFor(id, source).Select(ReadManifestFromArchive);

    private async Task<NuGetVersion[]> GetVersionsForFromLocalAsync(string id, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
        => GetLocalFileNamesFor(id, source).Select(ReadManifestFromArchive).Select(p => NuGetVersion.Parse(p.Version)).ToArray();
    public async Task<SearchResponse<PackageManifestPayload>> SearchAsync(SearchRequest data, RepositorySourcePayload source, CancellationToken ct = default)
    {
        if (source.SourceType == RepositorySourceTypePayload.Remote)
            return await SearchRemoteSourceAsync(data, source.ToInfrastructurePayload(), ct);
        else
            return await SearchLocalSourceAsync(data, source.ToInfrastructurePayload(), ct);
    }

    private async Task<SearchResponse<PackageManifestPayload>> SearchRemoteSourceAsync(SearchRequest data, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
    {
        var relative = "lpkg/v1/package/search";
        var apiEndpoint = source.Source.EndsWith("/") ? $"{source.Source}{relative}" : $"/{source.Source}/{relative}";
        string payloadData = JsonSerializer.Serialize(data, JsonCommonExt.Options);
        var payload = new StringContent(payloadData, Encoding.UTF8, "application/json");
        _crazyReport.Report(payloadData);
        var httpResponse = await _client.PostAsync($"{apiEndpoint}", payload);
        if (!httpResponse.IsSuccessStatusCode)
        {
            _crazyReport.ReportError($"Failed to Hit '{apiEndpoint}'");
            httpResponse.EnsureSuccessStatusCode();

        }
        string content = await httpResponse.Content.ReadAsStringAsync(ct);
        var result = JsonSerializer.Deserialize<SearchResponse<PluginManifestExtPayload>>(content, JsonCommonExt.Options);
        if (result == default)
            throw new Exception("NO RESULT DEFAULT"); // TODO: THROW Deserialize Error
        return new()
        {
            Position = result.Position,
            TotalResults = result.TotalResults,
            Result = result.Result.Select(PluginManifestExtMapping.ToApplicationManifest)
        };
    }

    private async Task<SearchResponse<PackageManifestPayload>> SearchLocalSourceAsync(SearchRequest data, ExternalSourceRepositoryPayload source, CancellationToken ct = default)
    {
        if (!Directory.Exists(source.Source))
            throw new Exception($"{source.Source} FOLDER SOURCE DOESN'T EXIST."); // TODO: THROW Deserialize Error
        string[]? keywords = data.Keywords?.Split(' ') ?? [];
        string[] files = Directory.GetFiles(source.Source, "*.lpkg", SearchOption.AllDirectories);
        Console.WriteLine($"{source.Source} ({files.Count()})");
        IEnumerable<PluginManifestExtPayload> result = files.Select(ReadManifestFromArchive);
        if (keywords?.Length > 0)
            result = result.Where(p =>
             keywords.Any(k =>
                 p.Id.Contains(k, StringComparison.OrdinalIgnoreCase) ||
                 k.Contains(p.Id, StringComparison.OrdinalIgnoreCase)
             )
         );
        var total = result.Count();
        result = result.Skip(data.Position)
            .Take(data.MaxResult);
        return new()
        {
            Position = data.Position + result.Count(),
            TotalResults = total,
            Result = result.Select(PluginManifestExtMapping.ToApplicationManifest)
        };
    }
    protected virtual void Dispose(bool disposing)
    {
        if (!_disposedValue)
        {
            if (disposing)
            {
                _client.Dispose();
            }

            _disposedValue = true;
        }
    }

    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    public async Task<Dictionary<RepositorySourcePayload, SearchResponse<PackageManifestPayload>>> SearchAllSourcesAsync(SearchRequest data, CancellationToken ct = default)
    {
        string sourceJson = File.ReadAllText(_sourceFile);
        List<ExternalSourceRepositoryPayload>? configSources = JsonSerializer.Deserialize<List<ExternalSourceRepositoryPayload>>(sourceJson, JsonCommonExt.Options);
        if (configSources == default)
            throw new SourceCorruptedException();
        if (configSources.Count <= 0)
            throw new SourceEmptyException();
        Dictionary<RepositorySourcePayload, SearchResponse<PackageManifestPayload>> result = new();
        foreach (var source in configSources)
        {
            if (source.State != ExternalSourceRepositoryStatePayload.Enabled)
                continue;

            SearchResponse<PackageManifestPayload>? searchResult = default;
            // if source fails move on without crash the whole search.
            try
            {
                searchResult = await SearchAsync(data, source.ToApplicationPayload(), ct);
            }
            catch (Exception ex)
            {
                _crazyReport.ReportErrorException(ex.Message, ex);
            }

            if (searchResult == default) continue;
            result[source.ToApplicationPayload()] = searchResult;
        }
        return result;
    }

    public async Task<string[]> GetAPIVersionsAsync(RepositorySourcePayload source, CancellationToken ct = default)
    {

        var relative = "lpkg/versions";
        var apiEndpoint = source.Source.EndsWith("/") ? $"{source.Source}{relative}" : $"/{source.Source}/{relative}";
        var httpResponse = await _client.GetAsync($"{apiEndpoint}");
        if (!httpResponse.IsSuccessStatusCode)
        {
            _crazyReport.ReportError($"Failed to Hit '{apiEndpoint}'");
            httpResponse.EnsureSuccessStatusCode();

        }
        string content = await httpResponse.Content.ReadAsStringAsync(ct);
        var versions = JsonSerializer.Deserialize<string[]>(content, JsonCommonExt.Options);
        if (versions == default)
            throw new Exception(""); // TODO: THROW Deserialize Error

        return versions;
    }


}
