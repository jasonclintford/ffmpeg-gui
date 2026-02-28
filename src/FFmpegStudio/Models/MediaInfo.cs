namespace FFmpegStudio.Models;

/// <summary>
/// Complete media file information from ffprobe.
/// </summary>
public class MediaInfo
{
    public string FilePath { get; set; } = "";
    public string FileName { get; set; } = "";
    public string FormatName { get; set; } = "";
    public string FormatLongName { get; set; } = "";
    public TimeSpan Duration { get; set; }
    public TimeSpan StartTime { get; set; }
    public long FileSize { get; set; }
    public long OverallBitrate { get; set; }
    public int StreamCount { get; set; }

    public List<StreamInfo> Streams { get; set; } = [];
    public List<ChapterInfo> Chapters { get; set; } = [];
    public Dictionary<string, string> Metadata { get; set; } = new();

    // Convenience properties
    public StreamInfo? VideoStream => Streams.FirstOrDefault(s => s.CodecType == "video");
    public StreamInfo? AudioStream => Streams.FirstOrDefault(s => s.CodecType == "audio");
    public List<StreamInfo> VideoStreams => Streams.Where(s => s.CodecType == "video").ToList();
    public List<StreamInfo> AudioStreams => Streams.Where(s => s.CodecType == "audio").ToList();
    public List<StreamInfo> SubtitleStreams => Streams.Where(s => s.CodecType == "subtitle").ToList();
    public bool HasVideo => VideoStream != null;
    public bool HasAudio => AudioStream != null;
    public bool HasSubtitles => SubtitleStreams.Count > 0;

    public string DurationFormatted => Duration.TotalHours >= 1
        ? Duration.ToString(@"hh\:mm\:ss\.fff")
        : Duration.ToString(@"mm\:ss\.fff");

    public string FileSizeFormatted => Core.FileSizeEstimator.FormatFileSize(FileSize);
    public string BitrateFormatted => OverallBitrate > 0 ? $"{OverallBitrate / 1000} kbps" : "N/A";

    public string Resolution => VideoStream != null ? $"{VideoStream.Width}x{VideoStream.Height}" : "N/A";
}

/// <summary>
/// Information about a single stream (video, audio, subtitle, etc.)
/// </summary>
public class StreamInfo
{
    public int Index { get; set; }
    public string CodecName { get; set; } = "";
    public string CodecLongName { get; set; } = "";
    public string CodecType { get; set; } = "";
    public string Profile { get; set; } = "";

    // Video properties
    public int Width { get; set; }
    public int Height { get; set; }
    public double FrameRate { get; set; }
    public string PixelFormat { get; set; } = "";
    public string ColorSpace { get; set; } = "";
    public string ColorTransfer { get; set; } = "";
    public string ColorPrimaries { get; set; } = "";
    public string FieldOrder { get; set; } = "";
    public string DisplayAspectRatio { get; set; } = "";
    public string SampleAspectRatio { get; set; } = "";
    public int BitsPerSample { get; set; }
    public int Level { get; set; }

    // Audio properties
    public int SampleRate { get; set; }
    public int Channels { get; set; }
    public string ChannelLayout { get; set; } = "";
    public string SampleFormat { get; set; } = "";

    // Common
    public long Bitrate { get; set; }
    public TimeSpan Duration { get; set; }
    public long FrameCount { get; set; }
    public string Language { get; set; } = "";
    public string Title { get; set; } = "";
    public bool IsDefault { get; set; }
    public bool IsForced { get; set; }

    public Dictionary<string, string> Tags { get; set; } = new();

    // Display helpers
    public string BitrateFormatted => Bitrate > 0 ? $"{Bitrate / 1000} kbps" : "N/A";
    public string FrameRateFormatted => FrameRate > 0 ? $"{FrameRate:F2} fps" : "N/A";
    public string ResolutionFormatted => Width > 0 ? $"{Width}x{Height}" : "N/A";
    public string SampleRateFormatted => SampleRate > 0 ? $"{SampleRate} Hz" : "N/A";
    public string ChannelLayoutFormatted => !string.IsNullOrEmpty(ChannelLayout) ? ChannelLayout : Channels > 0 ? $"{Channels} ch" : "N/A";

    public string Summary => CodecType switch
    {
        "video" => $"Video: {CodecName} {ResolutionFormatted} @ {FrameRateFormatted}, {BitrateFormatted}",
        "audio" => $"Audio: {CodecName} {SampleRateFormatted} {ChannelLayoutFormatted}, {BitrateFormatted}" + (string.IsNullOrEmpty(Language) ? "" : $" [{Language}]"),
        "subtitle" => $"Subtitle: {CodecName}" + (string.IsNullOrEmpty(Language) ? "" : $" [{Language}]"),
        _ => $"{CodecType}: {CodecName}"
    };
}

/// <summary>
/// Chapter marker information.
/// </summary>
public class ChapterInfo
{
    public int Id { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string Title { get; set; } = "";

    public string StartFormatted => StartTime.ToString(@"hh\:mm\:ss\.fff");
    public string EndFormatted => EndTime.ToString(@"hh\:mm\:ss\.fff");
}

/// <summary>
/// Per-frame information for bitrate analysis.
/// </summary>
public class FrameInfo
{
    public string MediaType { get; set; } = "";
    public string PictType { get; set; } = "";
    public int PktSize { get; set; }
    public double PktPts { get; set; }
    public bool KeyFrame { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
