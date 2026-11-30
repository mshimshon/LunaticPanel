using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Abstraction.Messaging.EventScheduledBus;
using LunaticPanel.Core.Abstraction.Tools;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using LunaticPanel.PackageManager.Application.Mediator.Commands;
using LunaticPanel.PackageManager.Application.Mediator.Queries;
using LunaticPanel.PackageManager.Keys;
using LunaticPanel.PackageManager.Pulses.Actions;
using LunaticPanel.PackageManager.Pulses.States;
using MaksimShimshon.Mediator;
using StatePulse.Net;

namespace LunaticPanel.PackageManager.Hooks.Events.Scheduled;

[EventScheduledBusKey(LPPackageManagerKeys.Event.Scheduled.PACKAGE_UPDATE_SCHEDULE, 0, 30, RunAtStartup = true)]
internal class PackageUpdateScheduled : IEventScheduledBusHandler
{
    private readonly IStateAccessor<PackageUpdateScheduleState> _packageUpdateScheduleStateAccess;
    private readonly IDispatcher _dispatcher;
    private readonly ICrazyReport<PackageUpdateScheduled> _crazyReport;
    private readonly IStateAccessor<PackageUpdateState> _packageUpdateState;
    private readonly IHostControl _hostControl;
    private readonly IMediator _mediator;

    private static bool _isExecuting = false;
    private static readonly Lock _lock = new Lock();
    public PackageUpdateScheduled(IStateAccessor<PackageUpdateScheduleState> packageUpdateScheduleStateAccess,
        IDispatcher dispatcher, ICrazyReport<PackageUpdateScheduled> crazyReport,
        IStateAccessor<PackageUpdateState> packageUpdateState, IHostControl hostControl, IMediator mediator)
    {
        // PackageUpdateState
        _packageUpdateScheduleStateAccess = packageUpdateScheduleStateAccess;
        _dispatcher = dispatcher;
        _crazyReport = crazyReport;
        _packageUpdateState = packageUpdateState;
        _hostControl = hostControl;
        _mediator = mediator;

        _crazyReport.SetModule("Scheduler");
    }
    public EventScheduledBusMessageData DueToExecute(IEventScheduledBusMessage msg, CancellationToken ct = default)
    {
        var result = msg.ReplyWithAction(Exec);
        if (_packageUpdateState.State.IsLoading)
            result.SkipExecution().NextTiming(0, 0, _packageUpdateScheduleStateAccess.State.Configuration.UpdateRunnerActiveFrequencySeconds);
        else
            result.NextTiming(0, 0, _packageUpdateScheduleStateAccess.State.Configuration.UpdateRunnerInactiveFrequencySeconds);
        return result;
    }

    public async Task Exec(CancellationToken ct = default)
    {
        lock (_lock)
        {
            if (_isExecuting) return;
            _isExecuting = true;
        }

        try
        {
            var panelPendingVersion = _dispatcher.GetState<PanelUpdateState>().DownloadedVersion;
            var panelPluginBlockingUpgrade = _dispatcher.GetState<PanelUpdateState>().MissingPlugins.ToList();
            var hasPendingPluginUpdate = _dispatcher.GetState<PackageManagerDiskState>().PendingUpdates.Count() > 0 || _dispatcher.GetState<PackageManagerDiskState>().PendingDelete.Count() > 0;
            if (panelPendingVersion == default)
            {
                await _dispatcher.Prepare<PeriodicCheckPackageUpdatesAction>().Await().DispatchAsync();
                var updates = _packageUpdateState.State.FoundUpdates.ToList();
                _crazyReport.Report("Package Update Found {0}", updates.Count);
                if (updates.Count <= 0) return;
                await _dispatcher.Prepare<AutoUpdatePackagesAction>().Await().DispatchAsync(ct);
                // Auto Reload
                if (_packageUpdateScheduleStateAccess.State.Configuration.AutoRestart)
                    await _hostControl.RestartAsync();
            }
            else if (!hasPendingPluginUpdate && panelPluginBlockingUpgrade.Count > 0)
            {
                await _mediator.ExecuteAsync(new DownloadPanelUpdatePackagesCommand(panelPluginBlockingUpgrade, panelPendingVersion), ct);
            }

        }
        catch (Exception ex)
        {
            _crazyReport.ReportErrorException(ex.Message, ex);
        }
        finally
        {
            lock (_lock)
            {
                _isExecuting = false;
            }
        }

    }
}
