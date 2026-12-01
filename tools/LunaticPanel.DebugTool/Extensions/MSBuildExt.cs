using NuGet.Versioning;

namespace LunaticPanel.DebugTool.Extensions;

internal static class MSBuildExt
{
    public static async Task PublishProjectAsync(string project, bool selfContained, NuGetVersion? version)
    {
        Console.Out.WriteLine($"PublishProjectAsync ");
        Console.Out.WriteLine($"Publishing '{project}'");
        string filename = Path.GetFileNameWithoutExtension(project);
        var tmp = Path.GetTempPath();
        var cliTmp = Path.Combine(tmp, "lpcli", "temp");
        var cliPublishTmp = Path.Combine(cliTmp, "publish");
        Console.Out.WriteLine($"Temp Publish At '{cliPublishTmp}'");
        if (!Directory.Exists(cliPublishTmp))
            Directory.CreateDirectory(cliPublishTmp);
        var cliProjectOutput = Path.Combine(cliPublishTmp, filename);
        Console.Out.WriteLine($"Temp Publish Target At '{cliProjectOutput}'");
        if (Directory.Exists(cliProjectOutput))
            Directory.Delete(cliProjectOutput, true);
        string cmd = $"publish \"{project}\" -c Debug -r linux-x64 {(selfContained ? "--self-contained true" : "")} -o \"{cliProjectOutput}\" /p:Optimize=false /p:Configuration=Debug /p:DebugType=portable /p:CopyOutputSymbolsToPublishDirectory=true ";
        if (version != default)
            cmd += $"/p:InformationalVersion={version} /p:Version={version} /p:FileVersion={version.Version.ToString(3)} /p:AssemblyVersion={version.Major}.0.0";


        Console.Out.WriteLine($"dotnet {cmd}");

        await ProcessExt.RunProcessAsync("dotnet", cmd);
    }

    public static async Task BuildProjectAsync(string project)
    {
        Console.Out.WriteLine($"BuildProjectAsync ");
        Console.Out.WriteLine($"Building '{project}'");
        string filename = Path.GetFileNameWithoutExtension(project);
        var tmp = Path.GetTempPath();
        var cliTmp = Path.Combine(tmp, "lpcli", "temp");
        var cliPublishTmp = Path.Combine(cliTmp, "build");
        Console.Out.WriteLine($"Temp Build At '{cliPublishTmp}'");
        if (!Directory.Exists(cliPublishTmp))
            Directory.CreateDirectory(cliPublishTmp);
        var cliProjectOutput = Path.Combine(cliPublishTmp, filename);
        Console.Out.WriteLine($"Temp Build Target At '{cliProjectOutput}'");
        if (Directory.Exists(cliProjectOutput))
            Directory.Delete(cliProjectOutput, true);
        string cmd = $"build \"{project}\" -c Debug -o \"{cliProjectOutput}\" /p:RuntimeIdentifier=linux-x64 /p:Optimize=false /p:Configuration=Debug  /p:CopyLocalLockFileAssemblies=true /p:DebugType=portable /p:CopyOutputSymbolsToPublishDirectory=true ";
        Console.Out.WriteLine($"dotnet {cmd}");

        await ProcessExt.RunProcessAsync("dotnet", cmd);
    }


}
