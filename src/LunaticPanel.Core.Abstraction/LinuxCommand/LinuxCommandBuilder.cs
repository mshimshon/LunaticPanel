using LunaticPanel.Core.Utils.Abstraction.Logging;

namespace LunaticPanel.Core.Utils.Abstraction.LinuxCommand;

public sealed record LinuxCommandBuilder(string Command) : ILinuxCommandBuilderOptions
{


    public IReadOnlyCollection<LinuxSubCommandDescriptor>? SubCommands { get; init; }
    public bool BashFile { get; init; }
    public event Func<string, Task>? OnStantardOutput;
    public event Func<string, Task>? OnErrorOutput;
    public bool AutoCleanConsoleStream { get; init; }
    public event Func<int, Task<string>>? ThrowNonZeroExitCode;
    public bool Sudo { get; init; }
    public bool PerserveEnvironmentVariable { get; init; }
    public string? RunAs { get; init; }
    public string? WorkingDirectory { get; init; }
    public ICrazyReport? CrazyReportOverride { get; init; }
    public override string ToString()
    {
        bool runWithSpecificUser = RunAs != default;
        string preservedEnvironmentVariable = PerserveEnvironmentVariable ? "-E" : "";

        if (Sudo)
        {
            if (runWithSpecificUser) return $"sudo -u \"{RunAs}\" {preservedEnvironmentVariable} -- {BuildCommandsIntoLine()}";
            return $"sudo {preservedEnvironmentVariable} -- {BuildCommandsIntoLine()}";
        }
        if (runWithSpecificUser) return $"runuser -u \"{RunAs}\" {preservedEnvironmentVariable} -- bash -lc '{BuildCommandsIntoLine()}'";
        // runuser -u USERNAME -- COMMAND

        return $"{BuildCommandsIntoLine()}";
    }

    private string BuildCommandsIntoLine()
    {
        string inlineCommands = Command;
        if (SubCommands != default && SubCommands.Count > 0)
            inlineCommands += " " + string.Join(' ', SubCommands.Select(ProcessSubCommandsToString));

        return inlineCommands;
    }
    private string ProcessSubCommandsToString(LinuxSubCommandDescriptor d)
    {
        var toStr = Sudo ? d with { Command = $"sudo {d.Command}" } : d;
        return toStr.ToString();
    }

    public Task StandardOuputSpread(string line) => OnStantardOutput?.Invoke(line) ?? Task.CompletedTask;
    public Task ErrorOutputSpread(string line) => OnErrorOutput?.Invoke(line) ?? Task.CompletedTask;
    public Task NonZeroExitCodeSpread(int code) => ThrowNonZeroExitCode?.Invoke(code) ?? Task.CompletedTask;

}

