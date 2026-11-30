namespace LunaticPanel.Core.PluginValidator;

public static class CoreDependencies
{
    public static string[] OptionalCoreAssemblies { get; } = {
    };

    public static string[] RequiredCoreAssemblies { get; } = {
        "LunaticPanel.Core.Abstraction",
        "LunaticPanel.Core"
    };
}
