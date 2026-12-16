using LunaticPanel.Core.Utils.Abstraction.Logging;
using System.Text;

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
        string sudoPreserveEnvironment = PerserveEnvironmentVariable ? "-E" : "";
        string noSudoPreserveEnvironment = PerserveEnvironmentVariable ? "-p" : "";
        string cmd = BuildCommandsIntoLine();
        string cmd64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(cmd));
        if (Sudo)
        {
            if (runWithSpecificUser) return $"sudo -u \"{RunAs}\" {sudoPreserveEnvironment} -- bash -l <(echo {cmd64} | base64 -d)";
            return $"sudo {sudoPreserveEnvironment} -- bash -l <(echo {cmd64} | base64 -d)";
        }
        if (runWithSpecificUser) return $"runuser -u \"{RunAs}\" {noSudoPreserveEnvironment} -- bash -l <(echo {cmd64} | base64 -d)";
        // runuser -u USERNAME -- COMMAND

        return $"bash -l <(echo {cmd64} | base64 -d)";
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

