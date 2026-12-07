using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using LunaticPanel.Engine.Infrastructure.Interfaces;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LunaticPanel.Engine.Bootstraper.Discovery.Services;

public class PluginStateController : IPluginStateController
{
    private readonly string _fileLocation;

    public PluginStateController()
    {
        _fileLocation = Pathf.CombineReadyFile([Pathf.DirectorySeparatorChar, "var", "lib", "lunaticpanel"], IBootstrapFileController.BootstrapFilename);

        EnsureCreated();

    }
    internal void EnsureCreated()
    {
        if (!File.Exists(_fileLocation))
            File.WriteAllText(_fileLocation, JsonSerializer.Serialize(new List<BootstrapStatusEntity>(), JsonCommonExt.Options));
    }
    public async Task DisablePlugin(string id, CancellationToken ct = default)
    {
        var info = await LoadFile(ct);
        var target = info.SingleOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (target == default) return;
        info.Remove(target);
        info.Add(target with { StartupState = BootstrapStartupState.Disabled });
        await SaveAsync(info, ct);
    }
    public async Task EnablePlugin(string id, CancellationToken ct = default)
    {
        var info = await LoadFile(ct);
        var target = info.SingleOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (target == default) return;
        info.Remove(target);
        info.Add(target with { StartupState = BootstrapStartupState.Enabled });
        await SaveAsync(info, ct);
    }
    public Task<List<BootstrapStatusEntity>> LoadFile(CancellationToken ct = default)
    {
        EnsureCreated();
        var json = File.ReadAllText(_fileLocation);
        CrazyReportConsole.Report($"Loading Bootstrap State '{_fileLocation}'");

        var result = JsonSerializer.Deserialize<List<BootstrapStatusEntity>>(json, JsonCommonExt.Options)!;
        CrazyReportConsole.ReportInfo($"Loaded Bootstrap State '{result.Count}' Known Plugins");
        return Task.FromResult(result);
    }

    public Task SaveAsync(List<BootstrapStatusEntity> list, CancellationToken ct = default)
    {
        File.WriteAllText(_fileLocation, JsonSerializer.Serialize(list, JsonCommonExt.Options));
        return Task.CompletedTask;
    }
}
