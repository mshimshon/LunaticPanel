using LunaticPanel.Core.Abstraction.Exceptions;
using LunaticPanel.Core.Abstraction.Tools;
using LunaticPanel.Core.Abstraction.Widgets;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using LunaticPanel.PackageManager.Application.Mediator.Queries;
using LunaticPanel.PackageManager.Application.Payloads;
using LunaticPanel.PackageManager.Components.ViewModels;
using LunaticPanel.PackageManager.Keys;
using LunaticPanel.PackageManager.Pulses.Actions;
using LunaticPanel.PackageManager.Pulses.States;
using MaksimShimshon.Mediator;
using NuGet.Versioning;
using StatePulse.Net;

namespace LunaticPanel.PackageManager.Components;

internal class PackageSearchCardViewModel : WidgetViewModelBase, IPackageSearchCardViewModel
{
    private readonly IStatePulse _statePulse;
    private readonly IMediator _mediator;
    private readonly ICrazyReport<PackageSearchCardViewModel> _crazyReport;

    public PackageManagerDiskState ManagerState => _statePulse.StateOf<PackageManagerDiskState>(() => this, UpdateChanges);


    public PackageManifestPayload Data { get; set; } = default!;
    public bool IsInstalled { get; set; }
    public bool IsPendingUpdate { get; set; }
    public bool IsDeleted { get; set; }
    private readonly NuGetVersion _panelVersion;
    public PackageSearchCardViewModel(IStatePulse statePulse, IMediator mediator, IPanelControl panelControl, ICrazyReport<PackageSearchCardViewModel> crazyReport)
    {
        _statePulse = statePulse;
        _mediator = mediator;
        _crazyReport = crazyReport;
        _crazyReport.SetModule(LPPackageManagerKeys.MODULE_NAME);
        _panelVersion = NuGetVersion.Parse(panelControl.PanelVersion);
    }

    protected override void OnViewModelBeforeRender()
    {
        IsInstalled = ManagerState.Installed.Any(p => p.Info.PackageId == Data.Id);
        IsPendingUpdate = ManagerState.PendingUpdates.Any(p => p.Info.PackageId == Data.Id);
        IsDeleted = ManagerState.PendingDelete.Any(p => p.Info.PackageId == Data.Id);
    }
    public async Task InstallAsync() => await FailSafeExecutionAsync(InstallProcessAsync);
    public async Task InstallProcessAsync()
    {
        // TODO: Implement two stage Download, Then Install from Cache.
        try
        {
            IsLoading = true;
            var result = await _mediator.ExecuteAsync(new GetPackagesLatestVersionQuery([Data.Id], _panelVersion));
            if (result.Count <= 0)
                throw new HostCodedException("NotFound", "Cannot find package.");
            var target = result.First();
            await _statePulse.Dispatcher.Prepare<InstallPackageAction>()
                .With(p => p.Target, target)
                .DispatchAsync();
        }
        catch (Exception ex)
        {
            _crazyReport.ReportErrorException(ex.Message, ex);
            throw;
        }
        finally
        {
            IsLoading = false;

        }

    }
}
