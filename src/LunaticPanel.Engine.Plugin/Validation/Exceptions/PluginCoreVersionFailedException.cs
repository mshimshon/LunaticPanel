using LunaticPanel.Core.Abstraction.Exceptions;

namespace LunaticPanel.Engine.Plugin.Validation.Exceptions;

public sealed class PluginCoreVersionFailedException : HostCodedException
{
    public PluginCoreVersionFailedException(string message) :
        base(nameof(PluginCoreVersionFailedException), message)
    {
    }
}
