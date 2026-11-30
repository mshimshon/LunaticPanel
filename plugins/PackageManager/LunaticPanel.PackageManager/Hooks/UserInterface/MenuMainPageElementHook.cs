using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Abstraction.Messaging.EngineBus;
using LunaticPanel.Engine.Keys.UI;
using LunaticPanel.PackageManager.Shared;

namespace LunaticPanel.PackageManager.Hooks.UserInterface;

[EngineBusKey(MainMenuKeys.UI.GET_ELEMENTS)]
public class MenuMainPageElementHook : IEngineBusHandler
{

    public Task<EngineBusResponse> HandleAsync(IEngineBusMessage engineBusMessage)
        => engineBusMessage.ReplyWithTypeOf<Menu>();
}
