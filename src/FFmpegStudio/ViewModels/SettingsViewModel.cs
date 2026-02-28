using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Services;
using System.Collections.ObjectModel;
using System.IO;
using Newtonsoft.Json;

namespace FFmpegStudio.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly HardwareDetector _hwDetector;
    private readonly string _settingsPath;

    // General
    [ObservableProperty] private string _defaultOutputDirectory = "";
    [ObservableProperty] private bool _confirmOverwrite = true;
    [ObservableProperty] private bool _showNotificationOnComplete = true;
    [ObservableProperty] private bool _minimizeToTray;
    [ObservableProperty] private string _theme = "Dark"; // Dark, Light (for future use)
    [ObservableProperty] private string _language = "English";
    [ObservableProperty] private bool _checkForUpdates = true;

    // Performance
    [ObservableProperty] private int _threadCount;
    [ObservableProperty] private string _preferredHwAccel = "auto"; // auto, nvenc, qsv, amf, none
    [ObservableProperty] private int _thumbnailCacheMaxMB = 500;
    [ObservableProperty] private string _tempDirectory = "";
    [ObservableProperty] private bool _deleteTempsOnExit = true;
    [ObservableProperty] private int _maxConcurrentJobs = 1;

    // Default encoding
    [ObservableProperty] private string _defaultVideoCodec = "libx264";
    [ObservableProperty] private string _defaultPreset = "medium";
    [ObservableProperty] private int _defaultCrf = 23;
    [ObservableProperty] private string _defaultAudioCodec = "aac";
    [ObservableProperty] private string _defaultAudioBitrate = "128k";
    [ObservableProperty] private string _defaultContainer = "mp4";

    // FFmpeg paths
    [ObservableProperty] private string _ffmpegPath = "";
    [ObservableProperty] private string _ffprobePath = "";
    [ObservableProperty] private bool _useEmbeddedBinaries = true;
    [ObservableProperty] private string _ffmpegVersion = "";

    // Hardware info (read-only)
    public ObservableCollection<string> DetectedAccelerators { get; } = [];
    public ObservableCollection<string> DetectedEncoders { get; } = [];
    [ObservableProperty] private bool _hasNvenc;
    [ObservableProperty] private bool _hasQsv;
    [ObservableProperty] private bool _hasAmf;
    [ObservableProperty] private string _bestH264Encoder = "libx264";
    [ObservableProperty] private string _bestH265Encoder = "libx265";
    [ObservableProperty] private bool _isDetectingHardware;

    // Keyboard shortcuts
    public ObservableCollection<KeyboardShortcut> Shortcuts { get; } = [];

    // Logging
    [ObservableProperty] private bool _enableLogging = true;
    [ObservableProperty] private string _logLevel = "Info";
    [ObservableProperty] private string _logDirectory = "";

    public string[] HwAccelOptions => ["auto", "nvenc", "qsv", "amf", "none"];
    public string[] VideoCodecOptions => ["libx264", "libx265", "libsvtav1", "libvpx-vp9", "prores_ks"];
    public string[] PresetOptions => ["ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow"];
    public string[] AudioCodecOptions => ["aac", "libmp3lame", "libopus", "flac", "pcm_s16le"];
    public string[] AudioBitrateOptions => ["64k", "96k", "128k", "192k", "256k", "320k"];
    public string[] ContainerOptions => ["mp4", "mkv", "mov", "avi", "webm", "ts"];
    public string[] LogLevels => ["Debug", "Info", "Warning", "Error"];
    public string[] ThemeOptions => ["Dark", "Light"];

    public SettingsViewModel(HardwareDetector hwDetector)
    {
        _hwDetector = hwDetector;

        _settingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FFmpegStudio", "settings.json");

        _tempDirectory = Path.Combine(Path.GetTempPath(), "FFmpegStudio");
        _logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "FFmpegStudio", "logs");

        _threadCount = Environment.ProcessorCount;
        _ffmpegPath = BinaryExtractor.IsInitialized ? BinaryExtractor.FFmpegPath : "Not found";
        _ffprobePath = BinaryExtractor.IsInitialized ? BinaryExtractor.FFprobePath : "Not found";

        InitializeShortcuts();
        LoadSettings();
    }

    [RelayCommand]
    private async Task DetectHardwareAsync()
    {
        IsDetectingHardware = true;
        DetectedAccelerators.Clear();
        DetectedEncoders.Clear();

        try
        {
            var accels = await _hwDetector.GetAcceleratorsAsync();
            foreach (var a in accels) DetectedAccelerators.Add(a);

            var encoders = await _hwDetector.GetEncodersAsync();
            // Show only hardware encoders
            var hwEncoders = encoders.Where(e =>
                e.Contains("nvenc") || e.Contains("qsv") || e.Contains("amf") ||
                e.Contains("videotoolbox") || e.Contains("vaapi") || e.Contains("v4l2m2m"));
            foreach (var e in hwEncoders) DetectedEncoders.Add(e);

            HasNvenc = await _hwDetector.HasNvencAsync();
            HasQsv = await _hwDetector.HasQsvAsync();
            HasAmf = await _hwDetector.HasAmfAsync();
            BestH264Encoder = await _hwDetector.GetBestH264EncoderAsync();
            BestH265Encoder = await _hwDetector.GetBestH265EncoderAsync();

            // Get FFmpeg version
            var engine = new FFmpegEngine();
            var versionOutput = await engine.ExecuteSimpleAsync("-version");
            if (!string.IsNullOrEmpty(versionOutput))
            {
                var firstLine = versionOutput.Split('\n').FirstOrDefault() ?? "";
                FfmpegVersion = firstLine.Trim();
            }
        }
        catch (Exception ex)
        {
            FfmpegVersion = $"Error: {ex.Message}";
        }
        finally
        {
            IsDetectingHardware = false;
        }
    }

    [RelayCommand]
    private void BrowseDefaultOutput()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select Default Output Directory"
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            DefaultOutputDirectory = dialog.SelectedPath;
    }

    [RelayCommand]
    private void BrowseTempDirectory()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select Temp Directory"
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            TempDirectory = dialog.SelectedPath;
    }

    [RelayCommand]
    private void BrowseCustomFfmpeg()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Select FFmpeg Executable",
            Filter = "Executables|*.exe|All Files|*.*",
            FileName = "ffmpeg.exe"
        };
        if (dialog.ShowDialog() == true)
            FfmpegPath = dialog.FileName;
    }

    [RelayCommand]
    private void ClearThumbnailCache()
    {
        try
        {
            var cacheDir = Path.Combine(Path.GetTempPath(), "FFmpegStudio", "thumbnails");
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, true);
                Directory.CreateDirectory(cacheDir);
            }
        }
        catch { }
    }

    [RelayCommand]
    private void ClearTempFiles()
    {
        try
        {
            if (Directory.Exists(TempDirectory))
            {
                var files = Directory.GetFiles(TempDirectory, "*", SearchOption.AllDirectories);
                foreach (var f in files)
                {
                    try { File.Delete(f); } catch { }
                }
            }
        }
        catch { }
    }

    [RelayCommand]
    private void OpenLogDirectory()
    {
        Directory.CreateDirectory(LogDirectory);
        System.Diagnostics.Process.Start("explorer.exe", LogDirectory);
    }

    [RelayCommand]
    private void ResetToDefaults()
    {
        DefaultOutputDirectory = "";
        ConfirmOverwrite = true;
        ShowNotificationOnComplete = true;
        MinimizeToTray = false;
        Theme = "Dark";
        CheckForUpdates = true;
        ThreadCount = Environment.ProcessorCount;
        PreferredHwAccel = "auto";
        ThumbnailCacheMaxMB = 500;
        TempDirectory = Path.Combine(Path.GetTempPath(), "FFmpegStudio");
        DeleteTempsOnExit = true;
        MaxConcurrentJobs = 1;
        DefaultVideoCodec = "libx264";
        DefaultPreset = "medium";
        DefaultCrf = 23;
        DefaultAudioCodec = "aac";
        DefaultAudioBitrate = "128k";
        DefaultContainer = "mp4";
        UseEmbeddedBinaries = true;
        EnableLogging = true;
        LogLevel = "Info";
        InitializeShortcuts();
    }

    [RelayCommand]
    private void SaveSettings()
    {
        try
        {
            var dir = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var data = new SettingsData
            {
                DefaultOutputDirectory = DefaultOutputDirectory,
                ConfirmOverwrite = ConfirmOverwrite,
                ShowNotificationOnComplete = ShowNotificationOnComplete,
                MinimizeToTray = MinimizeToTray,
                Theme = Theme,
                Language = Language,
                CheckForUpdates = CheckForUpdates,
                ThreadCount = ThreadCount,
                PreferredHwAccel = PreferredHwAccel,
                ThumbnailCacheMaxMB = ThumbnailCacheMaxMB,
                TempDirectory = TempDirectory,
                DeleteTempsOnExit = DeleteTempsOnExit,
                MaxConcurrentJobs = MaxConcurrentJobs,
                DefaultVideoCodec = DefaultVideoCodec,
                DefaultPreset = DefaultPreset,
                DefaultCrf = DefaultCrf,
                DefaultAudioCodec = DefaultAudioCodec,
                DefaultAudioBitrate = DefaultAudioBitrate,
                DefaultContainer = DefaultContainer,
                UseEmbeddedBinaries = UseEmbeddedBinaries,
                CustomFfmpegPath = UseEmbeddedBinaries ? "" : FfmpegPath,
                EnableLogging = EnableLogging,
                LogLevel = LogLevel,
                Shortcuts = [.. Shortcuts]
            };

            var json = JsonConvert.SerializeObject(data, Formatting.Indented);
            File.WriteAllText(_settingsPath, json);
        }
        catch { }
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(_settingsPath)) return;

            var json = File.ReadAllText(_settingsPath);
            var data = JsonConvert.DeserializeObject<SettingsData>(json);
            if (data == null) return;

            DefaultOutputDirectory = data.DefaultOutputDirectory;
            ConfirmOverwrite = data.ConfirmOverwrite;
            ShowNotificationOnComplete = data.ShowNotificationOnComplete;
            MinimizeToTray = data.MinimizeToTray;
            Theme = data.Theme;
            Language = data.Language;
            CheckForUpdates = data.CheckForUpdates;
            ThreadCount = data.ThreadCount > 0 ? data.ThreadCount : Environment.ProcessorCount;
            PreferredHwAccel = data.PreferredHwAccel;
            ThumbnailCacheMaxMB = data.ThumbnailCacheMaxMB;
            if (!string.IsNullOrEmpty(data.TempDirectory)) TempDirectory = data.TempDirectory;
            DeleteTempsOnExit = data.DeleteTempsOnExit;
            MaxConcurrentJobs = data.MaxConcurrentJobs > 0 ? data.MaxConcurrentJobs : 1;
            DefaultVideoCodec = data.DefaultVideoCodec;
            DefaultPreset = data.DefaultPreset;
            DefaultCrf = data.DefaultCrf;
            DefaultAudioCodec = data.DefaultAudioCodec;
            DefaultAudioBitrate = data.DefaultAudioBitrate;
            DefaultContainer = data.DefaultContainer;
            UseEmbeddedBinaries = data.UseEmbeddedBinaries;
            if (!data.UseEmbeddedBinaries && !string.IsNullOrEmpty(data.CustomFfmpegPath))
                FfmpegPath = data.CustomFfmpegPath;
            EnableLogging = data.EnableLogging;
            LogLevel = data.LogLevel;

            if (data.Shortcuts is { Count: > 0 })
            {
                Shortcuts.Clear();
                foreach (var s in data.Shortcuts) Shortcuts.Add(s);
            }
        }
        catch { }
    }

    private void InitializeShortcuts()
    {
        Shortcuts.Clear();
        Shortcuts.Add(new KeyboardShortcut { Action = "Open File", Keys = "Ctrl+O" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Save Project", Keys = "Ctrl+S" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Export/Render", Keys = "Ctrl+E" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Undo", Keys = "Ctrl+Z" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Redo", Keys = "Ctrl+Y" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Play/Pause", Keys = "Space" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Step Forward", Keys = "Right" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Step Backward", Keys = "Left" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Go to Start", Keys = "Home" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Go to End", Keys = "End" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Split at Playhead", Keys = "S" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Delete Selected", Keys = "Delete" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Zoom In", Keys = "Ctrl+Plus" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Zoom Out", Keys = "Ctrl+Minus" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Zoom to Fit", Keys = "Ctrl+0" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Toggle Snap", Keys = "N" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Add Marker", Keys = "M" });
        Shortcuts.Add(new KeyboardShortcut { Action = "Toggle Full Screen", Keys = "F11" });
    }
}

