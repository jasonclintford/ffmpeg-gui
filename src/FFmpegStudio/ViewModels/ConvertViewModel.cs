using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using FFmpegStudio.Services;
using System.Collections.ObjectModel;
using Microsoft.Win32;
using System.IO;

namespace FFmpegStudio.ViewModels;

public partial class ConvertViewModel : ObservableObject
{
    private readonly PresetService _presetService;
    private readonly HardwareDetector _hwDetector;
    private readonly FFmpegEngine _engine = new();

    [ObservableProperty] private MediaInfo? _mediaInfo;

    // Preset
    [ObservableProperty] private EncodingPreset? _selectedPreset;
    public ObservableCollection<EncodingPreset> Presets { get; } = [];
    public ObservableCollection<string> PresetCategories { get; } = [];

    // Video settings
    [ObservableProperty] private string _videoCodec = "libx264";
    [ObservableProperty] private string _videoPreset = "medium";
    [ObservableProperty] private string _videoProfile = "";
    [ObservableProperty] private string _videoTune = "";
    [ObservableProperty] private int _crf = 23;
    [ObservableProperty] private string _videoBitrate = "";
    [ObservableProperty] private bool _useCrf = true;
    [ObservableProperty] private bool _twoPass;
    [ObservableProperty] private string _pixelFormat = "yuv420p";
    [ObservableProperty] private int _outputWidth;
    [ObservableProperty] private int _outputHeight;
    [ObservableProperty] private bool _customResolution;
    [ObservableProperty] private double _frameRate;
    [ObservableProperty] private bool _customFrameRate;
    [ObservableProperty] private bool _copyVideo;
    [ObservableProperty] private bool _noVideo;

    // Audio settings
    [ObservableProperty] private string _audioCodec = "aac";
    [ObservableProperty] private string _audioBitrate = "128k";
    [ObservableProperty] private int _audioSampleRate;
    [ObservableProperty] private int _audioChannels;
    [ObservableProperty] private bool _copyAudio;
    [ObservableProperty] private bool _noAudio;

    // Container
    [ObservableProperty] private string _containerFormat = "mp4";
    [ObservableProperty] private string _fileExtension = ".mp4";

    // Hardware acceleration
    [ObservableProperty] private string _hwAcceleration = "auto";
    [ObservableProperty] private bool _hasNvenc;
    [ObservableProperty] private bool _hasQsv;
    [ObservableProperty] private bool _hasAmf;

    // Output
    [ObservableProperty] private string _outputPath = "";
    [ObservableProperty] private string _estimatedSize = "";
    [ObservableProperty] private bool _isConverting;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";
    [ObservableProperty] private bool _fastStart = true;

    // Options lists
    public string[] VideoCodecs => ["libx264", "libx265", "libsvtav1", "libvpx-vp9", "libaom-av1", "h264_nvenc", "hevc_nvenc", "av1_nvenc", "h264_qsv", "hevc_qsv", "h264_amf", "hevc_amf", "prores_ks", "dnxhd", "ffv1", "mjpeg", "copy"];
    public string[] VideoPresets => ["ultrafast", "superfast", "veryfast", "faster", "fast", "medium", "slow", "slower", "veryslow"];
    public string[] VideoProfiles => ["", "baseline", "main", "high", "high10", "high422", "high444"];
    public string[] VideoTunes => ["", "film", "animation", "grain", "stillimage", "psnr", "ssim", "fastdecode", "zerolatency"];
    public string[] PixelFormats => ["yuv420p", "yuv422p", "yuv444p", "yuv420p10le", "yuv422p10le", "yuv444p10le", "rgb24", "nv12"];
    public string[] AudioCodecs => ["aac", "libmp3lame", "libopus", "libvorbis", "flac", "alac", "pcm_s16le", "pcm_s24le", "ac3", "eac3", "copy"];
    public string[] AudioBitrates => ["64k", "96k", "128k", "160k", "192k", "224k", "256k", "320k", "384k", "512k"];
    public int[] SampleRates => [0, 8000, 11025, 16000, 22050, 32000, 44100, 48000, 88200, 96000, 176400, 192000];
    public int[] ChannelOptions => [0, 1, 2, 6, 8];
    public string[] ContainerFormats => ["mp4", "mkv", "avi", "mov", "webm", "ts", "flv", "ogg", "mp3", "m4a", "flac", "wav"];
    public string[] ResolutionPresets => ["Source", "3840x2160 (4K)", "2560x1440 (1440p)", "1920x1080 (1080p)", "1280x720 (720p)", "854x480 (480p)", "640x360 (360p)", "Custom"];
    public string[] HwAccelOptions => ["auto", "none", "cuda", "qsv", "d3d11va", "dxva2"];

