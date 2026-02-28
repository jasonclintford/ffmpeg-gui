using Newtonsoft.Json;

namespace FFmpegStudio.Models;

/// <summary>
/// Encoding preset that can be saved/loaded.
/// </summary>
public class EncodingPreset
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public bool IsBuiltIn { get; set; }

    // Video settings
    public string VideoCodec { get; set; } = "libx264";
    public string VideoProfile { get; set; } = "";
    public string VideoPreset { get; set; } = "medium";
    public string VideoTune { get; set; } = "";
    public int Crf { get; set; } = 23;
    public string VideoBitrate { get; set; } = "";
    public string MaxRate { get; set; } = "";
    public string BufSize { get; set; } = "";
    public string PixelFormat { get; set; } = "yuv420p";
    public bool TwoPass { get; set; }
    public int KeyframeInterval { get; set; }
    public int BFrames { get; set; } = -1;

    // Resolution
    public int Width { get; set; }
    public int Height { get; set; }
    public string ScaleMode { get; set; } = "auto"; // auto, fit, fill, stretch

    // Frame rate
    public double FrameRate { get; set; }

    // Audio settings
    public string AudioCodec { get; set; } = "aac";
    public string AudioBitrate { get; set; } = "128k";
    public int AudioSampleRate { get; set; }
    public int AudioChannels { get; set; }

    // Container
    public string ContainerFormat { get; set; } = "mp4";
    public string FileExtension { get; set; } = ".mp4";

    // Misc
    public bool CopyMetadata { get; set; } = true;
    public bool CopyChapters { get; set; } = true;
    public string HardwareAcceleration { get; set; } = "auto";
    public bool FastStart { get; set; } = true; // -movflags +faststart

    public static List<EncodingPreset> GetBuiltInPresets() =>
    [
        new()
        {
            Name = "H.264 High Quality",
            Description = "High quality H.264 encoding, good for archiving",
            Category = "General",
            IsBuiltIn = true,
            VideoCodec = "libx264",
            VideoPreset = "slow",
            Crf = 18,
            PixelFormat = "yuv420p",
            AudioCodec = "aac",
            AudioBitrate = "192k",
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true
        },
        new()
        {
            Name = "H.264 Balanced",
            Description = "Good balance of quality and file size",
            Category = "General",
            IsBuiltIn = true,
            VideoCodec = "libx264",
            VideoPreset = "medium",
            Crf = 23,
            PixelFormat = "yuv420p",
            AudioCodec = "aac",
            AudioBitrate = "128k",
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true
        },
        new()
        {
            Name = "H.264 Small File",
            Description = "Smaller file size, lower quality",
            Category = "General",
            IsBuiltIn = true,
            VideoCodec = "libx264",
            VideoPreset = "medium",
            Crf = 28,
            PixelFormat = "yuv420p",
            AudioCodec = "aac",
            AudioBitrate = "96k",
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true
        },
        new()
        {
            Name = "H.265/HEVC High Quality",
            Description = "Modern codec, 50% better compression than H.264",
            Category = "General",
            IsBuiltIn = true,
            VideoCodec = "libx265",
            VideoPreset = "slow",
            Crf = 22,
            PixelFormat = "yuv420p10le",
            AudioCodec = "aac",
            AudioBitrate = "192k",
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true
        },
        new()
        {
            Name = "H.265/HEVC Balanced",
            Description = "Good H.265 balance",
            Category = "General",
            IsBuiltIn = true,
            VideoCodec = "libx265",
            VideoPreset = "medium",
            Crf = 28,
            PixelFormat = "yuv420p",
            AudioCodec = "aac",
            AudioBitrate = "128k",
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true
        },
        new()
        {
            Name = "AV1 (SVT-AV1) Quality",
            Description = "Next-gen codec, best compression. Slower to encode.",
            Category = "General",
            IsBuiltIn = true,
            VideoCodec = "libsvtav1",
            VideoPreset = "6",
            Crf = 30,
            PixelFormat = "yuv420p10le",
            AudioCodec = "libopus",
            AudioBitrate = "128k",
            ContainerFormat = "mkv",
            FileExtension = ".mkv"
        },
        new()
        {
            Name = "YouTube 1080p",
            Description = "Optimized for YouTube upload at 1080p",
            Category = "Web & Social",
            IsBuiltIn = true,
            VideoCodec = "libx264",
            VideoPreset = "slow",
            Crf = 18,
            PixelFormat = "yuv420p",
            Width = 1920,
            Height = 1080,
            AudioCodec = "aac",
            AudioBitrate = "384k",
            AudioSampleRate = 48000,
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true,
            KeyframeInterval = 60
        },
        new()
        {
            Name = "YouTube 4K",
            Description = "Optimized for YouTube upload at 4K",
            Category = "Web & Social",
            IsBuiltIn = true,
            VideoCodec = "libx264",
            VideoPreset = "slow",
            Crf = 16,
            PixelFormat = "yuv420p",
            Width = 3840,
            Height = 2160,
            AudioCodec = "aac",
            AudioBitrate = "384k",
            AudioSampleRate = 48000,
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true,
            KeyframeInterval = 120
        },
        new()
        {
            Name = "Twitter/X Video",
            Description = "Optimized for Twitter upload (max 2:20, 512MB)",
            Category = "Web & Social",
            IsBuiltIn = true,
            VideoCodec = "libx264",
            VideoProfile = "high",
            VideoPreset = "medium",
            VideoBitrate = "5000k",
            MaxRate = "5000k",
            BufSize = "10000k",
            PixelFormat = "yuv420p",
            Width = 1280,
            Height = 720,
            AudioCodec = "aac",
            AudioBitrate = "128k",
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true,
            FrameRate = 30
        },
        new()
        {
            Name = "Instagram Reels",
            Description = "Vertical video for Instagram Reels (9:16)",
            Category = "Web & Social",
            IsBuiltIn = true,
            VideoCodec = "libx264",
            VideoPreset = "medium",
            Crf = 20,
            PixelFormat = "yuv420p",
            Width = 1080,
            Height = 1920,
            AudioCodec = "aac",
            AudioBitrate = "128k",
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true,
            FrameRate = 30
        },
        new()
        {
            Name = "Discord (8MB limit)",
            Description = "Optimized for Discord's 8MB file limit for non-Nitro",
            Category = "Web & Social",
            IsBuiltIn = true,
            VideoCodec = "libx264",
            VideoPreset = "slow",
            Crf = 30,
            PixelFormat = "yuv420p",
            Width = 854,
            Height = 480,
            AudioCodec = "aac",
            AudioBitrate = "64k",
            ContainerFormat = "mp4",
            FileExtension = ".mp4",
            FastStart = true
        },
        new()
        {
            Name = "WebM (VP9 + Opus)",
            Description = "Open format for web use",
            Category = "Web & Social",
            IsBuiltIn = true,
            VideoCodec = "libvpx-vp9",
            Crf = 31,
            PixelFormat = "yuv420p",
            AudioCodec = "libopus",
            AudioBitrate = "128k",
            ContainerFormat = "webm",
            FileExtension = ".webm"
        },
        new()
        {
            Name = "GIF (Animated)",
            Description = "Create animated GIF with palette optimization",
            Category = "Image",
            IsBuiltIn = true,
            VideoCodec = "gif",
            Width = 480,
            FrameRate = 15,
            ContainerFormat = "gif",
            FileExtension = ".gif"
        },
        new()
        {
            Name = "ProRes 422 HQ",
            Description = "Apple ProRes 422 HQ for editing",
            Category = "Professional",
            IsBuiltIn = true,
            VideoCodec = "prores_ks",
            VideoProfile = "3",
            PixelFormat = "yuv422p10le",
            AudioCodec = "pcm_s24le",
            ContainerFormat = "mov",
            FileExtension = ".mov"
        },
        new()
        {
            Name = "DNxHR HQ",
            Description = "Avid DNxHR HQ for editing",
            Category = "Professional",
            IsBuiltIn = true,
            VideoCodec = "dnxhd",
            VideoProfile = "dnxhr_hq",
            PixelFormat = "yuv422p",
            AudioCodec = "pcm_s24le",
            ContainerFormat = "mxf",
            FileExtension = ".mxf"
        },
        new()
        {
            Name = "Lossless (FFV1)",
            Description = "Mathematically lossless archival format",
            Category = "Professional",
            IsBuiltIn = true,
            VideoCodec = "ffv1",
            PixelFormat = "yuv420p",
            AudioCodec = "flac",
            ContainerFormat = "mkv",
            FileExtension = ".mkv"
        },
        new()
        {
            Name = "Audio Only - MP3 320k",
            Description = "High quality MP3 audio extraction",
            Category = "Audio Only",
            IsBuiltIn = true,
            VideoCodec = "",
            AudioCodec = "libmp3lame",
            AudioBitrate = "320k",
            ContainerFormat = "mp3",
            FileExtension = ".mp3"
        },
        new()
        {
            Name = "Audio Only - AAC 256k",
            Description = "High quality AAC audio",
            Category = "Audio Only",
            IsBuiltIn = true,
            VideoCodec = "",
            AudioCodec = "aac",
            AudioBitrate = "256k",
            ContainerFormat = "m4a",
            FileExtension = ".m4a"
        },
        new()
        {
            Name = "Audio Only - FLAC",
            Description = "Lossless audio extraction",
            Category = "Audio Only",
            IsBuiltIn = true,
            VideoCodec = "",
            AudioCodec = "flac",
            ContainerFormat = "flac",
            FileExtension = ".flac"
        },
        new()
        {
            Name = "Audio Only - Opus 128k",
            Description = "Best quality-per-bit audio codec",
            Category = "Audio Only",
            IsBuiltIn = true,
            VideoCodec = "",
            AudioCodec = "libopus",
            AudioBitrate = "128k",
            ContainerFormat = "ogg",
            FileExtension = ".ogg"
        },
        new()
        {
            Name = "Audio Only - WAV",
            Description = "Uncompressed audio",
            Category = "Audio Only",
            IsBuiltIn = true,
            VideoCodec = "",
            AudioCodec = "pcm_s16le",
            ContainerFormat = "wav",
            FileExtension = ".wav"
        },
    ];
}

/// <summary>
/// A batch processing job entry.
/// </summary>
public class JobItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string InputFile { get; set; } = "";
    public string OutputFile { get; set; } = "";
    public string Operation { get; set; } = "";
    public string Arguments { get; set; } = "";
    public JobStatus Status { get; set; } = JobStatus.Queued;
    public double Progress { get; set; }
    public string? ErrorMessage { get; set; }
    public TimeSpan? Duration { get; set; }
}

public enum JobStatus
{
    Queued,
    Processing,
    Completed,
    Failed,
    Cancelled
}

/// <summary>
/// Project file for saving/loading the editor state.
/// </summary>
public class ProjectFile
{
    public string Version { get; set; } = "1.0";
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public DateTime Modified { get; set; } = DateTime.UtcNow;
    public List<TimelineItem> TimelineItems { get; set; } = [];
    public FilterChain GlobalFilters { get; set; } = new();
    public EncodingPreset? OutputPreset { get; set; }
    public string OutputPath { get; set; } = "";
}