/// <summary>
/// Serializable settings data.
/// </summary>
public class SettingsData
{
    public string DefaultOutputDirectory { get; set; } = "";
    public bool ConfirmOverwrite { get; set; } = true;
    public bool ShowNotificationOnComplete { get; set; } = true;
    public bool MinimizeToTray { get; set; }
    public string Theme { get; set; } = "Dark";
    public string Language { get; set; } = "English";
    public bool CheckForUpdates { get; set; } = true;
    public int ThreadCount { get; set; }
    public string PreferredHwAccel { get; set; } = "auto";
    public int ThumbnailCacheMaxMB { get; set; } = 500;
    public string TempDirectory { get; set; } = "";
    public bool DeleteTempsOnExit { get; set; } = true;
    public int MaxConcurrentJobs { get; set; } = 1;
    public string DefaultVideoCodec { get; set; } = "libx264";
    public string DefaultPreset { get; set; } = "medium";
    public int DefaultCrf { get; set; } = 23;
    public string DefaultAudioCodec { get; set; } = "aac";
    public string DefaultAudioBitrate { get; set; } = "128k";
    public string DefaultContainer { get; set; } = "mp4";
    public bool UseEmbeddedBinaries { get; set; } = true;
    public string CustomFfmpegPath { get; set; } = "";
    public bool EnableLogging { get; set; } = true;
    public string LogLevel { get; set; } = "Info";
    public List<KeyboardShortcut> Shortcuts { get; set; } = [];
}

/// <summary>
/// A keyboard shortcut binding.
/// </summary>
public class KeyboardShortcut
{
    public string Action { get; set; } = "";
    public string Keys { get; set; } = "";
}
