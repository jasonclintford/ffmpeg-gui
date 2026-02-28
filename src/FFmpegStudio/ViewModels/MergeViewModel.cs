using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

public partial class MergeViewModel : ObservableObject
{
    private readonly FFmpegEngine _engine = new();

    public ObservableCollection<MediaInfo> Files { get; } = [];

    [ObservableProperty] private string _outputPath = "";
    [ObservableProperty] private bool _useConcat = true; // demuxer concat (fast, same codec)
    [ObservableProperty] private bool _useReEncode; // filter concat (re-encode, different codecs)
    [ObservableProperty] private string _transitionType = "none";
    [ObservableProperty] private double _transitionDuration = 1.0;
    [ObservableProperty] private string _estimatedSize = "";
    [ObservableProperty] private string _totalDuration = "";
    [ObservableProperty] private bool _isMerging;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";

    public string[] TransitionTypes => ["none", .. TransitionInfo.AvailableTransitions];

    public void AddFile(MediaInfo info)
    {
        Files.Add(info);
        UpdateEstimates();
    }

    [RelayCommand]
    private void RemoveFile(MediaInfo? info)
    {
        if (info != null) Files.Remove(info);
        UpdateEstimates();
    }

    [RelayCommand]
    private void MoveUp(MediaInfo? info)
    {
        if (info == null) return;
        var idx = Files.IndexOf(info);
        if (idx > 0) Files.Move(idx, idx - 1);
    }

    [RelayCommand]
    private void MoveDown(MediaInfo? info)
    {
        if (info == null) return;
        var idx = Files.IndexOf(info);
        if (idx < Files.Count - 1) Files.Move(idx, idx + 1);
    }

    [RelayCommand]
    private void ClearFiles()
    {
        Files.Clear();
        UpdateEstimates();
    }

    private void UpdateEstimates()
    {
        if (Files.Count == 0)
        {
            EstimatedSize = "0 B";
            TotalDuration = "00:00";
            return;
        }

        var totalDur = TimeSpan.Zero;
        long totalSize = 0;
        foreach (var f in Files)
        {
            totalDur += f.Duration;
            totalSize += f.FileSize;
        }
        TotalDuration = totalDur.ToString(@"hh\:mm\:ss");
        EstimatedSize = FileSizeEstimator.FormatFileSize(totalSize);

        if (string.IsNullOrEmpty(OutputPath) && Files.Count > 0)
        {
            var dir = Path.GetDirectoryName(Files[0].FilePath) ?? "";
            var ext = Path.GetExtension(Files[0].FileName);
            OutputPath = Path.Combine(dir, $"merged{ext}");
        }
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Merged File",
            FileName = Path.GetFileName(OutputPath),
            Filter = "All Files|*.*"
        };
        if (dialog.ShowDialog() == true) OutputPath = dialog.FileName;
    }

    [RelayCommand]
    private async Task MergeAsync()
    {
        if (Files.Count < 2 || string.IsNullOrEmpty(OutputPath)) return;

        IsMerging = true;
        Progress = 0;

        try
        {
            if (UseConcat && TransitionType == "none")
            {
                // Fast concat via demuxer
                await ConcatDemuxerAsync();
            }
            else
            {
                // Re-encode with optional transitions
                await ConcatFilterAsync();
            }
        }
        catch (Exception ex)
        {
            ProgressText = $"Error: {ex.Message}";
        }
        finally
        {
            IsMerging = false;
        }
    }

    private async Task ConcatDemuxerAsync()
    {
        // Create temp concat file
        var concatFile = Path.GetTempFileName();
        var lines = Files.Select(f => $"file '{f.FilePath.Replace("'", "'\\''")}'");
        await File.WriteAllLinesAsync(concatFile, lines);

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
            var builder = new CommandBuilder()
                .HideBanner().Overwrite()
                .Custom($"-f concat -safe 0")
                .Input(concatFile)
                .VideoCodec("copy").AudioCodec("copy")
                .OutputFile(OutputPath);

            var totalDur = Files.Aggregate(TimeSpan.Zero, (sum, f) => sum + f.Duration);

            _engine.ProgressChanged += OnProgress;

            var result = await _engine.ExecuteAsync(builder.Build(), totalDur);
            ProgressText = result.Success ? "Merge complete!" : $"Error: {result.ErrorOutput.Split('\n').LastOrDefault()?.Trim()}";
            if (result.Success) Progress = 100;
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
            File.Delete(concatFile);
        }
    }

    private async Task ConcatFilterAsync()
    {
        var builder = new CommandBuilder().HideBanner().Overwrite();

        // Add all inputs
        foreach (var f in Files)
            builder.Input(f.FilePath);

        // Build filter complex
        var filterParts = new List<string>();
        var inputCount = Files.Count;

        if (TransitionType != "none" && inputCount >= 2)
        {
            // Normalize all inputs first
            for (int i = 0; i < inputCount; i++)
            {
                filterParts.Add($"[{i}:v]scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2,setsar=1,fps=30[v{i}]");
                filterParts.Add($"[{i}:a]aformat=sample_rates=48000:channel_layouts=stereo[a{i}]");
            }

            // Chain xfade transitions
            var currentVideo = "[v0]";
            var currentAudio = "[a0]";
            var offset = Files[0].Duration.TotalSeconds - TransitionDuration;

            for (int i = 1; i < inputCount; i++)
            {
                var outV = i < inputCount - 1 ? $"[xv{i}]" : "[outv]";
                var outA = i < inputCount - 1 ? $"[xa{i}]" : "[outa]";
                filterParts.Add($"{currentVideo}[v{i}]xfade=transition={TransitionType}:duration={TransitionDuration}:offset={offset:F3}{outV}");
                filterParts.Add($"{currentAudio}[a{i}]acrossfade=d={TransitionDuration}{outA}");
                currentVideo = outV;
                currentAudio = outA;

                if (i < inputCount - 1)
                    offset += Files[i].Duration.TotalSeconds - TransitionDuration;
            }
        }
        else
        {
            // Simple concat filter
            var inputs = string.Join("", Enumerable.Range(0, inputCount).Select(i => $"[{i}:v][{i}:a]"));
            filterParts.Add($"{inputs}concat=n={inputCount}:v=1:a=1[outv][outa]");
        }

        foreach (var part in filterParts) builder.FilterComplex(part);

        builder.Map("[outv]").Map("[outa]")
            .VideoCodec("libx264").Crf(20).Preset("fast")
            .AudioCodec("aac").AudioBitrate("192k")
            .OutputFile(OutputPath);

        var totalDur = Files.Aggregate(TimeSpan.Zero, (sum, f) => sum + f.Duration);

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                Progress = e.Percentage ?? 0;
                ProgressText = $"{e.Percentage:F1}% | Speed: {e.Speed:F1}x";
            });
        }

        _engine.ProgressChanged += OnProgress;

        try
        {
            var result = await _engine.ExecuteAsync(builder.Build(), totalDur);
            ProgressText = result.Success ? "Merge complete!" : $"Error: {result.ErrorOutput.Split('\n').LastOrDefault()?.Trim()}";
            if (result.Success) Progress = 100;
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
        }
    }

    [RelayCommand]
    private void CancelMerge()
    {
        _engine.Cancel();
        IsMerging = false;
        ProgressText = "Cancelled";
    }
}
