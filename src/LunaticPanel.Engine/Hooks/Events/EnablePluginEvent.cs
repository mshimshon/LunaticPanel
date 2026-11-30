using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Abstraction.Messaging.Common;
using LunaticPanel.Core.Abstraction.Messaging.EventBus;
using LunaticPanel.Core.Extensions;
using LunaticPanel.Engine.Infrastructure.Interfaces;
using LunaticPanel.Engine.Keys.System;

namespace LunaticPanel.Engine.Hooks.Events;

[EventBusKey(PluginKeys.Events.ENABLE_PLUGIN, ServiceLifetime = EBusLifetime.Scoped)]
internal class EnablePluginEvent : IEventBusHandler
{
    private readonly IBootstrapFileController _bootstrapFileController;
    private readonly IEventBus _eventBus;

    public EnablePluginEvent(IBootstrapFileController bootstrapFileController, IEventBus eventBus)
    {
        _bootstrapFileController = bootstrapFileController;
        _eventBus = eventBus;
    }
    public async Task HandleAsync(IEventBusMessage evt)
    {
        string id = await evt.ReadAs<string>();
        Console.WriteLine($"Enable Plugin => {id}");
        await _bootstrapFileController.EnablePlugin(id);
        await _eventBus.PublishDataAsync(PluginKeys.Events.ON_PLUGIN_ENABLED, id);
    }
}
