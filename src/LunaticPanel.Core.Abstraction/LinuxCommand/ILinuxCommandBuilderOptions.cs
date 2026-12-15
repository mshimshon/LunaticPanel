using LunaticPanel.Core.Utils.Abstraction.Logging;

namespace LunaticPanel.Core.Utils.Abstraction.LinuxCommand;

public interface ILinuxCommandBuilderOptions
{
    bool BashFile { get; }
    event Func<string, Task>? OnStantardOutput;
    event Func<string, Task>? OnErrorOutput;
    bool AutoCleanConsoleStream { get; }
    bool Sudo { get; }
    bool PerserveEnvironmentVariable { get; }
    string? RunAs { get; }
    string? WorkingDirectory { get; }
    ICrazyReport? CrazyReportOverride { get; }
    Func<int, Task<string>>? ThrowNonZeroExitCode { get; }
}
