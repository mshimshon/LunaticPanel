using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using LunaticPanel.DebugTool.Extensions;
using LunaticPanel.DebugTool.Payloads;
using NuGet.Versioning;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static LunaticPanel.DebugTool.Extensions.MSBuildExt;
using static LunaticPanel.DebugTool.Extensions.SubsystemExt;
namespace LunaticPanel.DebugTool.Services;

internal sealed class DeploymentService
{

    private readonly string _operatingSystemImgFile;
    private readonly string _serviceInstalledFile;
    private readonly string _wslDataFolder;
    private string DeployEnvironmentName => Configuration.EnvironmentName;
    private readonly string[] _systemDependencies = [
            "wget"
        ];

    private readonly string[] _officialPlugins = [
            "LunaticPanel.PackageManager"
        ];
    private readonly string _tempLocation;
    private bool _skipStep = false;
    private NuGetVersion? _targetPanel;
    public ConfigurationPayload Configuration { get; }
    public DeploymentService(ConfigurationPayload configuration)
    {
        Configuration = configuration;
        var tmp = Path.GetTempPath();
        _tempLocation = Pathf.Combine(tmp, "lpcli", Configuration.EnvironmentName);
        var snapLocation = Pathf.Combine(_tempLocation, "snapshots");
        var cliWSLDataTmp = Pathf.Combine(_tempLocation, "data");
        if (!Directory.Exists(cliWSLDataTmp))
            Directory.CreateDirectory(cliWSLDataTmp);
        _operatingSystemImgFile = Pathf.Combine(_tempLocation, "os_debian.tar.gz");
        _serviceInstalledFile = Pathf.Combine(_tempLocation, "os_debian_service.tar.gz");
        _wslDataFolder = cliWSLDataTmp;
        if (!string.IsNullOrWhiteSpace(Configuration.Snap))
        {
            var snapshotLocation = Pathf.Combine(snapLocation, $"{Configuration.Snap}.tar.gz");
            _skipStep = File.Exists(snapshotLocation);
            CrazyReportConsole.ReportInfo($"Snapshot Mode ({_skipStep}): {Configuration.Snap} ({snapshotLocation})");
        }
        if (Configuration.PanelVersion != default)
            _targetPanel = NuGetVersion.Parse(Configuration.PanelVersion);
    }

    public async Task CleanUp(bool soft, CancellationToken ct = default)
    {
        var tmp = Path.GetTempPath();
        CrazyReportConsole.ReportInfo($"Temp: {_tempLocation}");
        if (!soft)
        {
            bool deployExist = await WslDistroExists(DeployEnvironmentName);
            if (deployExist)
                await DestroyAsync(DeployEnvironmentName);
            if (Directory.Exists(_tempLocation))
                Directory.Delete(_tempLocation, true);
        }
        else
        {
            if (Directory.Exists(Pathf.Combine(_tempLocation, "archives")))
                Directory.Delete(Pathf.Combine(_tempLocation, "archives"), true);
            if (Directory.Exists(Pathf.Combine(_tempLocation, "build")))
                Directory.Delete(Pathf.Combine(_tempLocation, "build"), true);
            if (Directory.Exists(Pathf.Combine(_tempLocation, "lpkgs")))
                Directory.Delete(Pathf.Combine(_tempLocation, "lpkgs"), true);
            if (Directory.Exists(Pathf.Combine(_tempLocation, "lpkgs_unpack")))
                Directory.Delete(Pathf.Combine(_tempLocation, "lpkgs_unpack"), true);
            if (Directory.Exists(Pathf.Combine(_tempLocation, "publish")))
                Directory.Delete(Pathf.Combine(_tempLocation, "publish"), true);
            if (Directory.Exists(Pathf.Combine(_tempLocation, "systemd")))
                Directory.Delete(Pathf.Combine(_tempLocation, "systemd"), true);
            if (File.Exists(Pathf.Combine(_tempLocation, "bootstrap.json")))
                File.Delete(Pathf.Combine(_tempLocation, "bootstrap.json"));
        }



    }

    public async Task HotReloadAsync(CancellationToken ct = default)
    {
        if (!Configuration.SkipPanel && Configuration.PanelVersion == default)
            await GetOfficialTargetVersion(ct);

        bool lp_exist = await WslDistroExists(DeployEnvironmentName);
        if (!lp_exist)
        {
            CrazyReportConsole.ReportInfo("No WSL Instance Exist, Creating...");
            await DeployAsync(ct);
            return;
        }
        await StartAsync(DeployEnvironmentName);
        await StopServicesAsync(ct);
        if (!Configuration.SkipServiceRebuild)
            await BuildAndCopyServicesAsync(ct);

        CrazyReportConsole.ReportInfo("Clearing PreInstalled Plugin Folder.");
        await RunAsync(DeployEnvironmentName, "[ -d /var/lib/lunaticpanel/.plugins ] && rm -rf /var/lib/lunaticpanel/.plugins || true");
        await RunAsync(DeployEnvironmentName, "[ -d /srv/lunaticpanel/plugins ] && rm -R /srv/lunaticpanel/plugins || true");
        foreach (var plugin in Configuration.Compose.Plugins)
            await InstallPlugin(plugin, ct);

        await RestartServicesAsync(ct);
    }

