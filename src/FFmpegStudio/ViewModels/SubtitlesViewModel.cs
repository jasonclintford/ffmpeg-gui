using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

public partial class SubtitlesViewModel : ObservableObject
{
    private readonly FFmpegEngine _engine = new();

    [ObservableProperty] private MediaInfo? _mediaInfo;
    [ObservableProperty] private string _operation = "Extract"; // Extract, BurnIn, Add, Convert, ShiftTiming

    // Subtitle streams from the loaded media
    public ObservableCollection<StreamInfo> SubtitleStreams { get; } = [];
    [ObservableProperty] private StreamInfo? _selectedStream;

    // Extract settings
    [ObservableProperty] private string _extractFormat = "srt";
    [ObservableProperty] private int _extractStreamIndex;

    // Burn-in settings
    [ObservableProperty] private string _subtitleFile = "";
    [ObservableProperty] private string _burnInFontName = "Arial";
    [ObservableProperty] private int _burnInFontSize = 24;
    [ObservableProperty] private string _burnInFontColor = "white";
    [ObservableProperty] private string _burnInOutlineColor = "black";
    [ObservableProperty] private int _burnInOutlineWidth = 2;
    [ObservableProperty] private string _burnInAlignment = "2"; // SSA alignment: 2 = bottom center
    [ObservableProperty] private int _burnInMarginV = 20;

    // Add subtitle track (mux without re-encode)
    [ObservableProperty] private string _addSubtitleFile = "";
    [ObservableProperty] private string _addSubtitleLanguage = "eng";
    [ObservableProperty] private string _addSubtitleTitle = "";
    [ObservableProperty] private bool _addSubtitleDefault = true;

    // Convert format
    [ObservableProperty] private string _convertInputFile = "";
    [ObservableProperty] private string _convertOutputFormat = "srt";

    // Timing shift
    [ObservableProperty] private double _timingShiftSeconds;
    [ObservableProperty] private string _timingInputFile = "";

    // Output
    [ObservableProperty] private string _outputPath = "";
    [ObservableProperty] private bool _isProcessing;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";

    public string[] SubtitleFormats => ["srt", "ass", "ssa", "vtt", "sub", "idx", "smi", "lrc"];
    public string[] FontNames => ["Arial", "Segoe UI", "Verdana", "Tahoma", "Calibri", "Consolas", "Times New Roman", "Impact"];
    public string[] FontColors => ["white", "yellow", "cyan", "green", "red", "blue", "magenta", "black"];
    public string[] Alignments => ["1", "2", "3", "4", "5", "6", "7", "8", "9"];
    public string[] Languages => ["eng", "spa", "fra", "deu", "ita", "por", "rus", "jpn", "kor", "zho", "ara", "hin", "und"];

    public void LoadMediaInfo(MediaInfo info)
    {
        MediaInfo = info;
        SubtitleStreams.Clear();

        foreach (var s in info.SubtitleStreams)
        {
            SubtitleStreams.Add(s);
        }

        if (SubtitleStreams.Count > 0)
        {
            SelectedStream = SubtitleStreams[0];
            ExtractStreamIndex = SelectedStream.Index;
        }

        UpdateOutputPath();
    }

    partial void OnSelectedStreamChanged(StreamInfo? value)
    {
        if (value != null)
            ExtractStreamIndex = value.Index;
    }

    partial void OnOperationChanged(string value) => UpdateOutputPath();
    partial void OnExtractFormatChanged(string value) => UpdateOutputPath();
    partial void OnConvertOutputFormatChanged(string value) => UpdateOutputPath();

