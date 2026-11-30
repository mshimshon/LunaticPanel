using LunaticPanel.Core.Abstraction.Widgets;
using LunaticPanel.PackageManager.Application.Payloads;
using LunaticPanel.PackageManager.Application.Payloads.Enums;
using LunaticPanel.PackageManager.Pulses.States;

namespace LunaticPanel.PackageManager.Components.ViewModels;

public interface IPackageInstalledCardViewModel : IWidgetViewModel
{
    PackagePayload Data { get; internal set; }
    PackageUpdateState PackageUpdate { get; }
    PackageManagerDiskState ManagerState { get; }
    PackageUpdateScheduleState UpdateScheduleState { get; }
    PackageManagerDiskEditorState ManagerEditorState { get; }
    PackagePayload? ScheduledUpdate { get; }
    PackagePayload? ScheduledDelete { get; }
    PackagePayload? ScheduledRollback { get; }
    PackageManifestPayload? AvailableUpdate { get; }
    PackagePayload? AvailableRollback { get; }
    bool CanScheduleUpdate { get; }
    bool HasUpdateScheduled { get; }
    bool HasDeleteScheduled { get; }
    bool CanScheduleRollback { get; }
    bool HasRollbackScheduled { get; }
    bool CanDelete { get; }
    bool HasUpdateAvailable { get; }
    bool IsPreInstalled { get; }
    bool IsAlreadyInstalled { get; }
    bool HasAvailableRollback { get; }
    bool RestartIsRequired { get; }
    bool CanEnable { get; }
    bool CanDisable { get; }
    PackageStatePayload State { get; }
    PackageStatePayload? PendingStateRestart { get; }
    Task Restart();
    Task Enable();
    Task Disable();
    Task UpdateAsync();
    Task DeleteAsync();
    // Task CancelDeleteAsync();
}
