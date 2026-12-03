using System.Diagnostics;
using System.Text;
using CliWrap;
using CliWrap.Buffered;

namespace LunaticPanel.DebugTool.Extensions;

internal static class ProcessExt
{
    public static async Task<string> RunProcessAsync(string fileName, string arguments)
    {
        Console.WriteLine($"Running Process {fileName} {arguments}");
        var stdoutBuilder = new StringBuilder();
        var stderrBuilder = new StringBuilder();

        await Cli.Wrap(fileName)
            .WithArguments(arguments)
            .WithStandardOutputPipe(PipeTarget.ToDelegate(line =>
            {
                stdoutBuilder.AppendLine(line);
                Console.WriteLine(line);
            }))
            .WithStandardErrorPipe(PipeTarget.ToDelegate(line =>
            {
                stderrBuilder.AppendLine(line);
                Console.Error.WriteLine(line);
            }))
            .ExecuteAsync();
        return stdoutBuilder.ToString();
    }
}
