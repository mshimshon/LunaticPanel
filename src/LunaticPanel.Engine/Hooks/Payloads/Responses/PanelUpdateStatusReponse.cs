using NuGet.Versioning;
using System;

namespace LunaticPanel.Engine.Hooks.Payloads.Responses;

internal sealed record PanelUpdateStatusReponse
{
    public string? FoundVersion { get; set; }
    public string? DownloadedVersion { get; set; }
    public string? StagedVersion { get; set; }
    public DateTime? BlockedByFendOffUntil { get; set; }
    public IEnumerable<string> MissingFromUpgradeCache { get; set; } = Array.Empty<string>();
}
