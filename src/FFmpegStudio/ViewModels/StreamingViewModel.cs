using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

public partial class StreamingViewModel : ObservableObject
{
    private readonly FFmpegEngine _engine = new();

    [ObservableProperty] private MediaInfo? _mediaInfo;
    [ObservableProperty] private string _streamMode = "RTMP"; // RTMP, HLS, DASH

    // Common settings
    [ObservableProperty] private string _inputSource = ""; // file path or device
    [ObservableProperty] private bool _useFileInput = true;
    [ObservableProperty] private string _videoCodec = "libx264";
    [ObservableProperty] private string _videoPreset = "veryfast";
    [ObservableProperty] private string _videoBitrate = "4000k";
    [ObservableProperty] private string _maxRate = "4500k";
    [ObservableProperty] private string _bufSize = "9000k";
    [ObservableProperty] private int _keyframeInterval = 60;
    [ObservableProperty] private string _audioCodec = "aac";
    [ObservableProperty] private string _audioBitrate = "128k";
    [ObservableProperty] private int _audioSampleRate = 44100;
    [ObservableProperty] private string _resolution = "1920x1080";
    [ObservableProperty] private double _frameRate = 30;

    // RTMP settings
    [ObservableProperty] private string _rtmpUrl = "rtmp://";
    [ObservableProperty] private string _rtmpStreamKey = "";

    // HLS settings
    [ObservableProperty] private string _hlsOutputDir = "";
    [ObservableProperty] private string _hlsPlaylistName = "stream.m3u8";
    [ObservableProperty] private int _hlsSegmentDuration = 4;
    [ObservableProperty] private int _hlsListSize = 5;
    [ObservableProperty] private bool _hlsDeleteOldSegments = true;
    [ObservableProperty] private string _hlsSegmentFilename = "segment_%03d.ts";

    // DASH settings
    [ObservableProperty] private string _dashOutputDir = "";
    [ObservableProperty] private string _dashManifestName = "manifest.mpd";
    [ObservableProperty] private int _dashSegmentDuration = 4;
    [ObservableProperty] private int _dashWindowSize = 5;
    [ObservableProperty] private bool _dashRemoveExpired;

    // Status
    [ObservableProperty] private bool _isStreaming;
    [ObservableProperty] private string _statusText = "Ready";
    [ObservableProperty] private string _elapsedTime = "00:00:00";
    [ObservableProperty] private double _currentBitrate;
    [ObservableProperty] private double _currentFps;
    [ObservableProperty] private int _droppedFrames;

    // Log
    public ObservableCollection<string> LogMessages { get; } = [];

    public string[] VideoCodecs => ["libx264", "libx265", "h264_nvenc", "hevc_nvenc", "h264_qsv", "h264_amf"];
    public string[] VideoPresets => ["ultrafast", "superfast", "veryfast", "faster", "fast", "medium"];
    public string[] AudioCodecs => ["aac", "libmp3lame", "libopus", "copy"];
    public string[] Resolutions => ["3840x2160", "2560x1440", "1920x1080", "1280x720", "854x480", "640x360"];
    public string[] AudioBitrates => ["64k", "96k", "128k", "192k", "256k", "320k"];
    public string[] VideoBitrates => ["1000k", "2000k", "3000k", "4000k", "5000k", "6000k", "8000k", "10000k", "15000k", "20000k"];

    public void LoadMediaInfo(MediaInfo info)
    {
        MediaInfo = info;
        InputSource = info.FilePath;
    }

