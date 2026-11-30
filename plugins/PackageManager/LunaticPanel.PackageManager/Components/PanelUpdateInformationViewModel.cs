using LunaticPanel.Core.Abstraction.Widgets;
using LunaticPanel.PackageManager.Components.ViewModels;
using LunaticPanel.PackageManager.Pulses.States;
using NuGet.Versioning;
using StatePulse.Net;
using System;

namespace LunaticPanel.PackageManager.Components;

public class PanelUpdateInformationViewModel : WidgetViewModelBase, IPanelUpdateInformationViewModel
{
    private readonly IStatePulse _statePulse;
    public PanelUpdateState PanelUpdateState => _statePulse.Dispatcher.GetState<PanelUpdateState>();
    public IEnumerable<string>? MissingPlugins => PanelUpdateState.MissingPlugins;
    public bool HasPendingPlugins { get; set; }
    public NuGetVersion? UpdateFound => PanelUpdateState.AvailableVersion;
    public DateTime? FendOffUntil => PanelUpdateState.FendOffPending;
    public string? FendOffCountdown { get; set; }
    public NuGetVersion? StagedVersion => PanelUpdateState.StagedVersion;
    public NuGetVersion? DownloadedVersion => PanelUpdateState.DownloadedVersion;
    public bool HasUpdateAvailable => HasFoundUpdate || HasDownloaded || HasStaged;
    public bool HasDownloaded => DownloadedVersion != default;
    public bool HasStaged => StagedVersion != default;
    public bool HasFoundUpdate => UpdateFound != default;
    public NuGetVersion? Version => UpdateFound ?? StagedVersion ?? DownloadedVersion;

    public PanelUpdateInformationViewModel(IStatePulse statePulse)
    {
        _statePulse = statePulse;
    }

    protected override void OnViewModelBeforeRender()
    {
        HasPendingPlugins = MissingPlugins?.Count() > 0;
        CalculateFendOff();

    }


    private void CalculateFendOff()
    {
        FendOffCountdown = default;
        if (FendOffUntil == default) return;
        TimeSpan remaining = FendOffUntil!.Value - DateTime.UtcNow;
        if (remaining.TotalDays <= 1)
        {
            FendOffCountdown = "Today";
        }
        else if (remaining.TotalDays > 30)
        {
            FendOffCountdown = $"{(int)(remaining.TotalDays / 30)} Month(s)";
        }
        else if (remaining.TotalDays > 7)
        {
            FendOffCountdown = $"{(int)(remaining.TotalDays / 7)} Week(s)";
        }
        else
        {
            FendOffCountdown = $"{remaining.Days} Day(s)";
        }
    }
}
