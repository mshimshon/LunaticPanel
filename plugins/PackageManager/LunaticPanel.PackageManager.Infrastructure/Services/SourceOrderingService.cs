
using LunaticPanel.Core.Utils.Abstraction.IO;
using LunaticPanel.PackageManager.Application.Payloads;
using LunaticPanel.PackageManager.Application.Services;
using LunaticPanel.PackageManager.Keys;
using System.Text.Json;
using System.Text.Json.Serialization;
using LunaticPanel.Core.Abstraction.Plugin;
using LunaticPanel.Core.Abstraction.Extensions;

namespace LunaticPanel.PackageManager.Infrastructure.Services;

internal class SourceOrderingService : ISourceOrderingService
{
    private readonly IAtomicFileSystem _atomicFileSystem;
    private readonly ISourceFileService _sourceFileProvider;
    private readonly string _sourceFile;

    public SourceOrderingService(IAtomicFileSystem AtomicFileSystem, IPluginLocation pluginLocation, ISourceFileService sourceFileProvider)
    {
        _atomicFileSystem = AtomicFileSystem;
        _sourceFileProvider = sourceFileProvider;
        _sourceFile = _sourceFile = pluginLocation.GetConfigFor(LPPackageManagerKeys.MODULE_NAME, "sources.json");
        if (!File.Exists(_sourceFile))
            File.Create(_sourceFile);
    }
    public async Task MoveDownAsync(RepositorySourcePayload sourcePayload, CancellationToken ct = default)
    {
        await _atomicFileSystem.WriteAtomicAsync(_sourceFile, async content =>
        {
            List<RepositorySourcePayload>? sources = JsonSerializer.Deserialize<List<RepositorySourcePayload>>(content, JsonCommonExt.Options);
            if (sources != default)
            {
                int index = sources.IndexOf(sourcePayload);
                if (index <= -1) throw new IndexOutOfRangeException("Source no longer available.");
                int swapIndex = index + 1;
                var swap = sources[swapIndex];
                sources[swapIndex] = sourcePayload;
                sources[index] = swap;
            }
            return JsonSerializer.Serialize(sources, JsonCommonExt.Options);
        }, ct);

    }
    public Task MoveFirstAsync(RepositorySourcePayload sourcePayload, CancellationToken ct = default) => throw new NotImplementedException();
    public Task MoveLastAsync(RepositorySourcePayload sourcePayload, CancellationToken ct = default) => throw new NotImplementedException();
    public async Task MoveUpAsync(RepositorySourcePayload sourcePayload, CancellationToken ct = default)
    {
        await _atomicFileSystem.WriteAtomicAsync(_sourceFile, async content =>
        {
            List<RepositorySourcePayload>? sources = JsonSerializer.Deserialize<List<RepositorySourcePayload>>(content, JsonCommonExt.Options);
            if (sources != default)
            {
                int index = sources.IndexOf(sourcePayload);
                if (index <= -1) throw new IndexOutOfRangeException("Source no longer available.");
                int swapIndex = index - 1;
                var swap = sources[swapIndex];
                sources[swapIndex] = sourcePayload;
                sources[index] = swap;
            }
            return JsonSerializer.Serialize(sources, JsonCommonExt.Options);

        }, ct);

    }
}