    public async Task DeployAsync(CancellationToken ct = default)
    {
        if (!Configuration.SkipPanel && Configuration.PanelVersion == default)
            await GetOfficialTargetVersion(ct);

        bool isFresh = false;
        Console.Out.WriteLine("Checking Distro Availability");
        bool debianExist = await WslDistroExists("Debian");

        if (!_skipStep)
        {
            bool distroInstallRequired = !Configuration.SkipSubSystemRebuild || !File.Exists(_operatingSystemImgFile);

            if (Configuration.DebugMode)
            {
                CrazyReportConsole.Report($"Should Rebuild SubSystem? {Configuration.SkipSubSystemRebuild}");
                CrazyReportConsole.Report($"Is Distro Missing ? {!File.Exists(_operatingSystemImgFile)}");
            }
            if (debianExist && distroInstallRequired)
            {
                Console.Out.WriteLine("We require to destroy 'Debian' distro currently on your WSL.");
                Console.Out.WriteLine("Export it under another name or continue pressing Y/n");
                bool allowedDestroy = Configuration.NoInteraction ? true : false;
                if (!Configuration.NoInteraction)
                {
                    var key = Console.ReadKey(intercept: true);
                    allowedDestroy = key.Key == ConsoleKey.Y;
                }
                else
                    Console.Out.WriteLine("No Interaction mode activate Y is automatic.");

                if (allowedDestroy)
                    await DestroyAsync("Debian");
            }

            if (distroInstallRequired)
                isFresh = await InstallDistro();
            else
            {
                Console.Out.WriteLine($"Use Existing '{_operatingSystemImgFile}'.");
                bool deployExist = await WslDistroExists(DeployEnvironmentName);
                if (deployExist)
                {
                    await DestroyAsync(DeployEnvironmentName);
                }
            }

            if (Configuration.DebugMode)
            {
                CrazyReportConsole.Report($"Should Rebuild Services ? {Configuration.SkipServiceRebuild}");
                CrazyReportConsole.Report($"Is Distro Missing ? {!File.Exists(_serviceInstalledFile)}");
                CrazyReportConsole.Report($"Is Fresh Run ? {isFresh}");
            }

            bool serviceInstallRequired = !Configuration.SkipServiceRebuild || !File.Exists(_serviceInstalledFile) || isFresh;


            if (serviceInstallRequired)
                await InstallServicesAsync(ct);
            else
            {
                Console.Out.WriteLine($"Use Existing '{_serviceInstalledFile}'.");
                bool deployExist = await WslDistroExists(DeployEnvironmentName);
                if (deployExist)
                    await DestroyAsync(DeployEnvironmentName);

                await ImportAsync(DeployEnvironmentName, _wslDataFolder, _serviceInstalledFile);
            }
        }
        else
        {
            bool deployExist = await WslDistroExists(DeployEnvironmentName);
            if (deployExist)
                await DestroyAsync(DeployEnvironmentName);
            await ImportAsync(DeployEnvironmentName, _wslDataFolder, Pathf.CombineReadyFile([_tempLocation, "snapshots"], $"{Configuration.Snap}.tar.gz"));
        }

        await InstallPlugins(ct);
        await RunPostProcessing(ct);
        await ShudownAsync(DeployEnvironmentName);
        await StartAsync(DeployEnvironmentName);
        //foreach (var item in Configuration.Compose.Services)
        //    await RunAsync(_deployEnvironmentName, $"systemctl status {item.ServiceName} || true");

        await RunAsync(DeployEnvironmentName, $"cat /var/lib/lunaticpanel/config/bootstrap.json");
        await FinalizeDeployment();
    }
    private async Task RunPostProcessing(CancellationToken ct = default)
    {
        var tmp = Path.GetTempPath();
        var cliArchivesTmp = Pathf.Combine(_tempLocation, "archives");
        if (Directory.Exists(cliArchivesTmp))
            Directory.Delete(cliArchivesTmp, true);
        Directory.CreateDirectory(cliArchivesTmp);
        Configuration.PrintDebug($"[PostProcessing]::Starting (Searching Snapshot? {_skipStep}).");

        foreach (var pp in Configuration.Compose.PostProcessing)
        {

            NuGetVersion? ppVersion = pp.Version != default ? NuGetVersion.Parse(pp.Version) : default;
            string? finalizeFrom = string.Empty;
            string? targetTo = string.Empty;
            if (_skipStep && !string.IsNullOrWhiteSpace(pp.Snap) && pp.Snap == Configuration.Snap)
            {
                Configuration.PrintDebug($"[PostProcessing]::Snapshot Step Match, Stop Skipping.");
                _skipStep = false;
                continue;
            }
            else if (!_skipStep && !string.IsNullOrWhiteSpace(pp.Snap))
            {
                Configuration.PrintDebug($"[PostProcessing]::Snapshot Step Creating Snapshot.");
                await CreateSnapshot(pp.Snap, ct);
                continue;
            }
            else if (!string.IsNullOrWhiteSpace(pp.Command))
            {
                await RunAsync(DeployEnvironmentName, pp.Command!);
                continue;
            }
            else if (!string.IsNullOrWhiteSpace(pp.DotnetProject) && !string.IsNullOrWhiteSpace(pp.PublishTo))
            {
                Configuration.PrintDebug($"[PostProcessing]::Detected Dotnet Project to publish.");

                await PublishProjectAsync(pp.DotnetProject!, _tempLocation, true, ppVersion);
                string filename = Path.GetFileNameWithoutExtension(pp.DotnetProject);
                var cliPublishTmp = Pathf.Combine(_tempLocation, "publish");
                finalizeFrom = Pathf.Combine(cliPublishTmp, filename);
                targetTo = pp.PublishTo;
                Configuration.PrintDebug($"[PostProcessing]::'{finalizeFrom}' -> '{targetTo}'.");
            }
            else if (!string.IsNullOrWhiteSpace(pp.DotnetProject) && !string.IsNullOrWhiteSpace(pp.BuildTo))
            {
                Configuration.PrintDebug($"[PostProcessing]::Detected Dotnet Project to build.");
                await BuildProjectAsync(pp.DotnetProject!, _tempLocation);
                string filename = Path.GetFileNameWithoutExtension(pp.DotnetProject);
                var cliPublishTmp = Pathf.Combine(_tempLocation, "build");
                finalizeFrom = Pathf.Combine(cliPublishTmp, filename);
                targetTo = pp.BuildTo;
                Configuration.PrintDebug($"[PostProcessing]::'{finalizeFrom}' -> '{targetTo}'.");
            }
            else if (!string.IsNullOrWhiteSpace(pp.DotnetProject) && !string.IsNullOrWhiteSpace(pp.PluginPackTo))
            {
                Configuration.PrintDebug($"[PostProcessing]::Detected Dotnet Project to Pack as LPKG.");
                await PublishProjectAsync(pp.DotnetProject!, _tempLocation, false, ppVersion);
                string filename = Path.GetFileNameWithoutExtension(pp.DotnetProject);
                var cliPublishTmp = Pathf.Combine(_tempLocation, "publish");
                var buildLocation = Pathf.Combine(cliPublishTmp, filename);
                var cliLpkgTmp = Pathf.Combine(_tempLocation, "lpkgs");
                var item = await PackProjectAsync(pp.DotnetProject, ct);
                var lpkgFileLocation = Pathf.Combine(cliLpkgTmp, $"{item.Id}.{item.Version}.lpkg");
                finalizeFrom = lpkgFileLocation;
                if (pp.PluginPackTo.EndsWith(".lpkg"))
                    targetTo = pp.PluginPackTo;
                if (pp.PluginPackTo.EndsWith('/'))
                    targetTo = pp.PluginPackTo + $"{item.Id}.{item.Version}.lpkg";
                else
                    targetTo = pp.PluginPackTo + $"/{item.Id}.{item.Version}.lpkg";

                await CopyFileAsync(DeployEnvironmentName, finalizeFrom, targetTo);

                Configuration.PrintDebug($"[PostProcessing]::'{finalizeFrom}' -> '{targetTo}'.");
                continue;
            }
            else if (!string.IsNullOrWhiteSpace(pp.File) && !string.IsNullOrWhiteSpace(pp.FileTo))
            {
                Configuration.PrintDebug($"[PostProcessing]::Detected File to copy.");
                if (!File.Exists(pp.File))
                    throw new Exception($"'{pp.File}' not found.");
                finalizeFrom = pp.File;
                targetTo = pp.FileTo;
                Configuration.PrintDebug($"[PostProcessing]::'{finalizeFrom}' -> '{targetTo}'.");
            }
            else if (!string.IsNullOrWhiteSpace(pp.Folder) && !string.IsNullOrWhiteSpace(pp.FolderTo))
            {
                Configuration.PrintDebug($"[PostProcessing]::Detected folder to copy.");
                if (!Directory.Exists(pp.Folder))
                    throw new Exception($"'{pp.Folder}' not found.");
                finalizeFrom = pp.Folder;
                targetTo = pp.FolderTo;
                Configuration.PrintDebug($"[PostProcessing]::'{finalizeFrom}' -> '{targetTo}'.");
            }
            else
            {
                throw new Exception($"1: Invalid pp command {pp}");
            }
            if (string.IsNullOrWhiteSpace(targetTo) || string.IsNullOrWhiteSpace(finalizeFrom))
                throw new Exception($"2: Invalid pp command {pp}");

            if (!string.IsNullOrWhiteSpace(pp.Archive))
            {
                var tmpArchivePath = Path.GetTempFileName();
                if (File.Exists(finalizeFrom))
                    if (pp.Archive == "zip")
                        await ArchiveExt.CreateZipAsync(finalizeFrom, tmpArchivePath, ct);
                    else if (pp.Archive == "tar.gz")
                        await ArchiveExt.CreateFileTarGzAsync(finalizeFrom, tmpArchivePath, ct);
                    else throw new Exception($"{pp.Archive} not supported format.");
                else if (Directory.Exists(finalizeFrom))
                    if (pp.Archive == "zip")
                        await ArchiveExt.CreateZipFolderAsync(finalizeFrom, tmpArchivePath, ct);
                    else if (pp.Archive == "tar.gz")
                        await ArchiveExt.CreateFolderTarGzAsync(finalizeFrom, tmpArchivePath, ct);
                    else throw new Exception($"{pp.Archive} not supported format.");
                else
                    throw new Exception($"{finalizeFrom} does not exist.");
                await CopyFileAsync(DeployEnvironmentName, tmpArchivePath, targetTo);
                File.Delete(tmpArchivePath);
            }
            else if (File.Exists(finalizeFrom))
                await CopyFileAsync(DeployEnvironmentName, finalizeFrom, targetTo);
            else if (Directory.Exists(finalizeFrom))
                await CopyDirAsync(DeployEnvironmentName, finalizeFrom, targetTo);
            else
                throw new Exception($"3: Invalid pp command {pp}");

        }

    }
    private async Task<PackToolPluginManifestExternalPayload> InstallPlugin(PluginComposePayload plugin, CancellationToken ct = default)
    {
        NuGetVersion? pluginVersion = plugin.Version != default ? NuGetVersion.Parse(plugin.Version) : default;
        await PublishProjectAsync(plugin.DotnetProject!, _tempLocation, false, pluginVersion);
        var manifestTmp = await PackProjectAsync(plugin, ct);
        await InstallPluginInSubSystem(plugin, manifestTmp, ct);
        return manifestTmp;

    }
    private async Task InstallPlugins(CancellationToken ct = default)
    {
        List<JsonObject> bootstrapDefinition = new List<JsonObject>();
        bool containsSnapTarget = _skipStep && Configuration.Compose.Plugins.Any(p => !string.IsNullOrWhiteSpace(p.Snap) && p.Snap == Configuration.Snap);
        if (_skipStep && !containsSnapTarget) return;
        foreach (var plugin in Configuration.Compose.Plugins)
        {
            if (_skipStep && !string.IsNullOrWhiteSpace(plugin.Snap) && plugin.Snap == Configuration.Snap)
            {
                Configuration.PrintDebug($"[Plugin]::Snapshot Step Match Stop Skipping.");
                string bootstrapProgressFile = Pathf.Combine(_tempLocation, "snapshots", $"{plugin.Snap}_bootstrap.json");
                if (!File.Exists(bootstrapProgressFile))
                    throw new Exception($"'{bootstrapProgressFile}' does not exist run --hard-reset to fully clear cache.");
                bootstrapDefinition = JsonSerializer.Deserialize<List<JsonObject>>(File.ReadAllText(bootstrapProgressFile), JsonCommonExt.Options)!;

                _skipStep = false;
                continue;
            }
            else if (_skipStep)
            {
                Configuration.PrintDebug($"[Plugin]::{plugin.Id} Already into snapshot, skipping.");
                continue;
            }
            else if (!_skipStep && !string.IsNullOrWhiteSpace(plugin.Snap))
            {
                if (Configuration.HotReload)
                {
                    CrazyReportConsole.ReportWarning("Snapshots feature disabled when using fast --hot-reload");
                    continue;
                }
                Configuration.PrintDebug("[Plugin]::Snapshot Step Creating...");
                var bootstrapProgressFile = Pathf.Combine(_tempLocation, "snapshots", $"{plugin.Snap}_bootstrap.json");
                if (File.Exists(bootstrapProgressFile))
                    File.Delete(bootstrapProgressFile);
                File.WriteAllText(bootstrapProgressFile, JsonSerializer.Serialize(bootstrapDefinition, JsonCommonExt.Options));
                await CreateSnapshot(plugin.Snap, ct);

            }
            else if (!string.IsNullOrWhiteSpace(plugin.DotnetProject))
            {
                var manifestTmp = await InstallPlugin(plugin, ct);

                var def = BuildBootstrapManifestFrom(plugin, manifestTmp);
                bootstrapDefinition.Add(def);
            }

        }
        await BuildAndPublishBootstrap(bootstrapDefinition, ct);
    }
    private JsonObject BuildBootstrapManifestFrom(PluginComposePayload csproj, PackToolPluginManifestExternalPayload manifestExternalPayload)
    {
        string linuxFolder = manifestExternalPayload.Id.ToLower().Replace('.', '_');
        var identityNode = new JsonObject
        {
            ["PackageId"] = manifestExternalPayload.Id,
            ["PakageVersion"] = manifestExternalPayload.Version,
            ["DisplayName"] = manifestExternalPayload.Title
        };

        var lifecycleNode = new JsonObject
        {
            ["State"] = 4,
            ["StartupState"] = csproj.Enabled ? 1 : 0
        };

        // 2. Build the Entity parent container
        var entityNode = new JsonObject
        {
            ["Identity"] = identityNode,
            ["Lifecycle"] = lifecycleNode
        };

        // 3. Create the plugin list item entry
        var pluginEntry = new JsonObject
        {
            ["Entity"] = entityNode,
            ["PluginDir"] = $"/srv/lunaticpanel/plugins/{linuxFolder}"
        };
        return pluginEntry;
    }
    private async Task InstallPluginInSubSystem(PluginComposePayload csproj, PackToolPluginManifestExternalPayload manifestExternalPayload, CancellationToken ct = default)
    {
        string linuxFolder = manifestExternalPayload.Id.ToLower().Replace('.', '_');
        string filename = Path.GetFileNameWithoutExtension(csproj.DotnetProject!);
        var tmp = Path.GetTempPath();
        var cliLpkgUnpackTmp = Pathf.Combine(_tempLocation, "lpkgs_unpack");
        var cliLpkgDir = Pathf.Combine(cliLpkgUnpackTmp, linuxFolder);
        var cliLpkgTmp = Pathf.Combine(_tempLocation, "lpkgs");

        var clilpkgLocal = Pathf.Combine(cliLpkgTmp, $"{manifestExternalPayload.Id}.{manifestExternalPayload.Version}.lpkg");
        // /usr/lib/lunaticpanel/plugins
        //await CopyDirAsync(_deployEnvironmentName, cliLpkgDir, $"/srv/lunaticpanel/plugins/{linuxFolder}");
        ///var/lib/lunatic_panel_package/lpkgs
        await CopyFileAsync(DeployEnvironmentName, clilpkgLocal, $"/srv/lunaticpanel/plugins/{manifestExternalPayload.Id}.{manifestExternalPayload.Version}.lpkg");
        //await RunAsync(_deployEnvironmentName, $"ls /srv/lunaticpanel/plugins/");
        // await CopyFileAsync(_deployEnvironmentName, clilpkgLocal, $"/var/lib/lunaticpanel_lpkg_localserver/lpkgs/awaiting/{manifestExternalPayload.Id}.{manifestExternalPayload.Version}.lpkg");


    }
    private async Task<PackToolPluginManifestExternalPayload> PackProjectAsync(PluginComposePayload payload, CancellationToken ct = default)
        => await PackProjectAsync(payload.DotnetProject!, ct);
    private async Task<PackToolPluginManifestExternalPayload> PackProjectAsync(string dotnetProject, CancellationToken ct = default)
    {
        string filename = Path.GetFileNameWithoutExtension(dotnetProject!);
        var tmp = Path.GetTempPath();
        var cliPublishTmp = Pathf.Combine(_tempLocation, "publish");
        var cliLpkgTmp = Pathf.Combine(_tempLocation, "lpkgs");
        var cliLpkgUnpackTmp = Pathf.Combine(_tempLocation, "lpkgs_unpack");
        if (!Directory.Exists(cliLpkgUnpackTmp))
            Directory.CreateDirectory(cliLpkgUnpackTmp);
        var cliLpkgDir = Pathf.Combine(cliPublishTmp, filename);
        string currentFolder = AppDomain.CurrentDomain.BaseDirectory;
        var cliPackingTool = Pathf.Combine(currentFolder, "LunaticPanel.Package.Tool.exe");
        bool useDotnetCli = false;
        var cmd = string.Empty;
        if (!File.Exists(cliPackingTool))
        {
            CrazyReportConsole.ReportWarning($"{cliPackingTool} not found falling back to dotnet LunaticPanel.Package.Tool.dll");

            cliPackingTool = Pathf.Combine(currentFolder, "LunaticPanel.Package.Tool.dll");
            cmd = $"{cliPackingTool} ";
            useDotnetCli = true;
        }
        var runtime = useDotnetCli ? "dotnet" : cliPackingTool;
        cmd = cmd + $"pack --input \"{cliLpkgDir}\" --output \"{cliLpkgTmp}\"";
        CrazyReportConsole.ReportInfo($"{runtime} {cmd}");

        var result = await ProcessExt.RunProcessAsync(runtime, cmd);
        Console.Out.WriteLine("Finished Packing");
        string[] lines = result.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        bool payloadFound = false;
        StringBuilder jsonData = new StringBuilder();
        string? finalData = default;
        Console.Out.WriteLine("Extracting Payload");
        int startIndex = Array.LastIndexOf(lines, "<<<PAYLOAD_BEGIN>>>"), stopIndex = Array.LastIndexOf(lines, "<<<PAYLOAD_END>>>");
        if (startIndex < 0 || stopIndex < 0)
            throw new Exception($"Failed to get manifest for {dotnetProject}");
        for (int i = startIndex + 1; i < stopIndex; i++)
        {
            jsonData.AppendLine(lines[i]);
        }
        var tmpJsonResult = jsonData.ToString();
        finalData = string.IsNullOrWhiteSpace(tmpJsonResult) ? default : tmpJsonResult;

        Console.Out.WriteLine($"Payload Found ? {payloadFound} ({finalData != default})");
        if (finalData == default)
            throw new Exception($"Failed to get manifest for {dotnetProject}");
        PackToolResultExternalPayload? resultReponse = JsonSerializer.Deserialize<PackToolResultExternalPayload>(finalData, JsonCommonExt.Options);
        if (resultReponse == default || resultReponse.Data == default)
            throw new Exception($"Failed to get manifest for {dotnetProject}");
        return resultReponse.Data;
    }

