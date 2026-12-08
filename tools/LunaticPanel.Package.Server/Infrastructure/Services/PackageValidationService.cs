using LunaticPanel.Core.Abstraction.Extensions;
using LunaticPanel.Core.Utils.Abstraction.LinuxCommand;
using LunaticPanel.Package.Server.Application.Payloads;
using LunaticPanel.Package.Server.Application.Payloads.Enums;
using LunaticPanel.Package.Server.Application.Payloads.Responses;
using LunaticPanel.Package.Server.Application.Services;
using LunaticPanel.Package.Server.Infrastructure.Exceptions;
using LunaticPanel.Package.Server.Infrastructure.Payloads;
using LunaticPanel.Package.Server.Infrastructure.Payloads.Responses;
using NuGet.Versioning;
using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace LunaticPanel.Package.Server.Infrastructure.Services;

internal sealed class PackageValidationService : IPackageValidatorService
{
    private const string URL_PATTERN_VAL = @"^https?://[^?#]+\.lpkg(?:\?.*)?$";
    private readonly HttpClient _http;
    private readonly ILinuxCommand _linuxCommand;

    public PackageValidationService(IHttpClientFactory httpClientFactory, ILinuxCommand linuxCommand)
    {
        Console.WriteLine($"PackageValidationService Created");

        // Prevent this service from being a linux service.
        if (!OperatingSystem.IsLinux())
            throw new UnsupportedHostingPlatformException();
        _http = httpClientFactory.CreateClient();
        _linuxCommand = linuxCommand;
    }
    public async Task<PackageValidationResponse> ValidateLocalAsync(string target, CancellationToken ct = default)
    {
        Console.WriteLine($"Validate Local Package {target}");
        if (string.IsNullOrWhiteSpace(target))
            throw new PackageTargetEmptyException();
        else if (!File.Exists(target))
            throw new PackageTargetNoFoundException();
        Console.WriteLine($"Reading Local Package Manifest {target}");
        var manifest = ReadManifestFromArchive(target);
        Console.WriteLine($"Package Compiled Using Tool v{manifest.PanelVersion}");
        string? toolOverride = Environment.GetEnvironmentVariable("LPCLI_TOOL_DEV_OVERRIDE");
        if (toolOverride == default || !File.Exists(toolOverride))
            toolOverride = await FetchValidatorToolAsync(manifest.PanelVersion);
        else Console.WriteLine($"Use Development 'LPCLI_TOOL_DEV_OVERRIDE' Override {toolOverride} (SHOULD NOT BE USED IN PRODUCTION)");
        Console.WriteLine($"Package Compiled Tool Available at {toolOverride}");
        return await RunValidationAsync(toolOverride, target, target, ct);
    }
    public async Task<PackageValidationResponse> ValidateRemoteAsync(string target, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(target))
            throw new PackageTargetEmptyException();
        else if (Regex.IsMatch(target, URL_PATTERN_VAL, RegexOptions.IgnoreCase))
            throw new PackageTargetPatternViolationException();
        var filePath = await DownloadPackageAsync(target, ct);
        var manifest = ReadManifestFromArchive(filePath);
        var tool = await FetchValidatorToolAsync(manifest.PanelVersion);
        return await RunValidationAsync(tool, filePath, target, ct);
    }
    private async Task<PackageValidationResponse> RunValidationAsync(string tool, string package, string target, CancellationToken ct = default)
    {
        var validationCommandResult = await _linuxCommand
            .BuildCommand($"\"{tool}\" validate --input=\"{package}\"")
            .AutoCleanConsoleStream()
            .ExecPayloadOrDefaultAsync<ToolResultExternalResponse<ManifestPayload>>(default, ct);

        if (validationCommandResult == default)
            throw new PackageValidationFailedUnknownException();

        if (validationCommandResult.Error != default)
            throw new PackageValidationFailedException(validationCommandResult.Error.Code, validationCommandResult.Error.Message);
        if (validationCommandResult.Data == default)
            throw new PackageValidationFailedNoDataException();
        return new PackageValidationResponse()
        {
            Location = PackageValidationLocation.Remote,
            Manifest = validationCommandResult.Data,
            ValidatorSource = tool,
            ValidatorVersion = validationCommandResult.Data.PanelVersion,
            Target = target
        };
    }
    private async Task<string> DownloadPackageAsync(string target, CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync(target, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode)
                throw new PackageDownloadFailureException(response.StatusCode.ToString(), response.ReasonPhrase);
            string tmpRoot = Path.GetTempPath();
            string tmpSub = Path.Combine(tmpRoot, "lunapkg");
            if (!Directory.Exists(tmpSub))
                Directory.CreateDirectory(tmpSub);
            string filename = Path.GetRandomFileName();
            string fullDownloadPath = Path.Combine(tmpSub, $"{filename}.dl");
            string fullTargetPath = Path.Combine(tmpSub, $"{filename}.lpkg");

            await using var input = await response.Content.ReadAsStreamAsync();
            await using var output = File.Create(fullDownloadPath);
            await input.CopyToAsync(output);
            File.Move(fullDownloadPath, fullTargetPath);
            return fullTargetPath;
        }
        catch (ArgumentNullException)
        {
            throw new PackageDownloadOuputNullOrInvalidException();
        }
        catch (ArgumentException)
        {
            throw new PackageDownloadOuputNullOrInvalidException();
        }
        catch (PathTooLongException)
        {
            throw new PackageDownloadPathTooLongException();
        }
        catch (UnauthorizedAccessException)
        {
            throw new PackageDownloadPermissionDeniedException();
        }
        catch (FileNotFoundException)
        {
            throw new PackageDownloadOuputNullOrInvalidException();
        }
        catch (IOException)
        {
            throw new PackageDownloadDiskErrorException();
        }
        catch (Exception ex)
        {
            throw;
        }
    }
    public ManifestExternalPayload ReadManifestFromArchive(string input)
    {
        try
        {
            using var zip = ZipFile.OpenRead(input);
            // Find the manifest entry
            var entry = zip.GetEntry("manifest.json");
            if (entry == null)
                throw new FileNotFoundException("manifest.json not found in package");
            using var stream = entry.Open();
            return JsonSerializer.Deserialize<ManifestExternalPayload>(stream, JsonCommonExt.Options)!;
        }
        catch (FileNotFoundException)
        {
            throw new PackageManifestNotFoundException();
        }
        catch (Exception ex)
        {
            throw new PackageManifestFailedReadingException();
        }

    }
    public async Task<string> FetchValidatorToolAsync(string panelVersion, CancellationToken ct = default)
    {
        // Fallback local
        string tmpRoot = Path.GetTempPath();
        string tmpSub = Path.Combine(tmpRoot, "lunapkg_tools");
        if (!Directory.Exists(tmpSub))
            Directory.CreateDirectory(tmpSub);
        string toolExpectedLocation = Path.Combine(tmpRoot, "lunapkg_tools", panelVersion);
        string toolExpectedLocationBin = Path.Combine(toolExpectedLocation, "LunaticPanel.Package.Tool");

        bool isAlreadyCached = File.Exists(toolExpectedLocationBin);
        Console.WriteLine($"Tool Cached ({isAlreadyCached}) On ({toolExpectedLocationBin})");
        if (!isAlreadyCached)
        {
            try
            {
                await DownloadAndInstallTool(panelVersion, ct);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{ex.Message}");
                throw;
            }
        }

        Console.WriteLine($"Tool Fetch Completed");

        if (!File.Exists(toolExpectedLocationBin))
            throw new FailedToLocateRequiredValidatorException(panelVersion);

        return toolExpectedLocationBin;
    }
    private async Task DownloadAndInstallTool(string toolVersion, CancellationToken ct = default)
    {
        string tmpRoot = Path.GetTempPath();
        string tmpSub = Path.Combine(tmpRoot, "lunapkg_tools");
        if (!Directory.Exists(tmpSub))
            Directory.CreateDirectory(tmpSub);
        string tmpDownloads = Path.Combine(tmpSub, "downloads");
        if (!Directory.Exists(tmpDownloads))
            Directory.CreateDirectory(tmpDownloads);
        using var response = await _http.GetAsync($"https://github.com/mshimshon/LunaticPanel/releases/download/v{toolVersion}/lunapackage_tool_{toolVersion}.tar.gz", HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        string filename = Path.GetRandomFileName();
        string fullDownloadPath = Path.Combine(tmpDownloads, $"{filename}.dl");
        string fullTargetPath = Path.Combine(tmpDownloads, $"{filename}.tar.gz");
        await using var input = await response.Content.ReadAsStreamAsync();
        await using var output = File.Create(fullDownloadPath);
        await input.CopyToAsync(output);
        input.Close();
        output.Close();
        File.Move(fullDownloadPath, fullTargetPath);
        string targetRoot = Pathf.CombineReady(tmpSub, toolVersion);

        await ArchiveUtilityExt.ExtractTo(fullTargetPath, targetRoot, ArchiveType.TarGz);
    }

}