    public ConvertViewModel(PresetService presetService, HardwareDetector hwDetector)
    {
        _presetService = presetService;
        _hwDetector = hwDetector;
        LoadPresets();
    }

    private void LoadPresets()
    {
        var presets = _presetService.GetAllPresets();
        Presets.Clear();
        foreach (var p in presets) Presets.Add(p);

        var categories = presets.Select(p => p.Category).Distinct().OrderBy(c => c);
        PresetCategories.Clear();
        foreach (var c in categories) PresetCategories.Add(c);
    }

    public void LoadMediaInfo(MediaInfo info)
    {
        MediaInfo = info;

        // Set defaults from source
        if (info.VideoStream != null)
        {
            OutputWidth = info.VideoStream.Width;
            OutputHeight = info.VideoStream.Height;
            FrameRate = info.VideoStream.FrameRate;
        }

        UpdateEstimatedSize();
        UpdateOutputPath();
    }

    partial void OnSelectedPresetChanged(EncodingPreset? value)
    {
        if (value == null) return;

        VideoCodec = value.VideoCodec;
        VideoPreset = value.VideoPreset;
        VideoProfile = value.VideoProfile;
        VideoTune = value.VideoTune;
        Crf = value.Crf;
        VideoBitrate = value.VideoBitrate;
        UseCrf = string.IsNullOrEmpty(value.VideoBitrate);
        TwoPass = value.TwoPass;
        PixelFormat = value.PixelFormat;
        AudioCodec = value.AudioCodec;
        AudioBitrate = value.AudioBitrate;
        AudioSampleRate = value.AudioSampleRate;
        AudioChannels = value.AudioChannels;
        ContainerFormat = value.ContainerFormat;
        FileExtension = value.FileExtension;
        FastStart = value.FastStart;
        HwAcceleration = value.HardwareAcceleration;

        if (value.Width > 0 && value.Height > 0)
        {
            CustomResolution = true;
            OutputWidth = value.Width;
            OutputHeight = value.Height;
        }
        else
        {
            CustomResolution = false;
        }

        if (value.FrameRate > 0)
        {
            CustomFrameRate = true;
            FrameRate = value.FrameRate;
        }

        NoVideo = string.IsNullOrEmpty(value.VideoCodec);
        CopyVideo = value.VideoCodec == "copy";
        CopyAudio = value.AudioCodec == "copy";

        UpdateEstimatedSize();
        UpdateOutputPath();
    }

    partial void OnCrfChanged(int value) => UpdateEstimatedSize();
    partial void OnVideoBitrateChanged(string value) => UpdateEstimatedSize();
    partial void OnAudioBitrateChanged(string value) => UpdateEstimatedSize();
    partial void OnVideoCodecChanged(string value) => UpdateEstimatedSize();
    partial void OnContainerFormatChanged(string value) => UpdateOutputPath();

    private void UpdateEstimatedSize()
    {
        if (MediaInfo == null) return;

        double videoBitrateKbps;
        if (UseCrf)
        {
            var vs = MediaInfo.VideoStream;
            int w = CustomResolution && OutputWidth > 0 ? OutputWidth : vs?.Width ?? 1920;
            int h = CustomResolution && OutputHeight > 0 ? OutputHeight : vs?.Height ?? 1080;
            double fps = CustomFrameRate && FrameRate > 0 ? FrameRate : vs?.FrameRate ?? 30;
            videoBitrateKbps = FileSizeEstimator.EstimateVideoBitrateFromCrf(w, h, fps, Crf, VideoCodec);
        }
        else
        {
            videoBitrateKbps = FileSizeEstimator.ParseBitrateKbps(VideoBitrate);
        }

        if (NoVideo || CopyVideo) videoBitrateKbps = CopyVideo ? (MediaInfo.VideoStream?.Bitrate ?? 0) / 1000.0 : 0;

        double audioBitrateKbps = NoAudio ? 0 :
            CopyAudio ? (MediaInfo.AudioStream?.Bitrate ?? 128000) / 1000.0 :
            FileSizeEstimator.ParseBitrateKbps(AudioBitrate);

        var size = FileSizeEstimator.EstimateSize(MediaInfo.Duration, videoBitrateKbps, audioBitrateKbps);
        EstimatedSize = FileSizeEstimator.FormatFileSize(size);
    }

