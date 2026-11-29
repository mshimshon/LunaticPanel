using LunaticPanel.Core.Abstraction.Widgets;
using LunaticPanel.PackageManager.Pulses.States;
using NuGet.Versioning;
using System;

namespace LunaticPanel.PackageManager.Components.ViewModels;

public interface IPanelUpdateInformationViewModel : IWidgetViewModel
{
    PanelUpdateState PanelUpdateState { get; }
    NuGetVersion? Version { get; }
    bool HasUpdateAvailable { get; }
    bool HasDownloaded { get; }
    bool HasStaged { get; }
    IEnumerable<string>? MissingPlugins { get; }
    bool HasPendingPlugins { get; }
    DateTime? FendOffUntil { get; }
    string? FendOffCountdown { get; }
}
