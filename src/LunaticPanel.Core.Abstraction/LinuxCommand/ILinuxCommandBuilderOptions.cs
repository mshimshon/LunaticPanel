using LunaticPanel.Core.Utils.Abstraction.Logging;

namespace LunaticPanel.Core.Utils.Abstraction.LinuxCommand;

public interface ILinuxCommandBuilderOptions
{
    bool BashFile { get; }
    event Func<string, Task>? OnStantardOutput;
    Task StandardOuputSpread(string line);
    event Func<string, Task>? OnErrorOutput;
    Task ErrorOutputSpread(string line);
    bool AutoCleanConsoleStream { get; }
    bool Sudo { get; }
    bool PerserveEnvironmentVariable { get; }
    string? RunAs { get; }
    string? WorkingDirectory { get; }
    ICrazyReport? CrazyReportOverride { get; }
    event Func<int, Task<string>>? ThrowNonZeroExitCode;
    Task NonZeroExitCodeSpread(int code);


}
