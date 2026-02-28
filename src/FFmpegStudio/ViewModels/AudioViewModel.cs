using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

public partial class AudioViewModel : ObservableObject
{
    private readonly FFmpegEngine _engine = new();

    [ObservableProperty] private MediaInfo? _mediaInfo;

    // Audio filters
    public ObservableCollection<FilterEntry> ActiveFilters { get; } = [];
    public ObservableCollection<FilterTemplate> AvailableFilters { get; } = [];
    public ObservableCollection<string> FilterCategories { get; } = [];

    // Quick operations
    [ObservableProperty] private string _operation = "Extract"; // Extract, Filters, Volume, Normalize
    [ObservableProperty] private string _extractFormat = "mp3";
    [ObservableProperty] private string _extractBitrate = "320k";
    [ObservableProperty] private double _volumeLevel = 1.0;
    [ObservableProperty] private double _normalizeTarget = -24; // LUFS

    [ObservableProperty] private string _outputPath = "";
    [ObservableProperty] private bool _isProcessing;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";

    public string[] ExtractFormats => ["mp3", "aac", "flac", "wav", "opus", "ogg", "m4a", "wma"];
    public string[] ExtractBitrates => ["64k", "96k", "128k", "192k", "256k", "320k"];

    public AudioViewModel()
    {
        var templates = FilterTemplates.AudioFilterTemplates;
        foreach (var t in templates) AvailableFilters.Add(t);

        var categories = templates.Select(t => t.Category).Distinct().ToList();
        FilterCategories.Add("All");
        foreach (var c in categories) FilterCategories.Add(c);
    }

    public void LoadMediaInfo(MediaInfo info)
    {
        MediaInfo = info;
        var dir = Path.GetDirectoryName(info.FilePath) ?? "";
        var name = Path.GetFileNameWithoutExtension(info.FileName);
        OutputPath = Path.Combine(dir, $"{name}_audio.mp3");
    }

    [RelayCommand]
    private void AddFilter(FilterTemplate? template)
    {
        if (template == null) return;
        var entry = new FilterEntry
        {
            Name = template.Name, DisplayName = template.DisplayName,
            Category = template.Category, IsEnabled = true
        };
        foreach (var p in template.Parameters) entry.Parameters[p.Key] = p.DefaultValue;
        ActiveFilters.Add(entry);
    }

    [RelayCommand]
    private void RemoveFilter(FilterEntry? entry)
    {
        if (entry != null) ActiveFilters.Remove(entry);
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dialog = new SaveFileDialog { Title = "Save Audio", Filter = "All Files|*.*" };
        if (dialog.ShowDialog() == true) OutputPath = dialog.FileName;
    }

    partial void OnExtractFormatChanged(string value)
    {
        if (MediaInfo == null) return;
        var dir = Path.GetDirectoryName(MediaInfo.FilePath) ?? "";
        var name = Path.GetFileNameWithoutExtension(MediaInfo.FileName);
        OutputPath = Path.Combine(dir, $"{name}_audio.{value}");
    }

    [RelayCommand]
    private async Task ProcessAudioAsync()
    {
        if (MediaInfo == null) return;

        IsProcessing = true;
        Progress = 0;

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                Progress = e.Percentage ?? 0;
                ProgressText = $"{e.Percentage:F1}%";
            });
        }

        try
        {
            var builder = new CommandBuilder().HideBanner().Overwrite()
                .Input(MediaInfo.FilePath);

            switch (Operation)
            {
                case "Extract":
                    var codecMap = new Dictionary<string, string>
                    {
                        ["mp3"] = "libmp3lame", ["aac"] = "aac", ["flac"] = "flac",
                        ["wav"] = "pcm_s16le", ["opus"] = "libopus", ["ogg"] = "libvorbis",
                        ["m4a"] = "aac", ["wma"] = "wmav2"
                    };
                    builder.NoVideo()
                        .AudioCodec(codecMap.GetValueOrDefault(ExtractFormat, "libmp3lame"))
                        .AudioBitrate(ExtractBitrate);
                    break;

                case "Volume":
                    builder.NoVideo()
                        .AudioFilter($"volume={VolumeLevel:F2}")
                        .AudioCodec("libmp3lame").AudioBitrate("320k");
                    break;

                case "Normalize":
                    builder.NoVideo()
                        .AudioFilter($"loudnorm=I={NormalizeTarget}:TP=-2:LRA=7")
                        .AudioCodec("libmp3lame").AudioBitrate("320k");
                    break;

                case "Filters":
                    builder.NoVideo();
                    if (ActiveFilters.Count > 0)
                    {
                        var chain = new FilterChain { AudioFilters = [.. ActiveFilters] };
                        var filterStr = chain.BuildAudioFilterString();
                        if (!string.IsNullOrEmpty(filterStr))
                            builder.AudioFilter(filterStr);
                    }
                    builder.AudioCodec("libmp3lame").AudioBitrate("320k");
                    break;
            }

            builder.OutputFile(OutputPath);

            _engine.ProgressChanged += OnProgress;

            var result = await _engine.ExecuteAsync(builder.Build(), MediaInfo.Duration);
            ProgressText = result.Success ? "Complete!" : "Error";
            if (result.Success) Progress = 100;
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
            IsProcessing = false;
        }
    }

    [RelayCommand]
    private void CancelProcessing() { _engine.Cancel(); IsProcessing = false; }
}
