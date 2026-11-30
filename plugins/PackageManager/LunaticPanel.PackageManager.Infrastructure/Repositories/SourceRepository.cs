using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Abstraction.Plugin;
using LunaticPanel.Core.Utils.Abstraction.IO;
using LunaticPanel.PackageManager.Application.Payloads;

using LunaticPanel.PackageManager.Application.Payloads.Enums;
using LunaticPanel.PackageManager.Application.Payloads.Mapping;
using LunaticPanel.PackageManager.Application.Services;
using LunaticPanel.PackageManager.Domain.Entities;
using LunaticPanel.PackageManager.Domain.Respositories;
using LunaticPanel.PackageManager.Infrastructure.Exceptions;
using LunaticPanel.PackageManager.Infrastructure.Repositories.Payloads.Mapping;
using LunaticPanel.PackageManager.Keys;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LunaticPanel.PackageManager.Infrastructure.Repositories;

internal class SourceRepository : ISourceRepository
{
    private readonly IAtomicFileSystem _atomicFileSystem;
    private readonly ISourceFileService _sourceFileProvider;
    private readonly string _sourceFile;

    public SourceRepository(IAtomicFileSystem AtomicFileSystem, IPluginLocation pluginLocation, ISourceFileService sourceFileProvider)
    {
        _atomicFileSystem = AtomicFileSystem;
        _sourceFileProvider = sourceFileProvider;
        _sourceFile = pluginLocation.GetConfigFor(LPPackageManagerKeys.MODULE_NAME, "sources.json");
    }

    public async Task AddAsync(RepositorySourceEntity repositorySource, CancellationToken ct = default)
    {
        await _atomicFileSystem.WriteAtomicAsync(_sourceFile, async content =>
        {
            List<RepositorySourcePayload> sources = JsonSerializer.Deserialize<List<RepositorySourcePayload>>(content, JsonCommonExt.Options) ?? new List<RepositorySourcePayload>();
            var entry = sources.SingleOrDefault(p => p.Source == repositorySource.Info.Source.Value);
            if (entry == default)
                sources.Add(repositorySource.ToApplicationPayload());
            return JsonSerializer.Serialize(sources, JsonCommonExt.Options);
        }, ct);
    }

    public async Task DisableAsync(RepositorySourceEntity repositorySource, CancellationToken ct = default)
    {
        await _atomicFileSystem.WriteAtomicAsync(_sourceFile, async content =>
        {

            List<RepositorySourcePayload> sources = JsonSerializer.Deserialize<List<RepositorySourcePayload>>(content, JsonCommonExt.Options) ?? new List<RepositorySourcePayload>();
            var entry = sources.SingleOrDefault(p => p.Source == repositorySource.Info.Source.Value);
            if (entry == default)
                throw new SourceNotFoundException(repositorySource.Info.Source.Value);
            if (entry.State != RepositorySourceStatePayload.Disabled)
            {
                var i = sources.IndexOf(entry);
                sources[i] = entry with { State = RepositorySourceStatePayload.Disabled };
            }
            return JsonSerializer.Serialize(sources, JsonCommonExt.Options);

        }, ct);
    }

    public async Task EnableAsync(RepositorySourceEntity repositorySource, CancellationToken ct = default)
    {
        await _atomicFileSystem.WriteAtomicAsync(_sourceFile, async content =>
        {

            List<RepositorySourcePayload> sources = JsonSerializer.Deserialize<List<RepositorySourcePayload>>(content, JsonCommonExt.Options) ?? new List<RepositorySourcePayload>();
            var entry = sources.SingleOrDefault(p => p.Source == repositorySource.Info.Source.Value);
            if (entry == default)
                throw new SourceNotFoundException(repositorySource.Info.Source.Value);
            if (entry.State != RepositorySourceStatePayload.Enabled)
            {
                var i = sources.IndexOf(entry);
                sources[i] = entry with { State = RepositorySourceStatePayload.Enabled };
            }
            return JsonSerializer.Serialize(sources, JsonCommonExt.Options);
        }, ct);
    }

    public async Task<IEnumerable<RepositorySourceEntity>> GetAllAsync(CancellationToken ct = default)
    {
        var registry = await _sourceFileProvider.GetSourcesAsync(ct);
        var result = registry.Select(p => p.ToDomainEntity());
        return result;
    }
    public async Task RemoveAsync(RepositorySourceEntity repositorySource, CancellationToken ct = default)
    {
        await _atomicFileSystem.WriteAtomicAsync(_sourceFile, async content =>
        {
            List<RepositorySourcePayload> sources = JsonSerializer.Deserialize<List<RepositorySourcePayload>>(content, JsonCommonExt.Options) ?? new List<RepositorySourcePayload>();
            var entry = sources.SingleOrDefault(p => p.Source == repositorySource.Info.Source.Value);
            if (entry == default)
                throw new SourceNotFoundException(repositorySource.Info.Source.Value);
            sources.Remove(entry);
            return JsonSerializer.Serialize(sources, JsonCommonExt.Options);

        }, ct);
    }
}