    private async Task BuildAndPublishBootstrap(List<JsonObject> defs, CancellationToken ct = default)
    {
        var tmp = Path.GetTempPath();
        var cliPublishTmp = Pathf.Combine(_tempLocation, "bootstrap.json");
        if (File.Exists(cliPublishTmp))
            File.Delete(cliPublishTmp);

        ///etc/lunaticpanel/bootstrap.json
        var root = new JsonObject
        {
            ["KnownPlugins"] = new JsonArray(defs.ToArray<JsonNode>())
        };
        string json = JsonSerializer.Serialize(root, JsonCommonExt.Options);
        File.WriteAllText(cliPublishTmp, json);
        await CopyFileAsync(DeployEnvironmentName, cliPublishTmp, "/var/lib/lunaticpanel/config/bootstrap.json");


    }

    private async Task<bool> InstallDistro(CancellationToken ct = default)
    {
        Console.Out.WriteLine("Requires Fresh Distro.");
        await InstallOfficialDebian();
        await SubsystemConfigure(ct);
        await InstallDotnetAsync(DeployEnvironmentName, ct);
        await ShudownAsync("Debian");
        await ExportAsync("Debian", _operatingSystemImgFile);
        await DestroyAsync("Debian");
        return true;
    }
    private async Task FinalizeDeployment()
    {
        List<Process> serviceShown = new();
        if (!Configuration.NoOpen)
        {
            IEnumerable<ServiceComposePayload>? toOpen = new List<ServiceComposePayload>();
            Configuration.PrintDebug($"Open Only: {Configuration.OpenOnly.Length}");
            if (Configuration.OpenOnly.Length > 0)
                toOpen = Configuration.Compose.Services.Where(p => Configuration.OpenOnly.Contains(p.ServiceName, StringComparer.OrdinalIgnoreCase));
            else
                toOpen = Configuration.Compose.Services.Where(p => p.Show);
            foreach (var item in toOpen)
                serviceShown.Add(ShowServiceAsync(DeployEnvironmentName, item.ServiceName!));

        }
        if (Configuration.OpenShell)
            serviceShown.Add(ShowShellAsync(DeployEnvironmentName));
        if (!Configuration.ExitAtLaunch)
        {
            await WaitForCtrlCAsync();
            await CleanUp(serviceShown);
        }

    }