    private void UpdateOutputPath()
    {
        if (MediaInfo == null && string.IsNullOrEmpty(ConvertInputFile) && string.IsNullOrEmpty(TimingInputFile)) return;

        var dir = "";
        var name = "";

        switch (Operation)
        {
            case "Extract":
                if (MediaInfo == null) return;
                dir = Path.GetDirectoryName(MediaInfo.FilePath) ?? "";
                name = Path.GetFileNameWithoutExtension(MediaInfo.FileName);
                OutputPath = Path.Combine(dir, $"{name}_subtitle.{ExtractFormat}");
                break;

            case "BurnIn":
                if (MediaInfo == null) return;
                dir = Path.GetDirectoryName(MediaInfo.FilePath) ?? "";
                name = Path.GetFileNameWithoutExtension(MediaInfo.FileName);
                var ext = Path.GetExtension(MediaInfo.FileName);
                OutputPath = Path.Combine(dir, $"{name}_subtitled{ext}");
                break;

            case "Add":
                if (MediaInfo == null) return;
                dir = Path.GetDirectoryName(MediaInfo.FilePath) ?? "";
                name = Path.GetFileNameWithoutExtension(MediaInfo.FileName);
                OutputPath = Path.Combine(dir, $"{name}_with_subs.mkv");
                break;

            case "Convert":
                if (!string.IsNullOrEmpty(ConvertInputFile))
                {
                    dir = Path.GetDirectoryName(ConvertInputFile) ?? "";
                    name = Path.GetFileNameWithoutExtension(ConvertInputFile);
                    OutputPath = Path.Combine(dir, $"{name}_converted.{ConvertOutputFormat}");
                }
                break;

            case "ShiftTiming":
                if (!string.IsNullOrEmpty(TimingInputFile))
                {
                    dir = Path.GetDirectoryName(TimingInputFile) ?? "";
                    name = Path.GetFileNameWithoutExtension(TimingInputFile);
                    var timingExt = Path.GetExtension(TimingInputFile);
                    OutputPath = Path.Combine(dir, $"{name}_shifted{timingExt}");
                }
                break;
        }
    }

