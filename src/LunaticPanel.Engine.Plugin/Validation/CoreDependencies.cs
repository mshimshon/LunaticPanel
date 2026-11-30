namespace LunaticPanel.Engine.Plugin.Validation;

public static class CoreDependencies
{
    public static string[] OptionalCoreAssemblies { get; } =
    {
        "LunaticPanel.Engine.Plugin"
    };

    public static string[] RequiredCoreAssemblies { get; } = {
        "LunaticPanel.Core.Abstraction",
        "LunaticPanel.Core"
    };
}
