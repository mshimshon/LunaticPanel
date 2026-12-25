using LunaticPanel.Core.Utils.LinuxCommand;
using LunaticPanel.Core.Utils.Abstraction.LinuxCommand;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using System.Runtime.CompilerServices;

namespace LunaticPanel.Core.Utils.LinuxCommand;


public class LinuxCommandRunner : ILinuxCommand
{
    private readonly string _tmpPath;
    private readonly string _bash;

    public LinuxCommandRunner()
    {
        _bash = Path.Combine("/", "bin", "bash");
        _tmpPath = Path.Combine("/", "tmp", "lunaticpanel", "linuxcommands");
        if (!Directory.Exists(_tmpPath))
            if (OperatingSystem.IsLinux())
            {
                var perm755 = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                    UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                    UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
                Directory.CreateDirectory(_tmpPath, perm755);
            }
    }

    public async Task<ILinuxCommandResult> RunCommand(LinuxCommandBuilder builder, CancellationToken ct = default, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown")
    {
        var spawn = new LinuxCommandSpawn(builder, lineNo, file, method);
        return await spawn.RunCommandAsync(ct);
    }

}