    [RelayCommand]
    private void BrowseInput()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Input File",
            Filter = "Media Files|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.ts;*.m2ts|All Files|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            InputSource = dialog.FileName;
        }
    }

    [RelayCommand]
    private void BrowseHlsOutput()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select HLS Output Directory"
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            HlsOutputDir = dialog.SelectedPath;
        }
    }

    [RelayCommand]
    private void BrowseDashOutput()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select DASH Output Directory"
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            DashOutputDir = dialog.SelectedPath;
        }
    }

    [RelayCommand]
    private async Task StartStreamingAsync()
    {
        if (string.IsNullOrEmpty(InputSource) && UseFileInput)
        {
            StatusText = "No input source selected";
            return;
        }

        IsStreaming = true;
        StatusText = "Starting stream...";
        LogMessages.Clear();

        try
        {
            var builder = new CommandBuilder().HideBanner().Overwrite();

            // Input
            if (UseFileInput)
            {
                builder.Input(InputSource);
            }
            else
            {
                // Desktop capture (Windows)
                builder.Input("desktop", "-f gdigrab -framerate 30");
            }

            // Video encoding
            builder.VideoCodec(VideoCodec)
                .Preset(VideoPreset)
                .VideoBitrate(VideoBitrate)
                .MaxRate(MaxRate)
                .BufSize(BufSize)
                .KeyframeInterval(KeyframeInterval)
                .PixelFormat("yuv420p");

            // Parse resolution
            var resParts = Resolution.Split('x');
            if (resParts.Length == 2 && int.TryParse(resParts[0], out var w) && int.TryParse(resParts[1], out var h))
            {
                builder.Scale(w, h);
            }

            if (FrameRate > 0)
                builder.FrameRate(FrameRate);

            // Audio encoding
            builder.AudioCodec(AudioCodec)
                .AudioBitrate(AudioBitrate)
                .AudioSampleRate(AudioSampleRate);

            // Output based on mode
            bool configured = true;
            switch (StreamMode)
            {
                case "RTMP":
                    ConfigureRtmp(builder);
                    break;
                case "HLS":
                    configured = ConfigureHls(builder);
                    break;
                case "DASH":
                    configured = ConfigureDash(builder);
                    break;
            }

            if (!configured)
            {
                IsStreaming = false;
                return;
            }

            _engine.ProgressChanged += OnProgressChanged;
            _engine.ErrorReceived += OnErrorReceived;
            _engine.OutputReceived += OnOutputReceived;

            LogMessage($"Stream started: {StreamMode}");
            LogMessage($"Command: ffmpeg {builder.Build()}");

            var result = await _engine.ExecuteAsync(builder.Build(), MediaInfo?.Duration);

            StatusText = result.Success ? "Stream ended successfully" : $"Stream error: {result.ErrorOutput.Split('\n').LastOrDefault()?.Trim()}";
            LogMessage(StatusText);
        }
        catch (Exception ex)
        {
            StatusText = $"Error: {ex.Message}";
            LogMessage($"Exception: {ex.Message}");
        }
        finally
        {
            _engine.ProgressChanged -= OnProgressChanged;
            _engine.ErrorReceived -= OnErrorReceived;
            _engine.OutputReceived -= OnOutputReceived;
            IsStreaming = false;
        }
    }

    private void ConfigureRtmp(CommandBuilder builder)
    {
        var url = RtmpUrl.TrimEnd('/');
        if (!string.IsNullOrEmpty(RtmpStreamKey))
            url += $"/{RtmpStreamKey}";

        builder.Format("flv")
            .OutputFile(url);
    }

    private bool ConfigureHls(CommandBuilder builder)
    {
        if (string.IsNullOrEmpty(HlsOutputDir))
        {
            StatusText = "HLS output directory not set";
            return false;
        }

        Directory.CreateDirectory(HlsOutputDir);

        var playlistPath = Path.Combine(HlsOutputDir, HlsPlaylistName);
        var segmentPattern = Path.Combine(HlsOutputDir, HlsSegmentFilename);

        builder.Format("hls")
            .Custom($"-hls_time {HlsSegmentDuration}")
            .Custom($"-hls_list_size {HlsListSize}")
            .Custom($"-hls_segment_filename \"{segmentPattern}\"");

        if (HlsDeleteOldSegments)
            builder.Custom("-hls_flags delete_segments");

        builder.OutputFile(playlistPath);
        return true;
    }

    private bool ConfigureDash(CommandBuilder builder)
    {
        if (string.IsNullOrEmpty(DashOutputDir))
        {
            StatusText = "DASH output directory not set";
            return false;
        }

        Directory.CreateDirectory(DashOutputDir);

        var manifestPath = Path.Combine(DashOutputDir, DashManifestName);

        builder.Format("dash")
            .Custom($"-seg_duration {DashSegmentDuration}")
            .Custom($"-window_size {DashWindowSize}");

        if (DashRemoveExpired)
            builder.Custom("-remove_at_exit 1");

        builder.OutputFile(manifestPath);
        return true;
    }

    [RelayCommand]
    private void StopStreaming()
    {
        _engine.Cancel();
        IsStreaming = false;
        StatusText = "Stream stopped by user";
        LogMessage("Stream stopped by user");
    }

    private void OnProgressChanged(object? sender, FFmpegProgressEventArgs e)
    {
        System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            ElapsedTime = e.CurrentTime.ToString(@"hh\:mm\:ss");
            CurrentBitrate = e.Bitrate ?? 0;
            CurrentFps = e.Fps ?? 0;
            StatusText = $"Streaming: {ElapsedTime} | {CurrentFps:F1} fps | {CurrentBitrate:F0} kbps";
        });
    }

    private void OnErrorReceived(object? sender, string message)
    {
        // Only log significant errors, not progress lines
        if (message.Contains("Error") || message.Contains("error") || message.Contains("failed"))
            LogMessage($"[ERR] {message}");
    }

    private void OnOutputReceived(object? sender, string message)
    {
        LogMessage(message);
    }

    private void LogMessage(string message)
    {
        var timestamped = $"[{DateTime.Now:HH:mm:ss}] {message}";
        // Dispatch to UI thread if needed
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            LogMessages.Add(timestamped);
            // Keep log manageable
            while (LogMessages.Count > 500)
                LogMessages.RemoveAt(0);
        });
    }
}
