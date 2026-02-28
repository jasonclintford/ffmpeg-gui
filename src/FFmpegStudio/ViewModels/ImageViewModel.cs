using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

public partial class ImageViewModel : ObservableObject
{
    private readonly FFmpegEngine _engine = new();

    [ObservableProperty] private MediaInfo? _mediaInfo;
    [ObservableProperty] private string _operation = "ExtractFrames"; // ExtractFrames, GIF, Slideshow, Thumbnail, Convert

    // Frame extraction
    [ObservableProperty] private string _extractMode = "Interval"; // Interval, Timestamp, Keyframes, SceneChange
    [ObservableProperty] private double _extractInterval = 1.0; // seconds
    [ObservableProperty] private string _extractTimestamp = "00:00:01";
    [ObservableProperty] private string _imageFormat = "jpg";
    [ObservableProperty] private int _imageQuality = 2; // 2-31 for jpg

    // GIF
    [ObservableProperty] private int _gifFps = 15;
    [ObservableProperty] private int _gifWidth = 480;
    [ObservableProperty] private TimeSpan _gifStart;
    [ObservableProperty] private TimeSpan _gifDuration = TimeSpan.FromSeconds(5);
    [ObservableProperty] private bool _gifOptimizePalette = true;

    // Slideshow
    [ObservableProperty] private double _slideDuration = 3.0;
    [ObservableProperty] private int _slideWidth = 1920;
    [ObservableProperty] private int _slideHeight = 1080;
    [ObservableProperty] private double _slideFps = 30;

    [ObservableProperty] private string _outputPath = "";
    [ObservableProperty] private bool _isProcessing;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";

    public string[] ImageFormats => ["jpg", "png", "bmp", "tiff", "webp"];

    public void LoadMediaInfo(MediaInfo info)
    {
        MediaInfo = info;
        GifDuration = info.Duration.TotalSeconds > 5 ? TimeSpan.FromSeconds(5) : info.Duration;

        var dir = Path.GetDirectoryName(info.FilePath) ?? "";
        var name = Path.GetFileNameWithoutExtension(info.FileName);
        OutputPath = Path.Combine(dir, $"{name}_frames");
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        if (Operation == "GIF")
        {
            var dialog = new SaveFileDialog { Title = "Save GIF", Filter = "GIF|*.gif", FileName = "output.gif" };
            if (dialog.ShowDialog() == true) OutputPath = dialog.FileName;
        }
        else
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Select output folder" };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                OutputPath = dialog.SelectedPath;
        }
    }

    [RelayCommand]
    private async Task ProcessAsync()
    {
        if (MediaInfo == null) return;

        IsProcessing = true;
        Progress = 0;

        try
        {
            switch (Operation)
            {
                case "ExtractFrames": await ExtractFramesAsync(); break;
                case "GIF": await CreateGifAsync(); break;
                case "Thumbnail": await ExtractThumbnailAsync(); break;
            }
        }
        catch (Exception ex)
        {
            ProgressText = $"Error: {ex.Message}";
        }
        finally { IsProcessing = false; }
    }

    private async Task ExtractFramesAsync()
    {
        if (MediaInfo == null) return;
        Directory.CreateDirectory(OutputPath);

        var builder = new CommandBuilder().HideBanner().Overwrite()
            .Input(MediaInfo.FilePath);

        var outFile = Path.Combine(OutputPath, $"frame_%04d.{ImageFormat}");

        switch (ExtractMode)
        {
            case "Interval":
                builder.VideoFilter($"fps=1/{ExtractInterval:F1}");
                break;
            case "Keyframes":
                builder.VideoFilter("select='eq(pict_type\\,I)'");
                builder.Custom("-vsync vfr");
                break;
            case "SceneChange":
                builder.VideoFilter("select='gt(scene\\,0.3)'");
                builder.Custom("-vsync vfr");
                break;
        }

        builder.Custom($"-q:v {ImageQuality}").OutputFile(outFile);

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                Progress = e.Percentage ?? 0;
                ProgressText = $"{e.Percentage:F1}%";
            });
        }

        _engine.ProgressChanged += OnProgress;
        try
        {
            var result = await _engine.ExecuteAsync(builder.Build(), MediaInfo.Duration);
            ProgressText = result.Success ? "Frames extracted!" : "Error";
            if (result.Success) Progress = 100;
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
        }
    }

    private async Task CreateGifAsync()
    {
        if (MediaInfo == null) return;

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                Progress = e.Percentage ?? 0;
                ProgressText = $"{e.Percentage:F1}%";
            });
        }

        if (GifOptimizePalette)
        {
            // Two-pass: generate palette, then use palette
            var paletteFile = Path.GetTempFileName() + ".png";

            // Pass 1: Generate palette
            var builder1 = new CommandBuilder().HideBanner().Overwrite()
                .InputWithSeek(MediaInfo.FilePath, GifStart, GifDuration)
                .VideoFilter($"fps={GifFps},scale={GifWidth}:-1:flags=lanczos,palettegen")
                .OutputFile(paletteFile);

            await _engine.ExecuteAsync(builder1.Build());

            // Pass 2: Use palette
            var builder2 = new CommandBuilder().HideBanner().Overwrite()
                .InputWithSeek(MediaInfo.FilePath, GifStart, GifDuration)
                .Input(paletteFile)
                .FilterComplex($"[0:v]fps={GifFps},scale={GifWidth}:-1:flags=lanczos[v]")
                .FilterComplex("[v][1:v]paletteuse=dither=bayer:bayer_scale=5[out]")
                .Map("[out]")
                .OutputFile(OutputPath);

            _engine.ProgressChanged += OnProgress;
            try
            {
                var result = await _engine.ExecuteAsync(builder2.Build(), GifDuration);
                ProgressText = result.Success ? "GIF created!" : "Error";
                if (result.Success) Progress = 100;
            }
            finally
            {
                _engine.ProgressChanged -= OnProgress;
            }

            try { File.Delete(paletteFile); } catch { }
        }
        else
        {
            var builder = new CommandBuilder().HideBanner().Overwrite()
                .InputWithSeek(MediaInfo.FilePath, GifStart, GifDuration)
                .VideoFilter($"fps={GifFps},scale={GifWidth}:-1:flags=lanczos")
                .OutputFile(OutputPath);

            _engine.ProgressChanged += OnProgress;
            try
            {
                var result = await _engine.ExecuteAsync(builder.Build(), GifDuration);
                ProgressText = result.Success ? "GIF created!" : "Error";
                if (result.Success) Progress = 100;
            }
            finally
            {
                _engine.ProgressChanged -= OnProgress;
            }
        }
    }

    private async Task ExtractThumbnailAsync()
    {
        if (MediaInfo == null) return;

        var builder = new CommandBuilder().HideBanner().Overwrite()
            .Input(MediaInfo.FilePath)
            .VideoFilter("thumbnail")
            .VideoFrames(1)
            .OutputFile(OutputPath);

        var result = await _engine.ExecuteAsync(builder.Build());
        ProgressText = result.Success ? "Thumbnail extracted!" : "Error";
        if (result.Success) Progress = 100;
    }

    [RelayCommand]
    private void CancelProcessing() { _engine.Cancel(); IsProcessing = false; }
}
