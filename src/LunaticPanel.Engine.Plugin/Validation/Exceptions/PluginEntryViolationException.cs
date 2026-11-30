using LunaticPanel.Core.Abstraction.Exceptions;

namespace LunaticPanel.Engine.Plugin.Validation.Exceptions;

public sealed class PluginEntryViolationException : HostCodedException
{
    public PluginEntryViolationException(string message) :
        base(nameof(PluginEntryViolationException), message)
    {
    }
}
