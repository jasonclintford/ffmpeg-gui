using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using System.Collections.ObjectModel;

namespace FFmpegStudio.ViewModels;

public partial class MediaInfoViewModel : ObservableObject
{
    private readonly FFprobeEngine _ffprobe;

    [ObservableProperty] private MediaInfo? _mediaInfo;
    [ObservableProperty] private string _formatInfo = "";
    [ObservableProperty] private string _videoInfo = "";
    [ObservableProperty] private string _audioInfo = "";

    public ObservableCollection<StreamInfo> Streams { get; } = [];
    public ObservableCollection<ChapterInfo> Chapters { get; } = [];
    public ObservableCollection<KeyValuePair<string, string>> MetadataTags { get; } = [];

    // Bitrate analysis
    public ObservableCollection<FrameInfo> Frames { get; } = [];
    [ObservableProperty] private bool _isAnalyzing;
    [ObservableProperty] private int _iFrameCount;
    [ObservableProperty] private int _pFrameCount;
    [ObservableProperty] private int _bFrameCount;
    [ObservableProperty] private double _avgBitrate;
    [ObservableProperty] private double _maxBitrate;
    [ObservableProperty] private double _minBitrate;

    public MediaInfoViewModel(FFprobeEngine ffprobe)
    {
        _ffprobe = ffprobe;
    }

    public void LoadMediaInfo(MediaInfo info)
    {
        MediaInfo = info;

        // Format info
        FormatInfo = $"Format: {info.FormatLongName} ({info.FormatName})\n" +
                     $"Duration: {info.DurationFormatted}\n" +
                     $"File Size: {info.FileSizeFormatted}\n" +
                     $"Overall Bitrate: {info.BitrateFormatted}\n" +
                     $"Streams: {info.StreamCount}";

        // Video info
        var vs = info.VideoStream;
        if (vs != null)
        {
            VideoInfo = $"Codec: {vs.CodecLongName} ({vs.CodecName})\n" +
                        $"Resolution: {vs.Width}x{vs.Height}\n" +
                        $"Frame Rate: {vs.FrameRateFormatted}\n" +
                        $"Bitrate: {vs.BitrateFormatted}\n" +
                        $"Pixel Format: {vs.PixelFormat}\n" +
                        $"Color Space: {vs.ColorSpace}\n" +
                        $"Profile: {vs.Profile}\n" +
                        $"Aspect Ratio: {vs.DisplayAspectRatio}";
        }
        else VideoInfo = "No video stream";

        // Audio info
        var aus = info.AudioStream;
        if (aus != null)
        {
            AudioInfo = $"Codec: {aus.CodecLongName} ({aus.CodecName})\n" +
                        $"Sample Rate: {aus.SampleRateFormatted}\n" +
                        $"Channels: {aus.ChannelLayoutFormatted}\n" +
                        $"Bitrate: {aus.BitrateFormatted}\n" +
                        $"Language: {(string.IsNullOrEmpty(aus.Language) ? "Unknown" : aus.Language)}";
        }
        else AudioInfo = "No audio stream";

        // Streams
        Streams.Clear();
        foreach (var s in info.Streams) Streams.Add(s);

        // Chapters
        Chapters.Clear();
        foreach (var c in info.Chapters) Chapters.Add(c);

        // Metadata
        MetadataTags.Clear();
        foreach (var kvp in info.Metadata) MetadataTags.Add(kvp);
    }

    [RelayCommand]
    public async Task AnalyzeBitrateAsync()
    {
        if (MediaInfo == null) return;

        IsAnalyzing = true;
        try
        {
            var frames = await _ffprobe.GetFrameInfoAsync(MediaInfo.FilePath);
            Frames.Clear();

            int iCount = 0, pCount = 0, bCount = 0;
            double totalBitrate = 0;
            double maxBr = 0, minBr = double.MaxValue;

            foreach (var f in frames)
            {
                Frames.Add(f);
                switch (f.PictType)
                {
                    case "I": iCount++; break;
                    case "P": pCount++; break;
                    case "B": bCount++; break;
                }
                var br = f.PktSize * 8.0 / 1000.0; // kbps approx
                totalBitrate += br;
                if (br > maxBr) maxBr = br;
                if (br < minBr) minBr = br;
            }

            IFrameCount = iCount;
            PFrameCount = pCount;
            BFrameCount = bCount;
            AvgBitrate = frames.Count > 0 ? totalBitrate / frames.Count : 0;
            MaxBitrate = maxBr;
            MinBitrate = minBr == double.MaxValue ? 0 : minBr;
        }
        finally
        {
            IsAnalyzing = false;
        }
    }
}
