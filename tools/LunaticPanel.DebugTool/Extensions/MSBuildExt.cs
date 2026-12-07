using LunaticPanel.Core.Abstraction.Extensions;
using NuGet.Versioning;

namespace LunaticPanel.DebugTool.Extensions;

internal static class MSBuildExt
{
    public static async Task InstallDotnetAsync(string deployName, CancellationToken ct = default)
    {
        await SubsystemExt.RunAsync(deployName, "apt update -y || exit 1");
        await SubsystemExt.RunAsync(deployName, "apt-get install -y wget tar ca-certificates libicu-dev || exit 1");
        await SubsystemExt.RunAsync(deployName, "wget https://dot.net/v1/dotnet-install.sh -O /tmp/dotnet-install.sh || exit 1");
        await SubsystemExt.RunAsync(deployName, "chmod +x /tmp/dotnet-install.sh || exit 1");
        await SubsystemExt.RunAsync(deployName, "/tmp/dotnet-install.sh --channel 10.0 --runtime aspnetcore --install-dir /usr/share/dotnet || exit 1");
        await SubsystemExt.RunAsync(deployName, "ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet || exit 1");
        await SubsystemExt.RunAsync(deployName, "dotnet --list-runtimes || exit 1");
    }

    public static async Task PublishProjectAsync(string project, string output, bool selfContained, NuGetVersion? version)
    {
        Console.Out.WriteLine($"PublishProjectAsync ");
        Console.Out.WriteLine($"Publishing '{project}'");
        string filename = Path.GetFileNameWithoutExtension(project);
        var cliPublishTmp = Pathf.CombineReady(output, "publish");
        Console.Out.WriteLine($"Temp Publish At '{cliPublishTmp}'");
        var cliProjectOutput = Pathf.Combine(cliPublishTmp, filename);
        Console.Out.WriteLine($"Temp Publish Target At '{cliProjectOutput}'");
        if (Directory.Exists(cliProjectOutput))
            Directory.Delete(cliProjectOutput, true);
        string cmd = $"publish \"{project}\" -c Debug -r linux-x64 {(selfContained ? "--self-contained true" : "")} -o \"{cliProjectOutput}\" /p:Optimize=false /p:Configuration=Debug /p:DebugType=portable /p:CopyOutputSymbolsToPublishDirectory=true ";
        if (version != default)
            cmd += $"/p:InformationalVersion={version} /p:Version={version} /p:FileVersion={version.Version.ToString(3)} /p:AssemblyVersion={version.Major}.0.0";


        Console.Out.WriteLine($"dotnet {cmd}");

        await ProcessExt.RunProcessAsync("dotnet", cmd);
    }

    public static async Task BuildProjectAsync(string project, string output)
    {
        Console.Out.WriteLine($"BuildProjectAsync ");
        Console.Out.WriteLine($"Building '{project}'");
        string filename = Path.GetFileNameWithoutExtension(project);
        var cliPublishTmp = Pathf.CombineReady(output, "build");
        Console.Out.WriteLine($"Temp Build At '{cliPublishTmp}'");
        var cliProjectOutput = Pathf.Combine(cliPublishTmp, filename);
        Console.Out.WriteLine($"Temp Build Target At '{cliProjectOutput}'");
        if (Directory.Exists(cliProjectOutput))
            Directory.Delete(cliProjectOutput, true);
        string cmd = $"build \"{project}\" -c Debug -o \"{cliProjectOutput}\" /p:RuntimeIdentifier=linux-x64 /p:Optimize=false /p:Configuration=Debug  /p:CopyLocalLockFileAssemblies=true /p:DebugType=portable /p:CopyOutputSymbolsToPublishDirectory=true ";
        Console.Out.WriteLine($"dotnet {cmd}");

        await ProcessExt.RunProcessAsync("dotnet", cmd);
    }


}
