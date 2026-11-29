using System;

namespace LunaticPanel.PackageManager.Hooks.Payloads;

internal sealed record PanelUpdateStatusPayload
{
    public string? FoundVersion { get; set; }
    public string? DownloadedVersion { get; set; }
    public string? StagedVersion { get; set; }
    public DateTime? BlockedByFendOffUntil { get; set; }
    public string[] MissingFromUpgradeCache { get; set; } = Array.Empty<string>();
}