    [RelayCommand]
    private void BrowseSubtitleFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Subtitle File",
            Filter = "Subtitle Files|*.srt;*.ass;*.ssa;*.vtt;*.sub;*.idx;*.smi;*.lrc|All Files|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            SubtitleFile = dialog.FileName;
            if (Operation == "Convert") ConvertInputFile = dialog.FileName;
            else if (Operation == "ShiftTiming") TimingInputFile = dialog.FileName;
            else if (Operation == "Add") AddSubtitleFile = dialog.FileName;
            UpdateOutputPath();
        }
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dialog = new SaveFileDialog { Title = "Save Output", Filter = "All Files|*.*" };
        if (dialog.ShowDialog() == true) OutputPath = dialog.FileName;
    }

    [RelayCommand]
    private async Task ProcessAsync()
    {
        IsProcessing = true;
        Progress = 0;
        ProgressText = "Processing...";

        try
        {
            switch (Operation)
            {
                case "Extract": await ExtractSubtitlesAsync(); break;
                case "BurnIn": await BurnInSubtitlesAsync(); break;
                case "Add": await AddSubtitleTrackAsync(); break;
                case "Convert": await ConvertSubtitlesAsync(); break;
                case "ShiftTiming": await ShiftTimingAsync(); break;
            }
        }
        catch (Exception ex)
        {
            ProgressText = $"Error: {ex.Message}";
        }
        finally { IsProcessing = false; }
    }

    private async Task ExtractSubtitlesAsync()
    {
        if (MediaInfo == null) return;

        var builder = new CommandBuilder().HideBanner().Overwrite()
            .Input(MediaInfo.FilePath)
            .Map($"0:{ExtractStreamIndex}")
            .OutputFile(OutputPath);

        var result = await _engine.ExecuteAsync(builder.Build());
        ProgressText = result.Success ? "Subtitles extracted!" : $"Error: {result.ErrorOutput.Split('\n').LastOrDefault()?.Trim()}";
        if (result.Success) Progress = 100;
    }

    private async Task BurnInSubtitlesAsync()
    {
        if (MediaInfo == null) return;

        string subtitleSource;
        if (!string.IsNullOrEmpty(SubtitleFile))
        {
            // External subtitle file - escape special characters for FFmpeg
            var escaped = SubtitleFile.Replace("\\", "/").Replace(":", "\\:");
            subtitleSource = $"subtitles='{escaped}':force_style='FontName={BurnInFontName},FontSize={BurnInFontSize},PrimaryColour=&H00FFFFFF,OutlineColour=&H00000000,Outline={BurnInOutlineWidth},Alignment={BurnInAlignment},MarginV={BurnInMarginV}'";
        }
        else if (SelectedStream != null)
        {
            // Embedded subtitle stream
            subtitleSource = $"subtitles='{MediaInfo.FilePath.Replace("\\", "/").Replace(":", "\\:")}':si={ExtractStreamIndex}:force_style='FontName={BurnInFontName},FontSize={BurnInFontSize},Outline={BurnInOutlineWidth},Alignment={BurnInAlignment},MarginV={BurnInMarginV}'";
        }
        else
        {
            ProgressText = "No subtitle source selected";
            return;
        }

        var builder = new CommandBuilder().HideBanner().Overwrite()
            .Input(MediaInfo.FilePath)
            .VideoFilter(subtitleSource)
            .VideoCodec("libx264").Crf(18).Preset("fast")
            .AudioCodec("copy")
            .OutputFile(OutputPath);

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                Progress = e.Percentage ?? 0;
                ProgressText = $"Burning in: {e.Percentage:F1}%";
            });
        }

        _engine.ProgressChanged += OnProgress;

        try
        {
            var result = await _engine.ExecuteAsync(builder.Build(), MediaInfo.Duration);
            ProgressText = result.Success ? "Subtitles burned in!" : "Error";
            if (result.Success) Progress = 100;
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
        }
    }

    private async Task AddSubtitleTrackAsync()
    {
        if (MediaInfo == null || string.IsNullOrEmpty(AddSubtitleFile)) return;

        var builder = new CommandBuilder().HideBanner().Overwrite()
            .Input(MediaInfo.FilePath)
            .Input(AddSubtitleFile)
            .Map("0:v").Map("0:a").Map("1:0")
            .VideoCodec("copy").AudioCodec("copy")
            .SubtitleCodec("copy");

        if (!string.IsNullOrEmpty(AddSubtitleLanguage))
            builder.SetMetadata("s:s:0", $"language={AddSubtitleLanguage}");

        if (!string.IsNullOrEmpty(AddSubtitleTitle))
            builder.SetMetadata("s:s:0", $"title={AddSubtitleTitle}");

        builder.OutputFile(OutputPath);

        var result = await _engine.ExecuteAsync(builder.Build());
        ProgressText = result.Success ? "Subtitle track added!" : "Error";
        if (result.Success) Progress = 100;
    }

    private async Task ConvertSubtitlesAsync()
    {
        if (string.IsNullOrEmpty(ConvertInputFile)) return;

        var builder = new CommandBuilder().HideBanner().Overwrite()
            .Input(ConvertInputFile)
            .OutputFile(OutputPath);

        var result = await _engine.ExecuteAsync(builder.Build());
        ProgressText = result.Success ? "Subtitle converted!" : "Error";
        if (result.Success) Progress = 100;
    }

    private async Task ShiftTimingAsync()
    {
        if (string.IsNullOrEmpty(TimingInputFile) || MediaInfo == null) return;

        // Use itsoffset to shift subtitles
        var builder = new CommandBuilder().HideBanner().Overwrite()
            .Custom($"-itsoffset {TimingShiftSeconds:F3}")
            .Input(TimingInputFile)
            .OutputFile(OutputPath);

        var result = await _engine.ExecuteAsync(builder.Build());
        ProgressText = result.Success ? "Timing shifted!" : "Error";
        if (result.Success) Progress = 100;
    }

    [RelayCommand]
    private void CancelProcessing() { _engine.Cancel(); IsProcessing = false; }
}
