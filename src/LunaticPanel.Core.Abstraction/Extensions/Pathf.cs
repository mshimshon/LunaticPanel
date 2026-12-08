using System;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LunaticPanel.Core.Abstraction.Extensions;

/// <summary>
/// Built-in OS simulator, will place everything executing on non linux into TMP/LunaticPanel/Pathf/XXXXX/XXX/XXX.
/// Design for allowing Windows Execution to do unit testing.
/// </summary>
public static class Pathf
{
    public static string SimulatorBasePath { get; } = Path.Combine(Path.GetTempPath(), "lunaticpanel", "pathf");
    public static string DirectorySeparatorChar { get; } = Path.DirectorySeparatorChar.ToString();
    public static string AltDirectorySeparatorChar { get; } = Path.AltDirectorySeparatorChar.ToString();
    public static string VolumeSeparatorChar { get; } = Path.VolumeSeparatorChar.ToString();
    public static string PathSeparator { get; } = Path.PathSeparator.ToString();

    /// <summary>
    /// Ensures the specified directory exists. When creating the directory on Linux,
    /// the optional Unix file mode is applied. Returns the resulting directory path.
    /// </summary>
    public static string EnsureCreated(string path, UnixFileMode? unixCreateMode = default)
    {

        if (!Directory.Exists(path))
            if (unixCreateMode != default && OperatingSystem.IsLinux())
                Directory.CreateDirectory(path, (UnixFileMode)unixCreateMode!);
            else
                Directory.CreateDirectory(path);

        return path;
    }


    public static string ToWindowsPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.Replace('/', '\\');
    }
    public static string Normalize(string path, char driveLetter)
    {
        ArgumentNullException.ThrowIfNull(path);

        string normalized = path.Replace('\\', '/');
        if (!OperatingSystem.IsWindows() && (path.Contains('\\') || path.Contains(':')))
            return ToPosixPath(path);
        else if (OperatingSystem.IsWindows() && path.Contains('/'))
            return ToWindowsPath(path, driveLetter);
        return normalized;
    }

    public static string ToWindowsPath(string path, char fallbackDriveLetter)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!char.IsAsciiLetter(fallbackDriveLetter))
            throw new ArgumentException("Drive letter must be A-Z.", nameof(fallbackDriveLetter));

        string slashed = path.Replace('/', '\\');

        // Already has a Windows drive letter (e.g., "C:/foo", "C:\foo", or "C:foo")
        if (slashed.Length >= 2 && slashed[1] == ':' && char.IsAsciiLetter(slashed[0]))
        {
            char drive = char.ToUpperInvariant(slashed[0]);
            string rest = slashed[2..].TrimStart('\\');
            return $"{drive}:\\{rest}";
        }

        // Rooted POSIX path without drive (e.g., "/Users/Admin" -> "C:\Users\Admin")
        string trimmed = slashed.TrimStart('\\');
        return $"{char.ToUpperInvariant(fallbackDriveLetter)}:\\{trimmed}";
    }

    /// <summary>
    /// Converts a Windows path to a Git Bash / MSYS2 style POSIX path (e.g., C:\foo -> /c/foo).
    /// </summary>
    public static string ToPosixPath(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        string normalized = path.Replace('\\', '/');

        // Only treat as a drive letter if the colon is the second character (e.g., "C:/...")
        if (normalized.Length >= 2 && normalized[1] == ':' && char.IsAsciiLetter(normalized[0]))
        {
            char drive = char.ToLowerInvariant(normalized[0]);
            string rest = normalized.Length > 2 ? normalized[2..].TrimStart('/') : string.Empty;
            return $"/{drive}/{rest}".TrimEnd('/');
        }

        return normalized;
    }

    /// <summary>
    /// Ensures the specified directory exists and returns a file path within it.
    /// A trailing directory separator is added when missing. The file itself is not created.
    /// </summary>
    public static string EnsureCreated(string path, string filename, UnixFileMode? unixCreateMode = default)
    {


        if (!Directory.Exists(path))
            if (unixCreateMode != default && OperatingSystem.IsLinux())
                Directory.CreateDirectory(path, (UnixFileMode)unixCreateMode!);
            else
                Directory.CreateDirectory(path);

        return Path.Combine(path, filename);
    }


    /// <summary>
    /// Combines path segments into a single path. Relative paths are returned
    /// unchanged. On non-Linux platforms, Unix-style absolute paths are mapped
    /// into the simulator directory.
    /// </summary>
    public static string Combine(params string[] parts)
    {
        string combined = Path.Combine(parts);
        // if path absolute start with / and not starting with simulation path and not on linux then simulate.
        if (!OperatingSystem.IsLinux() && combined.StartsWith(DirectorySeparatorChar) && !combined.StartsWith(SimulatorBasePath))
            combined = Path.Combine(SimulatorBasePath, combined.Substring(1, combined.Length - 1)); // Remove leading / to avoid breaking pathing

        return combined;
    }


    /// <summary>
    /// Combines path segments, ensures the resulting directory exists,
    /// and returns a ready-to-use path.
    /// </summary>
    public static string CombineReady(params string[] parts)
        => EnsureCreated(Combine(parts));

    /// <summary>
    /// Combines path segments, ensures the resulting directory exists using
    /// the specified Unix file mode, and returns a ready-to-use path.
    /// </summary>
    public static string CombineReady(UnixFileMode unixCreateMode, params string[] parts)
        => EnsureCreated(Combine(parts), unixCreateMode);

    /// <summary>
    /// Combines path segments, ensures the resulting directory exists,
    /// and returns a ready-to-use file path. The file itself is not created.
    /// </summary>
    public static string CombineReadyFile(string[] parts, string filename, UnixFileMode? unixCreateMode = null)
        => CombineReadyFile(Combine(parts), filename);

    /// <summary>
    /// Combines path segments, ensures the resulting directory exists,
    /// and returns a ready-to-use file path. The file itself is not created.
    /// </summary>
    public static string CombineReadyFile(string relatedPath, string filename, UnixFileMode? unixCreateMode = null)
        => EnsureCreated(relatedPath, filename);

    /// <summary>
    /// Combines path segments, ensures the resulting directory exists using
    /// the specified Unix file mode, and returns a ready-to-use file path.
    /// The file itself is not created.
    /// </summary>
    public static string CombineReadyFile(string[] parts, string filename, UnixFileMode unixCreateMode)
        => CombineReadyFile(Combine(parts), filename, unixCreateMode);

    /// <summary>
    /// Combines path segments, ensures the resulting directory exists using
    /// the specified Unix file mode, and returns a ready-to-use file path.
    /// The file itself is not created.
    /// </summary>
    public static string CombineReadyFile(string relatedPath, string filename, UnixFileMode unixCreateMode)
        => EnsureCreated(relatedPath, filename, unixCreateMode);




    /// <summary>
    /// Deletes the specified directory and all contents if it exists.
    /// </summary>
    public static void DeleteDir(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, true);
    }

    /// <summary>
    /// Deletes the specified file if it exists.
    /// </summary>
    public static void DeleteFile(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }

    /// <summary>
    /// Deletes and recreates the specified directory using the provided
    /// Unix file mode. Returns the recreated directory path.
    /// </summary>
    public static string ResetDir(UnixFileMode unixCreateMode, string path)
    {
        DeleteDir(path);
        return EnsureCreated(path, unixCreateMode);
    }

    /// <summary>
    /// Deletes and recreates the specified directory. Returns the recreated
    /// directory path.
    /// </summary>
    public static string ResetDir(string path)
    {
        DeleteDir(path);

        return EnsureCreated(path);
    }

}