    private async Task CleanUp(List<Process> processes)
    {
        if (Configuration.AutoKill)
            foreach (var item in processes)
                item.Kill();
        await ShudownAsync(DeployEnvironmentName);

    }
    public Task WaitForCtrlCAsync()
    {
        var tcs = new TaskCompletionSource();

        // 1. Standard handling for CTRL+C keys typed inside the terminal window
        Console.CancelKeyPress += (sender, e) =>
        {
            e.Cancel = true; // Block immediate exit sequence
            tcs.TrySetResult();
        };

        // 2. FIX: Catches the OS "Window Close / Kill" signal (clicking the 'X' button)
        using var closeSignal = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
        {
            context.Cancel = true; // Request a brief window to run cleanup code
            tcs.TrySetResult();
        });

        CrazyReportConsole.Report("Press CTRL+C or click the 'X' to cancel deployment and exit.");
        return tcs.Task;
    }
    private async Task SubsystemConfigure(CancellationToken ct = default)
    {
        string wslTmpFile = Path.GetTempFileName();
        File.WriteAllText(wslTmpFile, "[boot]\nsystemd=true\n[user]\ndefault=root");
        await CopyFileAsync("Debian", wslTmpFile, "/etc/wsl.conf");
        await ShudownAsync("Debian");
        await StartAsync("Debian");
        var deps = _systemDependencies.Union(Configuration.Compose.Apt).ToArray();
        if (deps.Length > 0)
            await RunAsync("Debian", $"apt-get update && apt-get install -y {string.Join(' ', deps)}");
        var username = "lpcli_debug";
        var password = "lpclipwd";
        Console.Out.WriteLine($"Random Username ({username}) and Password ({password}) generated.");
        await RunAsync("Debian", $"useradd -m {username}");
        await RunAsync("Debian", $"printf '%s:%s\n' '{username}' '{password}' | chpasswd");
        await RunAsync("Debian", "sysctl -w kernel.yama.ptrace_scope=0");
        Console.Out.WriteLine($"Debian WSL Configure.");
    }
    private async Task StopServicesAsync(CancellationToken ct = default)
    {
        await RunAsync(DeployEnvironmentName, $"systemctl daemon-reload");
        foreach (var item in Configuration.Compose.Services)
        {
            await RunAsync(DeployEnvironmentName, $"systemctl stop {item.ServiceName}");
        }
    }
    private async Task RestartServicesAsync(CancellationToken ct = default)
    {
        await RunAsync(DeployEnvironmentName, $"systemctl daemon-reload");
        foreach (var item in Configuration.Compose.Services)
        {
            await RunAsync(DeployEnvironmentName, $"systemctl restart {item.ServiceName}");
        }
    }
    private async Task GetOfficialTargetVersion(CancellationToken ct = default)
    {
        HttpClient http = new();
        try
        {
            NuGetVersion targetV;
            var stable = await http.GetStringAsync("https://update.lunaticpanel.com/release/stable.txt");
            var stableStr = stable.ClearNewLines().ClearSpaces();
            CrazyReportConsole.ReportInfo($"Latest Stable is {stableStr}");
            targetV = NuGetVersion.Parse(stableStr);
            if (Configuration.Preview)
            {
                var preview = await http.GetStringAsync("https://update.lunaticpanel.com/release/preview.txt");
                var previewStr = preview.ClearNewLines().ClearSpaces();
                var previewV = NuGetVersion.Parse(preview.ClearNewLines().ClearSpaces());
                CrazyReportConsole.ReportInfo($"Latest Preview is {previewStr}");
                if (previewV > targetV)
                    targetV = previewV;
            }
            _targetPanel = targetV;
        }
        catch (System.Exception)
        {
            throw;
        }
        finally
        {
            http.Dispose();
        }

    }

    #region "Services"
    private async Task InstallServicesAsync(CancellationToken ct = default)
    {
        Console.Out.WriteLine("Requires Fresh Service Deployment.");
        bool deployExist = await WslDistroExists(DeployEnvironmentName);
        if (deployExist)
        {
            await DestroyAsync(DeployEnvironmentName);
        }
        await ImportAsync(DeployEnvironmentName, _wslDataFolder, _operatingSystemImgFile);
        await PrintDistros();
        await DeployServicesAsync(ct);
        await ExportAsync(DeployEnvironmentName, _serviceInstalledFile);
        await PrintDistros();
        await StartAsync(DeployEnvironmentName);
    }

    private async Task InstallOfficialPanelAsync(CancellationToken ct = default)
    {
        var cliDownloadTarget = Pathf.Combine(_tempLocation, "download");
        var fileTarget = Pathf.CombineReadyFile(cliDownloadTarget, $"{_targetPanel}.install");
        if (!File.Exists(fileTarget)) // Never Redownload Existing
        {
            string cmd = $"wget -qO /tmp/panel_setup.sh https://raw.githubusercontent.com/mshimshon/LunaticPanel/main/panel_setup.sh && /bin/bash /tmp/panel_setup.sh '{string.Join(' ', _officialPlugins)}' {_targetPanel}";
            await RunAsync(DeployEnvironmentName, cmd);
            File.Create(fileTarget);
        }
    }

    private async Task BuildAndCopyServicesAsync(CancellationToken ct = default)
    {
        if (!Configuration.SkipPanel)
            await InstallOfficialPanelAsync(ct);
        foreach (var item in Configuration.Compose.Services.Where(p => !string.IsNullOrWhiteSpace(p.DotnetProject)).Where(p => File.Exists(p.DotnetProject)))
            await PublishDotnetService(item);

        foreach (var item in Configuration.Compose.Services.Where(p => !string.IsNullOrWhiteSpace(p.DotnetProject)).Where(p => File.Exists(p.DotnetProject)))
            await CopyDotnetServices(item);
    }

    private async Task DeployServicesAsync(CancellationToken ct = default)
    {
        foreach (var item in Configuration.Compose.Services.Where(p => p.DebUrl != default))
            await DownloadInstallDep(item);

        await BuildAndCopyServicesAsync(ct);

        foreach (var item in Configuration.Compose.Services)
        {
            string serviceFile = GenerateServiceFile(item);
            await CopyFileAsync(DeployEnvironmentName, serviceFile, $"/etc/systemd/system/{item.ServiceName}.service");
        }
        await RunAsync(DeployEnvironmentName, $"systemctl daemon-reload");

        foreach (var item in Configuration.Compose.Services)
            await RunAsync(DeployEnvironmentName, $"systemctl enable {item.ServiceName}");

        await ShudownAsync(DeployEnvironmentName);

    }

    private string GenerateServiceFile(ServiceComposePayload serviceComposePayload)
    {
        var tmp = Path.GetTempPath();
        var cliSysmdTmp = Pathf.Combine(_tempLocation, "systemd");
        if (Directory.Exists(cliSysmdTmp))
            Directory.Delete(cliSysmdTmp, true);
        Directory.CreateDirectory(cliSysmdTmp);
        var serviceFileTmp = Pathf.Combine(cliSysmdTmp, Path.GetFileName(Path.GetTempFileName()));
        var commandBuilder = new StringBuilder();


        // 1. /etc/systemd/system/{serviceName}.service
        commandBuilder.AppendLine("[Unit]");
        commandBuilder.AppendLine($"Description={serviceComposePayload.Description}");
        commandBuilder.AppendLine($"After=network.target {string.Join(' ', serviceComposePayload.DependsOn.Select(p => $"{p}.service"))}");
        if (serviceComposePayload.DependsOn.Count > 0)
            commandBuilder.AppendLine($"Requires={string.Join(' ', serviceComposePayload.DependsOn)}");
        commandBuilder.AppendLine(); // Empty line separator
        commandBuilder.AppendLine("[Service]");
        commandBuilder.AppendLine("Type=simple");
        commandBuilder.AppendLine($"WorkingDirectory={serviceComposePayload.WorkingDir}");
        commandBuilder.AppendLine($"ExecStart={serviceComposePayload.ExecStart} {serviceComposePayload.StartupParameters ?? ""}");
        commandBuilder.AppendLine("Restart=always");
        commandBuilder.AppendLine("RestartSec=5s");

        foreach (var item in serviceComposePayload.Environment)
            commandBuilder.AppendLine($"Environment={item}");

        commandBuilder.AppendLine($"LogsDirectory={serviceComposePayload.ServiceName}");
        commandBuilder.AppendLine(); // Empty line separator
        commandBuilder.AppendLine("[Install]");
        commandBuilder.AppendLine("WantedBy=multi-user.target");
        string serviceFileContent = commandBuilder.ToString();
        Console.Out.WriteLine(serviceFileContent);
        File.WriteAllText(serviceFileTmp, serviceFileContent);
        return serviceFileTmp;
    }

    private async Task PublishDotnetService(ServiceComposePayload serviceComposePayload)
    {
        NuGetVersion? version = serviceComposePayload.Version != default ? NuGetVersion.Parse(serviceComposePayload.Version) : default;

        await PublishProjectAsync(serviceComposePayload.DotnetProject!, _tempLocation, true, version);
    }

    private async Task CopyDotnetServices(ServiceComposePayload serviceComposePayload)
    {
        string filename = Path.GetFileNameWithoutExtension(serviceComposePayload.DotnetProject!);
        var cliPublishTmp = Pathf.Combine(_tempLocation, "publish");
        var cliProjectOutput = Pathf.Combine(cliPublishTmp, filename);
        await RunAsync(DeployEnvironmentName, $"[ -d {serviceComposePayload.WorkingDir!} ] && rm -rf {serviceComposePayload.WorkingDir!} || true");
        await CopyDirAsync(DeployEnvironmentName, cliProjectOutput, serviceComposePayload.WorkingDir!);
        await RunAsync(DeployEnvironmentName, $"ls '{serviceComposePayload.WorkingDir}'");
        Console.Out.WriteLine($"Service Target -> '{serviceComposePayload.ExecStart}'");
        await RunAsync(DeployEnvironmentName, $"[ -f '{serviceComposePayload.ExecStart}' ] || exit 1");
        await RunAsync(DeployEnvironmentName, $"chmod +x '{serviceComposePayload.ExecStart}'");
    }

    #endregion

    private async Task DownloadInstallDep(ServiceComposePayload serviceComposePayload)
    {
        await RunAsync(DeployEnvironmentName, $"wget '{serviceComposePayload.DebUrl!}' -O '/tmp/{serviceComposePayload.ServiceName}.deb");
        await RunAsync(DeployEnvironmentName, $"apt install -y '/tmp/{serviceComposePayload.ServiceName}.deb");
    }

    private async Task CreateSnapshot(string snap, CancellationToken ct = default)
    {
        string file = Pathf.Combine(_tempLocation, "snapshots", $"{snap}.tar.gz");
        if (!Directory.Exists(Pathf.Combine(_tempLocation, "snapshots")))
            Directory.CreateDirectory(Pathf.Combine(_tempLocation, "snapshots"));
        if (File.Exists(file))
            File.Delete(file);
        await ShudownAsync(DeployEnvironmentName);
        await ExportAsync(DeployEnvironmentName, file);
        await StartAsync(DeployEnvironmentName);
    }
}
