using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using FFmpegStudio.Services;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

public partial class CutTrimViewModel : ObservableObject
{
    private readonly ThumbnailService _thumbnailService;
    private readonly FFmpegEngine _engine = new();

    [ObservableProperty] private MediaInfo? _mediaInfo;
    [ObservableProperty] private TimeSpan _startTime;
    [ObservableProperty] private TimeSpan _endTime;
    [ObservableProperty] private TimeSpan _duration;
    [ObservableProperty] private double _startSeconds;
    [ObservableProperty] private double _endSeconds;
    [ObservableProperty] private double _totalSeconds;

    // Segments for multi-cut
    public ObservableCollection<CutSegment> Segments { get; } = [];

    [ObservableProperty] private bool _smartCut = true; // keyframe-aligned fast copy
    [ObservableProperty] private bool _exactCut; // re-encode for frame-accurate
    [ObservableProperty] private string _outputPath = "";
    [ObservableProperty] private string _estimatedSize = "";
    [ObservableProperty] private bool _isCutting;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";

    // Thumbnail strip
    public ObservableCollection<string> Thumbnails { get; } = [];

    public CutTrimViewModel(ThumbnailService thumbnailService)
    {
        _thumbnailService = thumbnailService;
    }

    public void LoadMediaInfo(MediaInfo info)
    {
        MediaInfo = info;
        StartTime = TimeSpan.Zero;
        EndTime = info.Duration;
        Duration = info.Duration;
        TotalSeconds = info.Duration.TotalSeconds;
        StartSeconds = 0;
        EndSeconds = TotalSeconds;

        Segments.Clear();
        Segments.Add(new CutSegment { Start = TimeSpan.Zero, End = info.Duration, IsKeep = true });

        UpdateOutputPath();
        UpdateEstimatedSize();
        _ = LoadThumbnailsAsync();
    }

    private async Task LoadThumbnailsAsync()
    {
        if (MediaInfo == null) return;

        var dispatcher = System.Windows.Application.Current?.Dispatcher;

        dispatcher?.Invoke(() => Thumbnails.Clear());

        var thumbs = await _thumbnailService.GetThumbnailStripAsync(
            MediaInfo.FilePath, 20, MediaInfo.Duration, 160);

        if (dispatcher != null)
            dispatcher.Invoke(() => { foreach (var t in thumbs) Thumbnails.Add(t); });
        else
            foreach (var t in thumbs) Thumbnails.Add(t);
    }

    partial void OnStartSecondsChanged(double value)
    {
        StartTime = TimeSpan.FromSeconds(value);
        Duration = EndTime - StartTime;
        UpdateEstimatedSize();
    }

    partial void OnEndSecondsChanged(double value)
    {
        EndTime = TimeSpan.FromSeconds(value);
        Duration = EndTime - StartTime;
        UpdateEstimatedSize();
    }

    private void UpdateEstimatedSize()
    {
        if (MediaInfo == null) return;

        var cutDuration = EndTime - StartTime;
        if (cutDuration.TotalSeconds <= 0) { EstimatedSize = "0 B"; return; }

        var ratio = cutDuration.TotalSeconds / MediaInfo.Duration.TotalSeconds;
        var estimated = (long)(MediaInfo.FileSize * ratio);
        EstimatedSize = FileSizeEstimator.FormatFileSize(estimated);
    }

    private void UpdateOutputPath()
    {
        if (MediaInfo == null) return;
        var dir = Path.GetDirectoryName(MediaInfo.FilePath) ?? "";
        var name = Path.GetFileNameWithoutExtension(MediaInfo.FileName);
        var ext = Path.GetExtension(MediaInfo.FileName);
        OutputPath = Path.Combine(dir, $"{name}_cut{ext}");
    }

    [RelayCommand]
    private void AddSegment()
    {
        if (MediaInfo == null) return;
        Segments.Add(new CutSegment
        {
            Start = StartTime,
            End = EndTime,
            IsKeep = true
        });
    }

    [RelayCommand]
    private void RemoveSegment(CutSegment? segment)
    {
        if (segment != null) Segments.Remove(segment);
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Cut File",
            FileName = Path.GetFileName(OutputPath),
            Filter = "All Files|*.*"
        };
        if (dialog.ShowDialog() == true)
            OutputPath = dialog.FileName;
    }

    [RelayCommand]
    private async Task CutAsync()
    {
        if (MediaInfo == null || string.IsNullOrEmpty(OutputPath)) return;

        IsCutting = true;
        Progress = 0;

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                Progress = e.Percentage ?? 0;
                ProgressText = $"{e.Percentage:F1}% | Speed: {e.Speed:F1}x";
            });
        }

        try
        {
            var builder = new CommandBuilder().HideBanner().Overwrite();

            if (SmartCut)
            {
                // Stream copy (fast, keyframe-aligned)
                builder.InputWithSeek(MediaInfo.FilePath, StartTime, EndTime - StartTime)
                    .VideoCodec("copy")
                    .AudioCodec("copy");
            }
            else
            {
                // Re-encode (exact, frame-accurate)
                builder.InputWithSeek(MediaInfo.FilePath, StartTime, EndTime - StartTime)
                    .VideoCodec("libx264").Crf(18).Preset("fast")
                    .AudioCodec("aac").AudioBitrate("192k");
            }

            builder.OutputFile(OutputPath);

            _engine.ProgressChanged += OnProgress;

            var result = await _engine.ExecuteAsync(builder.Build(), EndTime - StartTime);

            ProgressText = result.Success ? "Cut complete!" : $"Error: {result.ErrorOutput.Split('\n').LastOrDefault()?.Trim() ?? "Unknown"}";
            if (result.Success) Progress = 100;
        }
        catch (Exception ex)
        {
            ProgressText = $"Error: {ex.Message}";
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
            IsCutting = false;
        }
    }

    [RelayCommand]
    private void CancelCut()
    {
        _engine.Cancel();
        IsCutting = false;
        ProgressText = "Cancelled";
    }
}

public class CutSegment : ObservableObject
{
    private TimeSpan _start;
    private TimeSpan _end;
    private bool _isKeep = true;

    public TimeSpan Start { get => _start; set => SetProperty(ref _start, value); }
    public TimeSpan End { get => _end; set => SetProperty(ref _end, value); }
    public bool IsKeep { get => _isKeep; set => SetProperty(ref _isKeep, value); }

    public TimeSpan Duration => End - Start;
}
