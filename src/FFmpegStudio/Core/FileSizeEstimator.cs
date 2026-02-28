namespace FFmpegStudio.Core;

/// <summary>
/// Estimates the output file size based on encoding parameters.
/// </summary>
public static class FileSizeEstimator
{
    /// <summary>
    /// Estimate output file size in bytes.
    /// </summary>
    /// <param name="duration">Duration of the output</param>
    /// <param name="videoBitrateKbps">Video bitrate in kbps (0 if no video)</param>
    /// <param name="audioBitrateKbps">Audio bitrate in kbps (0 if no audio)</param>
    /// <param name="containerOverheadPercent">Container overhead percentage (default 1%)</param>
    /// <returns>Estimated file size in bytes</returns>
    public static long EstimateSize(TimeSpan duration, double videoBitrateKbps, double audioBitrateKbps, double containerOverheadPercent = 1.0)
    {
        var totalBitrateKbps = videoBitrateKbps + audioBitrateKbps;
        var durationSeconds = duration.TotalSeconds;

        // Size in bytes = bitrate (kbps) * duration (s) * 1000 / 8
        var rawSize = (long)(totalBitrateKbps * durationSeconds * 1000.0 / 8.0);

        // Add container overhead
        var overhead = (long)(rawSize * containerOverheadPercent / 100.0);

        return rawSize + overhead;
    }

    /// <summary>
    /// Estimate output file size from CRF value (approximate).
    /// Uses empirical formula based on resolution and CRF.
    /// </summary>
    public static long EstimateFromCrf(TimeSpan duration, int width, int height, double fps, int crf, string codec, double audioBitrateKbps = 128)
    {
        double videoBitrateKbps = EstimateVideoBitrateFromCrf(width, height, fps, crf, codec);
        return EstimateSize(duration, videoBitrateKbps, audioBitrateKbps);
    }

    /// <summary>
    /// Estimate video bitrate from CRF value.
    /// This is an approximation — actual results depend heavily on content complexity.
    /// </summary>
    public static double EstimateVideoBitrateFromCrf(int width, int height, double fps, int crf, string codec)
    {
        // Base bitrate for 1080p at CRF 23 (medium complexity content)
        double baseBitrateKbps = codec.ToLower() switch
        {
            "libx264" or "h264" or "h264_nvenc" or "h264_qsv" or "h264_amf" => 4500,
            "libx265" or "hevc" or "hevc_nvenc" or "hevc_qsv" or "hevc_amf" => 2800,
            "libsvtav1" or "libaom-av1" or "av1" or "av1_nvenc" or "av1_qsv" => 2200,
            "libvpx-vp9" or "vp9" => 2600,
            _ => 4500
        };

        // Scale by resolution (relative to 1080p = 1920x1080)
        double resolutionFactor = (double)(width * height) / (1920.0 * 1080.0);

        // Scale by frame rate (relative to 30fps)
        double fpsFactor = fps / 30.0;

        // CRF scaling (exponential — each +6 CRF roughly halves the bitrate)
        int baseCrf = codec.ToLower() switch
        {
            "libx264" or "h264" => 23,
            "libx265" or "hevc" => 28,
            "libsvtav1" or "libaom-av1" => 30,
            "libvpx-vp9" => 31,
            _ => 23
        };

        double crfDiff = crf - baseCrf;
        double crfFactor = Math.Pow(2.0, -crfDiff / 6.0);

        return baseBitrateKbps * resolutionFactor * fpsFactor * crfFactor;
    }

    /// <summary>
    /// Calculate the required bitrate to achieve a target file size.
    /// </summary>
    public static double CalculateBitrateForTargetSize(TimeSpan duration, long targetSizeBytes, double audioBitrateKbps = 128)
    {
        var durationSeconds = duration.TotalSeconds;
        if (durationSeconds <= 0) return 0;

        // Remove audio contribution and container overhead
        var audioSizeBytes = (long)(audioBitrateKbps * durationSeconds * 1000.0 / 8.0);
        var videoSizeBytes = targetSizeBytes * 0.99 - audioSizeBytes; // 1% container overhead

        if (videoSizeBytes <= 0) return 0;

        // bitrate (kbps) = size (bytes) * 8 / duration (s) / 1000
        return videoSizeBytes * 8.0 / durationSeconds / 1000.0;
    }

    /// <summary>
    /// Format a file size in bytes to a human-readable string.
    /// </summary>
    public static string FormatFileSize(long bytes)
    {
        if (bytes < 0) return "Unknown";

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = bytes;
        int unitIndex = 0;

        while (size >= 1024 && unitIndex < units.Length - 1)
        {
            size /= 1024;
            unitIndex++;
        }

        return $"{size:F1} {units[unitIndex]}";
    }

    /// <summary>
    /// Parse a bitrate string like "4500k" or "2.5M" to kbps.
    /// </summary>
    public static double ParseBitrateKbps(string bitrateStr)
    {
        if (string.IsNullOrWhiteSpace(bitrateStr)) return 0;

        bitrateStr = bitrateStr.Trim().ToLower();

        if (bitrateStr.EndsWith("m"))
        {
            if (double.TryParse(bitrateStr[..^1], out var mbps))
                return mbps * 1000;
        }
        else if (bitrateStr.EndsWith("k"))
        {
            if (double.TryParse(bitrateStr[..^1], out var kbps))
                return kbps;
        }
        else
        {
            if (double.TryParse(bitrateStr, out var bps))
                return bps / 1000.0;
        }

        return 0;
    }
}
