using LunaticPanel.Core.Utils.Abstraction.Logging;
using System.Text;

namespace LunaticPanel.Core.Utils.Abstraction.LinuxCommand;

public sealed record LinuxCommandBuilder(string Command) : ILinuxCommandBuilderOptions
{


    public IReadOnlyCollection<LinuxSubCommandDescriptor>? SubCommands { get; init; }
    public bool BashFile { get; init; }
    public event Func<string, Task>? OnStandardOutput;
    public event Func<string, Task>? OnErrorOutput;
    public bool AutoCleanConsoleStream { get; init; }
    public event Func<int, Task<string>>? ThrowNonZeroExitCode;
    public bool PipeFail { get; init; }
    public bool Sudo { get; init; }
    public bool PreserveEnvironmentVariable { get; init; }
    public string? RunAs { get; init; }
    public string? WorkingDirectory { get; init; }
    public ICrazyReport? CrazyReportOverride { get; init; }
    public override string ToString()
    {
        bool runWithSpecificUser = RunAs != default;
        string sudoPreserveEnvironment = PreserveEnvironmentVariable ? "-E" : "";
        string noSudoPreserveEnvironment = PreserveEnvironmentVariable ? "-p" : "";
        string cmd = BuildCommandsIntoLine();
        string cmd64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(cmd));

        if (Sudo)
        {
            if (runWithSpecificUser) return $"sudo -u \"{RunAs}\" {sudoPreserveEnvironment} -- bash -lc 'echo {cmd64} | base64 -d | bash -l'";
            return $"sudo {sudoPreserveEnvironment} -- bash -lc 'echo {cmd64} | base64 -d | bash -l'";
        }
        if (runWithSpecificUser) return $"runuser -u \"{RunAs}\" {noSudoPreserveEnvironment} -- bash -lc 'echo {cmd64} | base64 -d | bash -l'";

        return $"bash -lc 'echo {cmd64} | base64 -d | bash -l'";
    }

    private string BuildCommandsIntoLine()
    {

        string inlineCommands = Command;
        if (PipeFail)
            inlineCommands = $"set -eo pipefail; {inlineCommands}";
        if (SubCommands != default && SubCommands.Count > 0)
            inlineCommands += " " + string.Join(' ', SubCommands.Select(ProcessSubCommandsToString));

        return inlineCommands;
    }
    private string ProcessSubCommandsToString(LinuxSubCommandDescriptor d)
    {
        var toStr = Sudo ? d with { Command = $"sudo {d.Command}" } : d;
        return toStr.ToString();
    }

    public Task StandardOuputSpread(string line) => OnStandardOutput?.Invoke(line) ?? Task.CompletedTask;
    public Task ErrorOutputSpread(string line) => OnErrorOutput?.Invoke(line) ?? Task.CompletedTask;
    public Task NonZeroExitCodeSpread(int code) => ThrowNonZeroExitCode?.Invoke(code) ?? Task.CompletedTask;

}

