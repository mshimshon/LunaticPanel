using System;
using System.Text.Json.Serialization;

namespace LunaticPanel.Package.Tool.Payloads;

public sealed record ManifestPayload
{
    public string Id { get; init; } = default!;
    public string Version { get; init; } = default!;
    public string PanelVersion { get; init; } = default!;
    public string PluginEntryFile { get; init; } = default!;
    public string Description { get; init; } = default!;
    public string Author { get; init; } = default!;
    public string Title { get; init; } = default!;
    public string? Copyright { get; init; }
    public string? EndOfLifeMessage { get; init; }
    [JsonIgnore]
    public string PackageFileName => $"{Id}.{Version}.lpkg";
}

