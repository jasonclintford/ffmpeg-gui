using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using FFmpegStudio.Models;

namespace FFmpegStudio.Core;

/// <summary>
/// Wraps ffprobe.exe to analyze media files and extract metadata.
/// </summary>
public class FFprobeEngine
{
    /// <summary>
    /// Get complete media information for a file.
    /// </summary>
    public async Task<MediaInfo?> GetMediaInfoAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath)) return null;

        var args = $"-v quiet -print_format json -show_format -show_streams -show_chapters \"{filePath}\"";
        var json = await ExecuteAsync(args, cancellationToken);

        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            var root = JObject.Parse(json);
            var info = new MediaInfo { FilePath = filePath, FileName = Path.GetFileName(filePath) };

            // Parse format
            var format = root["format"];
            if (format != null)
            {
                info.FormatName = format["format_name"]?.ToString() ?? "";
                info.FormatLongName = format["format_long_name"]?.ToString() ?? "";
                info.Duration = ParseDuration(format["duration"]?.ToString());
                info.StartTime = ParseDuration(format["start_time"]?.ToString());
                info.FileSize = long.TryParse(format["size"]?.ToString(), out var size) ? size : 0;
                info.OverallBitrate = long.TryParse(format["bit_rate"]?.ToString(), out var br) ? br : 0;
                info.StreamCount = int.TryParse(format["nb_streams"]?.ToString(), out var sc) ? sc : 0;

                // Metadata tags
                var tags = format["tags"] as JObject;
                if (tags != null)
                {
                    foreach (var prop in tags.Properties())
                    {
                        info.Metadata[prop.Name] = prop.Value?.ToString() ?? "";
                    }
                }
            }

            // Parse streams
            var streams = root["streams"] as JArray;
            if (streams != null)
            {
                foreach (var stream in streams)
                {
                    var si = ParseStreamInfo(stream);
                    info.Streams.Add(si);
                }
            }

            // Parse chapters
            var chapters = root["chapters"] as JArray;
            if (chapters != null)
            {
                foreach (var ch in chapters)
                {
                    var chapter = new ChapterInfo
                    {
                        Id = int.TryParse(ch["id"]?.ToString(), out var id) ? id : 0,
                        StartTime = ParseDuration(ch["start_time"]?.ToString()),
                        EndTime = ParseDuration(ch["end_time"]?.ToString()),
                        Title = ch["tags"]?["title"]?.ToString() ?? ""
                    };
                    info.Chapters.Add(chapter);
                }
            }

            return info;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Get per-frame information for bitrate analysis.
    /// </summary>
    public async Task<List<FrameInfo>> GetFrameInfoAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var args = $"-v quiet -print_format json -show_frames -select_streams v:0 \"{filePath}\"";
        var json = await ExecuteAsync(args, cancellationToken);
        var frames = new List<FrameInfo>();

        if (string.IsNullOrWhiteSpace(json)) return frames;

        try
        {
            var root = JObject.Parse(json);
            var framesArray = root["frames"] as JArray;
            if (framesArray == null) return frames;

            foreach (var f in framesArray)
            {
                frames.Add(new FrameInfo
                {
                    MediaType = f["media_type"]?.ToString() ?? "",
                    PictType = f["pict_type"]?.ToString() ?? "",
                    PktSize = int.TryParse(f["pkt_size"]?.ToString(), out var ps) ? ps : 0,
                    PktPts = double.TryParse(f["pkt_pts_time"]?.ToString(), out var pt) ? pt : 0,
                    KeyFrame = f["key_frame"]?.ToString() == "1",
                    Width = int.TryParse(f["width"]?.ToString(), out var w) ? w : 0,
                    Height = int.TryParse(f["height"]?.ToString(), out var h) ? h : 0
                });
            }
        }
        catch { }

        return frames;
    }

    /// <summary>
    /// Get a single frame thumbnail at a specific time
    /// </summary>
    public async Task<string?> GetThumbnailAsync(string filePath, TimeSpan timestamp, string outputDir, int width = 320)
    {
        var outputPath = Path.Combine(outputDir, $"thumb_{timestamp.TotalSeconds:F2}.jpg");
        if (File.Exists(outputPath)) return outputPath;

        var engine = new FFmpegEngine();
        var success = await engine.GenerateThumbnailAsync(filePath, outputPath, timestamp, width);
        return success ? outputPath : null;
    }

    /// <summary>
    /// Detect hardware acceleration capabilities
    /// </summary>
    public async Task<List<string>> GetHardwareAcceleratorsAsync(CancellationToken cancellationToken = default)
    {
        var ffmpegPath = BinaryExtractor.FFmpegPath;
        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = "-hide_banner -hwaccels",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(psi);
        if (process == null) return [];

        // Read stdout and stderr concurrently to prevent deadlock
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(outputTask, stderrTask);
        await process.WaitForExitAsync(cancellationToken);

        var output = outputTask.Result;
        var accelerators = new List<string>();
        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        bool headerPassed = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed == "Hardware acceleration methods:")
            {
                headerPassed = true;
                continue;
            }
            if (headerPassed && !string.IsNullOrEmpty(trimmed))
            {
                accelerators.Add(trimmed);
            }
        }

        return accelerators;
    }

    /// <summary>
    /// Get available encoders
    /// </summary>
    public async Task<List<string>> GetEncodersAsync(CancellationToken cancellationToken = default)
    {
        var ffmpegPath = BinaryExtractor.FFmpegPath;
        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = "-hide_banner -encoders",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(psi);
        if (process == null) return [];

        // Read stdout and stderr concurrently to prevent deadlock
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(outputTask, stderrTask);
        await process.WaitForExitAsync(cancellationToken);

        var output = outputTask.Result;
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith("=") && !l.StartsWith("Encoders"))
            .ToList();
    }

    private async Task<string> ExecuteAsync(string arguments, CancellationToken cancellationToken = default)
    {
        var ffprobePath = BinaryExtractor.FFprobePath;

        var psi = new ProcessStartInfo
        {
            FileName = ffprobePath,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(psi);
        if (process == null) return string.Empty;

        // Read stdout and stderr concurrently to prevent deadlock
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(outputTask, stderrTask);
        await process.WaitForExitAsync(cancellationToken);

        return outputTask.Result;
    }

    private StreamInfo ParseStreamInfo(JToken stream)
    {
        var si = new StreamInfo
        {
            Index = int.TryParse(stream["index"]?.ToString(), out var idx) ? idx : 0,
            CodecName = stream["codec_name"]?.ToString() ?? "",
            CodecLongName = stream["codec_long_name"]?.ToString() ?? "",
            CodecType = stream["codec_type"]?.ToString() ?? "",
            Profile = stream["profile"]?.ToString() ?? "",
            PixelFormat = stream["pix_fmt"]?.ToString() ?? "",
            ColorSpace = stream["color_space"]?.ToString() ?? "",
            ColorTransfer = stream["color_transfer"]?.ToString() ?? "",
            ColorPrimaries = stream["color_primaries"]?.ToString() ?? "",
            FieldOrder = stream["field_order"]?.ToString() ?? "",
            SampleRate = int.TryParse(stream["sample_rate"]?.ToString(), out var sr) ? sr : 0,
            Channels = int.TryParse(stream["channels"]?.ToString(), out var ch) ? ch : 0,
            ChannelLayout = stream["channel_layout"]?.ToString() ?? "",
            SampleFormat = stream["sample_fmt"]?.ToString() ?? "",
            Width = int.TryParse(stream["width"]?.ToString(), out var w) ? w : 0,
            Height = int.TryParse(stream["height"]?.ToString(), out var h) ? h : 0,
            Bitrate = long.TryParse(stream["bit_rate"]?.ToString(), out var br) ? br : 0,
            Duration = ParseDuration(stream["duration"]?.ToString()),
            FrameCount = long.TryParse(stream["nb_frames"]?.ToString(), out var fc) ? fc : 0,
            BitsPerSample = int.TryParse(stream["bits_per_raw_sample"]?.ToString(), out var bps) ? bps : 0,
            Level = int.TryParse(stream["level"]?.ToString(), out var lvl) ? lvl : 0,
        };

        // Parse frame rate
        var fpsStr = stream["r_frame_rate"]?.ToString() ?? "";
        if (fpsStr.Contains('/'))
        {
            var parts = fpsStr.Split('/');
            if (double.TryParse(parts[0], out var num) && double.TryParse(parts[1], out var den) && den > 0)
                si.FrameRate = num / den;
        }

        // Parse aspect ratio
        si.DisplayAspectRatio = stream["display_aspect_ratio"]?.ToString() ?? "";
        si.SampleAspectRatio = stream["sample_aspect_ratio"]?.ToString() ?? "";

        // Parse tags
        var tags = stream["tags"] as JObject;
        if (tags != null)
        {
            foreach (var prop in tags.Properties())
            {
                si.Tags[prop.Name] = prop.Value?.ToString() ?? "";
            }
            si.Language = si.Tags.GetValueOrDefault("language", "");
            si.Title = si.Tags.GetValueOrDefault("title", "");
        }

        // Disposition
        var disp = stream["disposition"] as JObject;
        if (disp != null)
        {
            si.IsDefault = disp["default"]?.ToString() == "1";
            si.IsForced = disp["forced"]?.ToString() == "1";
        }

        return si;
    }

    private static TimeSpan ParseDuration(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return TimeSpan.Zero;
        if (double.TryParse(value, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var seconds))
            return TimeSpan.FromSeconds(seconds);
        if (TimeSpan.TryParse(value, out var ts))
            return ts;
        return TimeSpan.Zero;
    }
}
