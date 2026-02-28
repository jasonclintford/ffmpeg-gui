using System.Globalization;
using System.Text.RegularExpressions;

namespace FFmpegStudio.Core;

/// <summary>
/// Parses FFmpeg stderr output to extract progress information.
/// FFmpeg outputs lines like:
///   frame=  123 fps= 45 q=28.0 size=    1024kB time=00:00:05.12 bitrate= 1638.4kbits/s speed=1.5x
/// </summary>
public partial class ProgressParser
{
    private readonly TimeSpan? _totalDuration;

    [GeneratedRegex(@"frame=\s*(\d+)")]
    private static partial Regex FrameRegex();

    [GeneratedRegex(@"fps=\s*([\d.]+)")]
    private static partial Regex FpsRegex();

    [GeneratedRegex(@"size=\s*([\d.]+)\s*(kB|mB|B)")]
    private static partial Regex SizeRegex();

    [GeneratedRegex(@"time=\s*(-?)(\d{2}):(\d{2}):(\d{2})\.(\d{2,3})")]
    private static partial Regex TimeRegex();

    [GeneratedRegex(@"bitrate=\s*([\d.]+)\s*kbits/s")]
    private static partial Regex BitrateRegex();

    [GeneratedRegex(@"speed=\s*([\d.]+)x")]
    private static partial Regex SpeedRegex();

    public ProgressParser(TimeSpan? totalDuration = null)
    {
        _totalDuration = totalDuration;
    }

    public FFmpegProgressEventArgs? Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;

        var timeMatch = TimeRegex().Match(line);
        if (!timeMatch.Success) return null;

        var args = new FFmpegProgressEventArgs();

        // Parse time
        var isNegative = timeMatch.Groups[1].Value == "-";
        var hours = int.Parse(timeMatch.Groups[2].Value);
        var minutes = int.Parse(timeMatch.Groups[3].Value);
        var seconds = int.Parse(timeMatch.Groups[4].Value);
        var msStr = timeMatch.Groups[5].Value;
        var milliseconds = msStr.Length == 2 ? int.Parse(msStr) * 10 : int.Parse(msStr);

        var currentTime = new TimeSpan(0, hours, minutes, seconds, milliseconds);
        if (isNegative) currentTime = currentTime.Negate();
        args.CurrentTime = currentTime;
        args.TotalDuration = _totalDuration;

        // Calculate percentage
        if (_totalDuration.HasValue && _totalDuration.Value.TotalSeconds > 0)
        {
            args.Percentage = Math.Min(100.0, (currentTime.TotalSeconds / _totalDuration.Value.TotalSeconds) * 100.0);
        }

        // Parse frame
        var frameMatch = FrameRegex().Match(line);
        if (frameMatch.Success)
            args.Frame = int.Parse(frameMatch.Groups[1].Value);

        // Parse FPS
        var fpsMatch = FpsRegex().Match(line);
        if (fpsMatch.Success && double.TryParse(fpsMatch.Groups[1].Value, CultureInfo.InvariantCulture, out var fps))
            args.Fps = fps;

        // Parse size
        var sizeMatch = SizeRegex().Match(line);
        if (sizeMatch.Success && double.TryParse(sizeMatch.Groups[1].Value, CultureInfo.InvariantCulture, out var size))
        {
            args.Size = sizeMatch.Groups[2].Value switch
            {
                "mB" => (long)(size * 1024 * 1024),
                "kB" => (long)(size * 1024),
                _ => (long)size
            };
        }

        // Parse bitrate
        var bitrateMatch = BitrateRegex().Match(line);
        if (bitrateMatch.Success && double.TryParse(bitrateMatch.Groups[1].Value, CultureInfo.InvariantCulture, out var bitrate))
            args.Bitrate = bitrate;

        // Parse speed
        var speedMatch = SpeedRegex().Match(line);
        if (speedMatch.Success && double.TryParse(speedMatch.Groups[1].Value, CultureInfo.InvariantCulture, out var speed))
            args.Speed = speed;

        return args;
    }
}
