using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Abstraction.Messaging.EventBus;
using LunaticPanel.Core.Abstraction.Widgets;
using LunaticPanel.Engine.Infrastructure.Implementations;
using LunaticPanel.Engine.Keys.UI;
using Microsoft.AspNetCore.Components;
namespace LunaticPanel.Engine.Layout;

public partial class MainLayout : LayoutComponentBase, IAsyncDisposable
{
    private readonly Guid _id = Guid.NewGuid();
    [Inject] private IServiceProvider ServiceProvider { get; set; } = default!;
    [Inject] private CircuitRegistry CircuitRegistry { get; set; } = default!;
    private IEventBus EventBus { get; set; } = default!;
    [Inject] private MainLayoutViewModel ViewModel { get; set; } = default!;
    [Inject] private IWidgetComponentLifecycle WidgetComponentLifecycle { get; set; } = default!;
    private bool _readyToRender = false;
    private Task ShouldUpdate() => InvokeAsync(StateHasChanged);
    protected override void OnInitialized()
    {
        ViewModel.SpreadChanges += ShouldUpdate;
        WidgetComponentLifecycle.BringComponentAlive();
    }
    protected override void OnParametersSet()
    {
    }
    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            CircuitRegistry.SelfCircuitRegistration(_id, this);
            EventBus = ServiceProvider.GetRequiredService<IEventBus>();
            _ = EventBus.PublishDatalessAsync(DashboardKeys.Events.ON_FIRST_RENDER);
            _readyToRender = true;
            InvokeAsync(StateHasChanged);
        }
    }

    public ValueTask DisposeAsync()
    {
        ViewModel.SpreadChanges -= ShouldUpdate;
        WidgetComponentLifecycle.KillComponent();

        return ValueTask.CompletedTask;
    }
}
