using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace FFmpegStudio.Core;

/// <summary>
/// Extracts embedded ffmpeg and ffprobe binaries to a temp directory.
/// Falls back to searching PATH or local directory if not embedded.
/// </summary>
public static class BinaryExtractor
{
    private static readonly string ExtractDir = Path.Combine(
        Path.GetTempPath(), "FFmpegStudio", "bin");

    private static string? _ffmpegPath;
    private static string? _ffprobePath;

    public static string FFmpegPath => _ffmpegPath ?? throw new InvalidOperationException("FFmpeg not initialized. Call EnsureExtracted() first.");
    public static string FFprobePath => _ffprobePath ?? throw new InvalidOperationException("FFprobe not initialized. Call EnsureExtracted() first.");

    public static bool IsInitialized => _ffmpegPath != null && _ffprobePath != null;

    /// <summary>
    /// Ensures ffmpeg and ffprobe are available, extracting from embedded resources if needed.
    /// </summary>
    public static async Task EnsureExtractedAsync()
    {
        if (IsInitialized) return;

        Directory.CreateDirectory(ExtractDir);

        // Kill any orphaned ffmpeg/ffprobe processes from our temp dir
        // to release file locks from a previous crashed session.
        KillOrphanedProcesses();

        var ffmpegTarget = Path.Combine(ExtractDir, "ffmpeg.exe");
        var ffprobeTarget = Path.Combine(ExtractDir, "ffprobe.exe");

        // Try to extract from embedded resources
        var assembly = Assembly.GetExecutingAssembly();

        await ExtractResourceAsync(assembly, "FFmpegStudio.Assets.ffmpeg.exe", ffmpegTarget);
        await ExtractResourceAsync(assembly, "FFmpegStudio.Assets.ffprobe.exe", ffprobeTarget);

        // Verify or fall back to searching
        _ffmpegPath = FindBinary("ffmpeg.exe", ffmpegTarget);
        _ffprobePath = FindBinary("ffprobe.exe", ffprobeTarget);

        if (_ffmpegPath == null)
            throw new FileNotFoundException(
                "ffmpeg.exe not found. Please place it in the Assets folder and rebuild, " +
                "or ensure it's on your system PATH.");

        if (_ffprobePath == null)
            throw new FileNotFoundException(
                "ffprobe.exe not found. Please place it in the Assets folder and rebuild, " +
                "or ensure it's on your system PATH.");
    }

    /// <summary>
    /// Synchronous version for startup.
    /// Uses Task.Run to avoid SynchronizationContext deadlock on WPF UI thread.
    /// </summary>
    public static void EnsureExtracted()
    {
        Task.Run(() => EnsureExtractedAsync()).GetAwaiter().GetResult();
    }

    private static async Task ExtractResourceAsync(Assembly assembly, string resourceName, string targetPath)
    {
        // If the file already exists with content, verify it's usable
        if (File.Exists(targetPath))
        {
            var info = new FileInfo(targetPath);
            if (info.Length > 0)
            {
                // File exists and has content — even if it's locked by another
                // process, we can still launch new processes from the same path.
                // Only re-extract if the file is corrupt (zero-length).
                return;
            }

            // Zero-length file — delete it and re-extract
            try
            {
                File.Delete(targetPath);
            }
            catch (IOException)
            {
                // Can't delete it either; skip extraction, FindBinary will
                // fall back to other locations.
                return;
            }
        }

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null) return; // Resource not embedded, will fall back

        try
        {
            using var fileStream = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await stream.CopyToAsync(fileStream);
        }
        catch (IOException)
        {
            // File is locked by another process (e.g. another instance extracting
            // at the same time). That's fine — the other instance will finish
            // extraction and we can use the file once FindBinary locates it.
            // Wait briefly for the other writer to finish.
            await Task.Delay(1000);
        }
    }

    /// <summary>
    /// Kill any orphaned ffmpeg/ffprobe processes that were launched from our
    /// temp extraction directory. This releases file locks from crashed sessions.
    /// </summary>
    private static void KillOrphanedProcesses()
    {
        try
        {
            var normalizedDir = Path.GetFullPath(ExtractDir).TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            foreach (var name in new[] { "ffmpeg", "ffprobe" })
            {
                foreach (var proc in Process.GetProcessesByName(name))
                {
                    try
                    {
                        var procPath = proc.MainModule?.FileName;
                        if (procPath != null &&
                            Path.GetFullPath(procPath).StartsWith(normalizedDir, StringComparison.OrdinalIgnoreCase))
                        {
                            proc.Kill();
                            proc.WaitForExit(3000);
                        }
                    }
                    catch
                    {
                        // Access denied or process already exited — ignore
                    }
                    finally
                    {
                        proc.Dispose();
                    }
                }
            }
        }
        catch
        {
            // Best effort — don't let this block startup
        }
    }

    private static string? FindBinary(string name, string extractedPath)
    {
        // 1. Check extracted path
        if (File.Exists(extractedPath) && new FileInfo(extractedPath).Length > 0)
            return extractedPath;

        // 2. Check alongside the executable
        var exeDir = AppDomain.CurrentDomain.BaseDirectory;
        var localPath = Path.Combine(exeDir, name);
        if (File.Exists(localPath))
            return localPath;

        // 3. Check Assets subfolder alongside executable
        var assetsPath = Path.Combine(exeDir, "Assets", name);
        if (File.Exists(assetsPath))
            return assetsPath;

        // 4. Check system PATH
        var pathDirs = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator) ?? [];
        foreach (var dir in pathDirs)
        {
            try
            {
                var candidate = Path.Combine(dir.Trim(), name);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch
            {
                // Invalid path entries in PATH — skip
            }
        }

        return null;
    }

    /// <summary>
    /// Clean up extracted binaries
    /// </summary>
    public static void Cleanup()
    {
        try
        {
            if (Directory.Exists(ExtractDir))
                Directory.Delete(ExtractDir, true);
        }
        catch
        {
            // Best effort cleanup
        }
    }

    /// <summary>
    /// Kill any ffmpeg/ffprobe processes launched from our extraction directory.
    /// Called on app exit to prevent file locks blocking the next launch.
    /// </summary>
    public static void KillManagedProcesses()
    {
        KillOrphanedProcesses();
    }
}
