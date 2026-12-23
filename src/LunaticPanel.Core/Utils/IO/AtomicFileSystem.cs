using LunaticPanel.Core.Utils.Abstraction.IO;
using LunaticPanel.Core.Utils.Abstraction.LinuxCommand;
using LunaticPanel.Core.Utils.Abstraction.Logging;
using System.Net;

namespace LunaticPanel.Core.Utils.IO;

internal sealed class AtomicFileSystem : IAtomicFileSystem
{
    public AtomicFileSystem(ILinuxCommand linuxCommand)
    {
        _linuxCommand = linuxCommand;
    }
    private static readonly SemaphoreSlim _fileLock = new SemaphoreSlim(1, 1);
    private readonly ILinuxCommand _linuxCommand;

    public Task WriteAtomicAsync(string file, string content, CancellationToken ct = default, string? chown = default, string? chmod = default)
        => WriteAtomicAsync(file, (tmpFile) => File.WriteAllTextAsync(tmpFile, content, ct), ct, chown, chmod);
    public Task WriteAtomicAsync(string file, IEnumerable<string> content, CancellationToken ct = default, string? chown = default, string? chmod = default)
        => WriteAtomicAsync(file, (tmpFile) => File.WriteAllLinesAsync(tmpFile, content, ct), ct, chown, chmod);
    public Task WriteAtomicAsync(string file, byte[] content, CancellationToken ct = default, string? chown = default, string? chmod = default)
        => WriteAtomicAsync(file, (tmpFile) => File.WriteAllBytesAsync(tmpFile, content, ct), ct, chown, chmod);

    public Task WriteAtomicAsync(string file, Func<string, string> updateContent, CancellationToken ct = default, string? chown = default, string? chmod = default)
    => WriteAtomicAsync(file, (tmpFile) => File.WriteAllTextAsync(tmpFile, updateContent(File.ReadAllText(file)), ct), ct, chown, chmod);
    public Task WriteAtomicAsync(string file, Func<string, IEnumerable<string>> updateContent, CancellationToken ct = default, string? chown = default, string? chmod = default)
        => WriteAtomicAsync(file, (tmpFile) => File.WriteAllLinesAsync(tmpFile, updateContent(File.ReadAllText(file)), ct), ct, chown, chmod);
    public Task WriteAtomicAsync(string file, Func<string, byte[]> updateContent, CancellationToken ct = default, string? chown = default, string? chmod = default)
        => WriteAtomicAsync(file, (tmpFile) => File.WriteAllBytesAsync(tmpFile, updateContent(File.ReadAllText(file)), ct), ct, chown, chmod);
    public Task WriteAtomicAsync(string file, Func<string, Task<string>> updateContent, CancellationToken ct = default, string? chown = null, string? chmod = null)
    => WriteAtomicAsync(file, async (tmpFile) =>
    {
        var content = await updateContent(File.ReadAllText(file));
        await File.WriteAllTextAsync(tmpFile, content, ct);
    }, ct, chown, chmod);

    public Task WriteAtomicAsync(string file, Func<string, Task<IEnumerable<string>>> updateContent, CancellationToken ct = default, string? chown = null, string? chmod = null)
        => WriteAtomicAsync(file, async (tmpFile) =>
    {
        var content = await updateContent(File.ReadAllText(file));
        await File.WriteAllLinesAsync(tmpFile, content, ct);
    }, ct, chown, chmod);
    public Task WriteAtomicAsync(string file, Func<string, Task<byte[]>> updateContent, CancellationToken ct = default, string? chown = null, string? chmod = null)
        => WriteAtomicAsync(file, async (tmpFile) =>
    {
        var content = await updateContent(File.ReadAllText(file));
        await File.WriteAllBytesAsync(tmpFile, content, ct);
    }, ct, chown, chmod);
    private async Task<string?> GetPermissionForFileAsync(string file, CancellationToken ct = default)
    {
        var currentPermission = await _linuxCommand.BuildCommand($"stat -c \"%a\" \"{file}\"")
            .PatchInStdOutAsPayload()
            .ExecPayloadOrDefaultAsync<string>(string.Empty, ct);
        return currentPermission;
    }

    private async Task<string?> GetOwnerGroupForFileAsync(string file, CancellationToken ct = default)
    {
        var currentOwnerGroup = await _linuxCommand.BuildCommand($"stat -c \"%U:%G\" \"{file}\"")
            .PatchInStdOutAsPayload()
            .ExecPayloadOrDefaultAsync<string>(string.Empty, ct);
        return currentOwnerGroup;
    }

    private async Task FixFilePermissionsAsync(string file, string? chown, string? chmod, CancellationToken ct = default)
    {
        if (chown == default || chmod == default) return;
        var currentOwnerGroup = await _linuxCommand
        .BuildCommand($"chown {chown} \"{file}\"")
        .AndCommand($"chmod {chmod} \"{file}\"")
        .ExitCodeFailsWithCoded("AtomicWritePermissionFixFailedException", $"Failed to fix permission for file '{file}' during atomic write.")
        .ExecAsync(ct);
    }
    private async Task<FileStream> WaitForLockAsync(string file, CancellationToken ct = default)
    {
        int cycleTimeout = 0;
        while (true)
        {

            cycleTimeout++;

            try
            {
                return File.Open($"{file}.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException ex)
            {
                if (cycleTimeout >= 100)
                {
                    throw;
                }
                // lock is held by someone else
                await Task.Delay(100, ct);

            }
        }
    }
    private async Task WriteAtomicAsync(string file, Func<string, Task> onWrite, CancellationToken ct = default, string? chown = default, string? chmod = default)
    {

        // Wait for the gate to open
        await _fileLock.WaitAsync(ct);
        FileStream? fileStream = default;
        try
        {
            fileStream = await WaitForLockAsync(file, ct);

            if (File.Exists(file))
            {
                if (chmod == default)
                    chmod = await GetPermissionForFileAsync(file, ct);
                if (chown == default)
                    chown = await GetOwnerGroupForFileAsync(file, ct);
            }
            string tmpFile = Path.GetTempFileName();
            await onWrite(tmpFile);
            File.Copy(tmpFile, file, true);
            await FixFilePermissionsAsync(file, chown, chmod, ct);
        }
        catch (Exception ex)
        {
            throw;
        }
        finally
        {
            // Always release in a finally block so the next person in queue can enter
            _fileLock.Release();
            bool hadTheLock = fileStream != default;
            fileStream?.Close();
            if (hadTheLock)
                ReleaseLock(file);
        }
    }
    private void ReleaseLock(string file)
    {
        if (!File.Exists($"{file}.lock"))
            try
            {
                File.Delete($"{file}.lock");
            }
            catch (Exception ex)
            {
                CrazyReportConsole.ReportError(ex.Message);
            }
    }
    public async Task<string> ReadAllTextAsync(string path, CancellationToken ct = default) => await File.ReadAllTextAsync(path, ct);
    public Task MoveAsync(string source, string destination, bool overwrite, CancellationToken ct = default)
    {
        File.Move(source, destination);
        return Task.CompletedTask;
    }
    public Task CopyAsync(string source, string destination, bool overwrite, CancellationToken ct = default)
    {
        File.Copy(source, destination);
        return Task.CompletedTask;
    }


}
