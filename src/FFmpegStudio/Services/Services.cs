using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using FFmpegStudio.Models;

namespace FFmpegStudio.Services;

/// <summary>
/// Manages encoding presets - both built-in and user-defined.
/// </summary>
public class PresetService
{
    private readonly string _presetsDir;
    private List<EncodingPreset> _userPresets = [];

    public PresetService()
    {
        _presetsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FFmpegStudio", "Presets");
        Directory.CreateDirectory(_presetsDir);
    }

    public List<EncodingPreset> GetAllPresets()
    {
        var all = new List<EncodingPreset>(EncodingPreset.GetBuiltInPresets());
        all.AddRange(LoadUserPresets());
        return all;
    }

    public List<EncodingPreset> GetPresetsByCategory(string category)
    {
        return GetAllPresets().Where(p => p.Category == category).ToList();
    }

    public void SaveUserPreset(EncodingPreset preset)
    {
        preset.IsBuiltIn = false;
        var fileName = SanitizeFileName(preset.Name) + ".json";
        var path = Path.Combine(_presetsDir, fileName);
        var json = JsonConvert.SerializeObject(preset, Formatting.Indented);
        File.WriteAllText(path, json);
        _userPresets.Clear(); // Force reload
    }

    public void DeleteUserPreset(string name)
    {
        var fileName = SanitizeFileName(name) + ".json";
        var path = Path.Combine(_presetsDir, fileName);
        if (File.Exists(path)) File.Delete(path);
        _userPresets.Clear();
    }

    private List<EncodingPreset> LoadUserPresets()
    {
        if (_userPresets.Count > 0) return _userPresets;

        if (!Directory.Exists(_presetsDir)) return _userPresets;

        foreach (var file in Directory.GetFiles(_presetsDir, "*.json"))
        {
            try
            {
                var json = File.ReadAllText(file);
                var preset = JsonConvert.DeserializeObject<EncodingPreset>(json);
                if (preset != null)
                {
                    preset.IsBuiltIn = false;
                    _userPresets.Add(preset);
                }
            }
            catch { /* Skip invalid files */ }
        }

        return _userPresets;
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Where(c => !invalid.Contains(c)).ToArray());
    }
}

/// <summary>
/// Generates thumbnails from video files.
/// </summary>
public class ThumbnailService
{
    private readonly string _cacheDir;

    public ThumbnailService()
    {
        _cacheDir = Path.Combine(Path.GetTempPath(), "FFmpegStudio", "thumbnails");
        Directory.CreateDirectory(_cacheDir);
    }

    public string CacheDirectory => _cacheDir;

    public async Task<string?> GetThumbnailAsync(string videoPath, TimeSpan timestamp, int width = 320)
    {
        var hash = GetFileHash(videoPath);
        var outputPath = Path.Combine(_cacheDir, $"{hash}_{timestamp.TotalSeconds:F2}_{width}.jpg");

        if (File.Exists(outputPath)) return outputPath;

        var engine = new Core.FFmpegEngine();
        var success = await engine.GenerateThumbnailAsync(videoPath, outputPath, timestamp, width);
        return success ? outputPath : null;
    }

    public async Task<List<string>> GetThumbnailStripAsync(string videoPath, int count, TimeSpan duration, int width = 160)
    {
        var thumbnails = new List<string>();
        if (count <= 0 || duration.TotalSeconds <= 0) return thumbnails;

        var interval = duration.TotalSeconds / count;

        for (int i = 0; i < count; i++)
        {
            var timestamp = TimeSpan.FromSeconds(i * interval);
            var thumb = await GetThumbnailAsync(videoPath, timestamp, width);
            if (thumb != null) thumbnails.Add(thumb);
        }

        return thumbnails;
    }

    public void ClearCache()
    {
        try
        {
            if (Directory.Exists(_cacheDir))
                Directory.Delete(_cacheDir, true);
            Directory.CreateDirectory(_cacheDir);
        }
        catch { }
    }

    private static string GetFileHash(string filePath)
    {
        // Deterministic hash based on path, size and last write time.
        // Uses SHA256 instead of string.GetHashCode() which is non-deterministic in .NET Core.
        var info = new FileInfo(filePath);
        var hashInput = $"{filePath}_{info.Length}_{info.LastWriteTimeUtc.Ticks}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(hashInput));
        return Convert.ToHexString(bytes, 0, 4);
    }
}

/// <summary>
/// Detects available hardware acceleration capabilities.
/// </summary>
public class HardwareDetector
{
    private List<string>? _cachedAccelerators;
    private List<string>? _cachedEncoders;

    public async Task<List<string>> GetAcceleratorsAsync()
    {
        if (_cachedAccelerators != null) return _cachedAccelerators;

        var probe = new Core.FFprobeEngine();
        _cachedAccelerators = await probe.GetHardwareAcceleratorsAsync();
        return _cachedAccelerators;
    }

    public async Task<List<string>> GetEncodersAsync()
    {
        if (_cachedEncoders != null) return _cachedEncoders;

        var probe = new Core.FFprobeEngine();
        _cachedEncoders = await probe.GetEncodersAsync();
        return _cachedEncoders;
    }

    public async Task<bool> HasNvencAsync()
    {
        var encoders = await GetEncodersAsync();
        return encoders.Any(e => e.Contains("nvenc"));
    }

    public async Task<bool> HasQsvAsync()
    {
        var encoders = await GetEncodersAsync();
        return encoders.Any(e => e.Contains("qsv"));
    }

    public async Task<bool> HasAmfAsync()
    {
        var encoders = await GetEncodersAsync();
        return encoders.Any(e => e.Contains("amf"));
    }

    public async Task<string> GetBestH264EncoderAsync()
    {
        if (await HasNvencAsync()) return "h264_nvenc";
        if (await HasQsvAsync()) return "h264_qsv";
        if (await HasAmfAsync()) return "h264_amf";
        return "libx264";
    }

    public async Task<string> GetBestH265EncoderAsync()
    {
        if (await HasNvencAsync()) return "hevc_nvenc";
        if (await HasQsvAsync()) return "hevc_qsv";
        if (await HasAmfAsync()) return "hevc_amf";
        return "libx265";
    }
}

/// <summary>
/// Save/load project files.
/// </summary>
public class ProjectService
{
    public void SaveProject(ProjectFile project, string filePath)
    {
        project.Modified = DateTime.UtcNow;
        var json = JsonConvert.SerializeObject(project, Formatting.Indented);
        File.WriteAllText(filePath, json);
    }

    public ProjectFile? LoadProject(string filePath)
    {
        if (!File.Exists(filePath)) return null;
        var json = File.ReadAllText(filePath);
        return JsonConvert.DeserializeObject<ProjectFile>(json);
    }
}
