using System.Runtime.CompilerServices;

namespace LunaticPanel.Core.Utils.Abstraction.LinuxCommand;

public interface ILinuxCommand
{
    Task<ILinuxCommandResult> RunCommand(LinuxCommandBuilder builder, CancellationToken ct = default, [CallerLineNumber] int lineNo = -1, [CallerFilePath] string file = "Object.ext", [CallerMemberName] string method = "Unknown");

}

