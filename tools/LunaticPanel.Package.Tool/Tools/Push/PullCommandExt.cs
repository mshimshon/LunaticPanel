using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using LunaticPanel.Engine.Plugin;
using LunaticPanel.Package.Tool.Exceptions;
using LunaticPanel.Package.Tool.Extensions;
using LunaticPanel.Package.Tool.Payloads;
using LunaticPanel.Package.Tool.Tools.Validation;
using NuGet.Versioning;
using System.CommandLine;
using System.Diagnostics.Eventing.Reader;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LunaticPanel.Package.Tool.Tools.Pull;

public static class PullCommandExt
{
    public static RootCommand WithPullCommands(this RootCommand root)
    {
        var command = new Command("pull", "download a plugin")
            .AddOption<string>("package", "id", "lpkg file.")
            .AddOption<string>("version", "v", "download speficic version of the package. (Default: Latest Stable)")
            .AddOption<string>("panel", "p", "for specific panel version. (Default: Installed Panel Version fallback to tool's panel bound version.)")
            .AddOption<bool>("preview", "u", "When version omitted and preview on get latest stable including previews if latest.")
            .AddOption<bool>("preinstall", "pi", "Install as mandatory plugin, ignored if download location set.")
            .AddOption<string>("location", "to", "folder to download lpkg to")
            .AddOption<string>("source", "src", "LunaPackage Endpoint API")
            .AddOption<string>("headers", "hd", "headers \"key:value;key:value\"")
            .SetExecuteCommand(PullingAction);
        return root.WithSubCommand(command);
    }
    private static async Task<ManifestPayload> PullingAction(ParseResult parseResult, CancellationToken ct = default)
    {
        var packageId = parseResult.GetValue<string>("--package");
        var version = parseResult.GetValue<string>("--version");
        var location = parseResult.GetValue<string>("--location");
        var panelVersion = parseResult.GetValue<string>("--panel");
        var isPreview = parseResult.GetValue<bool>("--preview");
        var isPreInstall = parseResult.GetValue<bool>("--preinstall");
        var source = parseResult.GetValue<string>("--source");
        bool missingParams = packageId == default;
        if (missingParams)
            throw new MissingParametersException("--package is required.");
        Uri sourceUrl;
        if (source == default)
            sourceUrl = new("https://lpkg.lunaticpanel.com/");
        else
            sourceUrl = new(source!);
        var panelVersionPath = Pathf.Combine(Pathf.DirectorySeparatorChar, "srv", "lunaticpanel", ".version");
        NuGetVersion panelVersionReady;
        if (panelVersion != default)
            panelVersionReady = NuGetVersion.Parse(panelVersion);
        else if (File.Exists(panelVersionPath))
            panelVersionReady = NuGetVersion.Parse(File.ReadAllText(panelVersionPath).ClearNewLines().ClearSpaces());
        else
            panelVersionReady = NuGetVersion.Parse(PackSettings.lunaticPanelVersion);

        var headers = parseResult.GetValue<string>("--headers");
        Dictionary<string, string> requestHeaders = new();
        try
        {
            if (headers != default)
                requestHeaders = headers.Split(';').Select(p => p.Split(':')).ToDictionary(p => p[0], p => p[1]);
        }
        catch (Exception ex)
        {
            throw new HeadersIncorrectException();
        }
        using HttpClient? client = new HttpClient();
        HttpRequestMessage fetchLatestFor;
        if (version == default)
            fetchLatestFor = new HttpRequestMessage(HttpMethod.Get, $"/lpkg/v1/package/panel/{panelVersionReady}/latest/{packageId}");
        else
            fetchLatestFor = new HttpRequestMessage(HttpMethod.Get, $"/lpkg/v1/package/info/{packageId}/{version}");
        // add or update headers /package/panel/{panelVersion}/latest/{id}
        fetchLatestFor.PopulateHeaders(requestHeaders);
        var resultLatest = await client.SendAsync(fetchLatestFor, ct);
        resultLatest.EnsureSuccessStatusCode();
        var responseLatestInfo = await resultLatest.Content.ReadFromJsonAsync<ManifestPayload>(JsonCommonExt.Options, ct);

        if (responseLatestInfo!.EndOfLifeMessage != default)
            CrazyReportConsole.ReportWarning($"Package End of Life Notice: {responseLatestInfo.EndOfLifeMessage}");

        HttpRequestMessage fetchDownload = new HttpRequestMessage(HttpMethod.Get, $"/lpkg/v1/package/download/{packageId}/{version}");
        var resultDownloadTarget = await client.SendAsync(fetchDownload, ct);
        resultDownloadTarget.EnsureSuccessStatusCode();
        var responseDownloadTarget = await resultDownloadTarget.Content.ReadFromJsonAsync<PackageDownloadTargetResponse>(JsonCommonExt.Options, ct);
        var packageBytes = await client.GetByteArrayAsync(responseDownloadTarget!.Target);
        string downloadLocation;
        string preinstallLocation = Path.Combine(Pathf.DirectorySeparatorChar, "srv", "lunaticpanel", "plugins");
        if (location != default)
            downloadLocation = location;
        else
            downloadLocation = Path.Combine(Pathf.DirectorySeparatorChar, "var", "lib", "lunaticpanel", ".plugins", "apply");
        var tmp = Path.GetTempFileName();
        await File.WriteAllBytesAsync(tmp, packageBytes);
        client.Dispose();
        Pathf.EnsureCreated(downloadLocation);
        downloadLocation = Path.Combine(downloadLocation, responseLatestInfo.PackageFileName);
        File.Move(tmp, downloadLocation, true);
        if (location == default && isPreInstall)
        {
            Pathf.EnsureCreated(preinstallLocation);
            preinstallLocation = Path.Combine(preinstallLocation, responseLatestInfo.PackageFileName);
            File.Copy(downloadLocation, preinstallLocation, true);
        }
        return responseLatestInfo;
    }
    internal static void PopulateHeaders(this HttpRequestMessage request, Dictionary<string, string> headers)
    {
        foreach (var kv in headers)
        {
            // If header already exists, remove then add
            if (request.Headers.Contains(kv.Key))
                request.Headers.Remove(kv.Key);

            request.Headers.Add(kv.Key, kv.Value);
        }
    }
}