    private void UpdateOutputPath()
    {
        if (MediaInfo == null) return;
        var dir = Path.GetDirectoryName(MediaInfo.FilePath) ?? "";
        var name = Path.GetFileNameWithoutExtension(MediaInfo.FileName);
        var ext = string.IsNullOrEmpty(FileExtension) ? $".{ContainerFormat}" : FileExtension;
        OutputPath = Path.Combine(dir, $"{name}_converted{ext}");
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Converted File",
            FileName = Path.GetFileName(OutputPath),
            Filter = "All Files|*.*",
            InitialDirectory = Path.GetDirectoryName(OutputPath) ?? ""
        };
        if (dialog.ShowDialog() == true)
            OutputPath = dialog.FileName;
    }

    [RelayCommand]
    private async Task ConvertAsync()
    {
        if (MediaInfo == null || string.IsNullOrEmpty(OutputPath)) return;

        IsConverting = true;
        Progress = 0;
        ProgressText = "Starting...";

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                Progress = e.Percentage ?? 0;
                ProgressText = $"{e.Percentage:F1}% | Speed: {e.Speed:F1}x | Size: {FileSizeEstimator.FormatFileSize(e.Size ?? 0)}";
            });
        }

        try
        {
            var builder = new CommandBuilder().HideBanner().Overwrite();

            // Hardware acceleration
            if (HwAcceleration != "none" && HwAcceleration != "auto")
                builder.HardwareAccel(HwAcceleration);

            builder.Input(MediaInfo.FilePath);

            // Video
            if (NoVideo)
            {
                builder.NoVideo();
            }
            else if (CopyVideo)
            {
                builder.VideoCodec("copy");
            }
            else
            {
                builder.VideoCodec(VideoCodec);

                if (UseCrf)
                    builder.Crf(Crf);
                else if (!string.IsNullOrEmpty(VideoBitrate))
                    builder.VideoBitrate(VideoBitrate);

                if (!string.IsNullOrEmpty(VideoPreset) && !VideoCodec.Contains("nvenc") && !VideoCodec.Contains("qsv"))
                    builder.Preset(VideoPreset);

                if (!string.IsNullOrEmpty(VideoProfile))
                    builder.Profile(VideoProfile);

                if (!string.IsNullOrEmpty(VideoTune))
                    builder.Tune(VideoTune);

                if (!string.IsNullOrEmpty(PixelFormat))
                    builder.PixelFormat(PixelFormat);

                if (CustomResolution && OutputWidth > 0 && OutputHeight > 0)
                    builder.Scale(OutputWidth, OutputHeight);

                if (CustomFrameRate && FrameRate > 0)
                    builder.FrameRate(FrameRate);
            }

            // Audio
            if (NoAudio)
            {
                builder.NoAudio();
            }
            else if (CopyAudio)
            {
                builder.AudioCodec("copy");
            }
            else
            {
                builder.AudioCodec(AudioCodec);
                if (!string.IsNullOrEmpty(AudioBitrate))
                    builder.AudioBitrate(AudioBitrate);
                if (AudioSampleRate > 0)
                    builder.AudioSampleRate(AudioSampleRate);
                if (AudioChannels > 0)
                    builder.AudioChannels(AudioChannels);
            }

            // Fast start for MP4
            if (FastStart && (ContainerFormat == "mp4" || ContainerFormat == "m4a" || ContainerFormat == "mov"))
                builder.MovFlags("+faststart");

            builder.OutputFile(OutputPath);

            var args = builder.Build();

            _engine.ProgressChanged += OnProgress;

            var result = await _engine.ExecuteAsync(args, MediaInfo.Duration);

            if (result.Success)
            {
                Progress = 100;
                ProgressText = "Conversion complete!";
            }
            else
            {
                ProgressText = $"Error: {result.ErrorOutput.Split('\n').LastOrDefault(l => l.Trim().Length > 0) ?? "Unknown error"}";
            }
        }
        catch (Exception ex)
        {
            ProgressText = $"Error: {ex.Message}";
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
            IsConverting = false;
        }
    }

    [RelayCommand]
    private void CancelConvert()
    {
        _engine.Cancel();
        ProgressText = "Cancelled";
        IsConverting = false;
    }
}
