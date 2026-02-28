using System.Text;

namespace FFmpegStudio.Core;

/// <summary>
/// Fluent builder for constructing FFmpeg command-line arguments.
/// Supports all major FFmpeg operations in a chainable API.
/// </summary>
public class CommandBuilder
{
    private readonly List<string> _globalOptions = [];
    private readonly List<InputSpec> _inputs = [];
    private readonly List<string> _filterComplex = [];
    private readonly List<string> _videoOptions = [];
    private readonly List<string> _audioOptions = [];
    private readonly List<string> _subtitleOptions = [];
    private readonly List<string> _mappings = [];
    private readonly List<string> _metadata = [];
    private readonly List<string> _miscOptions = [];
    private string? _output;
    private bool _overwrite = true;
    private bool _twoPass;
    private int _passNumber;

    #region Global Options

    public CommandBuilder HideBanner()
    {
        _globalOptions.Add("-hide_banner");
        return this;
    }

    public CommandBuilder Overwrite(bool overwrite = true)
    {
        _overwrite = overwrite;
        return this;
    }

    public CommandBuilder LogLevel(string level = "error")
    {
        _globalOptions.Add($"-loglevel {level}");
        return this;
    }

    public CommandBuilder HardwareAccel(string accel)
    {
        _globalOptions.Add($"-hwaccel {accel}");
        return this;
    }

    public CommandBuilder Threads(int count)
    {
        _globalOptions.Add($"-threads {count}");
        return this;
    }

    #endregion

    #region Input

    public CommandBuilder Input(string filePath, string? options = null)
    {
        _inputs.Add(new InputSpec { Path = filePath, Options = options });
        return this;
    }

    public CommandBuilder InputWithSeek(string filePath, TimeSpan startTime, TimeSpan? duration = null)
    {
        var opts = $"-ss {FormatTime(startTime)}";
        if (duration.HasValue) opts += $" -t {FormatTime(duration.Value)}";
        _inputs.Add(new InputSpec { Path = filePath, Options = opts });
        return this;
    }

    public CommandBuilder InputWithOptions(string filePath, string options)
    {
        _inputs.Add(new InputSpec { Path = filePath, Options = options });
        return this;
    }

    #endregion

    #region Video Options

    public CommandBuilder VideoCodec(string codec)
    {
        _videoOptions.Add($"-c:v {codec}");
        return this;
    }

    public CommandBuilder VideoBitrate(string bitrate)
    {
        _videoOptions.Add($"-b:v {bitrate}");
        return this;
    }

    public CommandBuilder Crf(int value)
    {
        _videoOptions.Add($"-crf {value}");
        return this;
    }

    public CommandBuilder Preset(string preset)
    {
        _videoOptions.Add($"-preset {preset}");
        return this;
    }

    public CommandBuilder Tune(string tune)
    {
        _videoOptions.Add($"-tune {tune}");
        return this;
    }

    public CommandBuilder Profile(string profile)
    {
        _videoOptions.Add($"-profile:v {profile}");
        return this;
    }

    public CommandBuilder Level(string level)
    {
        _videoOptions.Add($"-level {level}");
        return this;
    }

    public CommandBuilder PixelFormat(string format)
    {
        _videoOptions.Add($"-pix_fmt {format}");
        return this;
    }

    public CommandBuilder FrameRate(double fps)
    {
        _videoOptions.Add($"-r {fps:F3}");
        return this;
    }

    public CommandBuilder KeyframeInterval(int interval)
    {
        _videoOptions.Add($"-g {interval}");
        return this;
    }

    public CommandBuilder MaxBFrames(int count)
    {
        _videoOptions.Add($"-bf {count}");
        return this;
    }

    public CommandBuilder Scale(int width, int height)
    {
        _videoOptions.Add($"-s {width}x{height}");
        return this;
    }

    public CommandBuilder AspectRatio(string ratio)
    {
        _videoOptions.Add($"-aspect {ratio}");
        return this;
    }

    public CommandBuilder NoVideo()
    {
        _videoOptions.Add("-vn");
        return this;
    }

    public CommandBuilder VideoFrames(int count)
    {
        _videoOptions.Add($"-vframes {count}");
        return this;
    }

    public CommandBuilder MaxRate(string rate)
    {
        _videoOptions.Add($"-maxrate {rate}");
        return this;
    }

    public CommandBuilder BufSize(string size)
    {
        _videoOptions.Add($"-bufsize {size}");
        return this;
    }

    #endregion

    #region Audio Options

    public CommandBuilder AudioCodec(string codec)
    {
        _audioOptions.Add($"-c:a {codec}");
        return this;
    }

    public CommandBuilder AudioBitrate(string bitrate)
    {
        _audioOptions.Add($"-b:a {bitrate}");
        return this;
    }

    public CommandBuilder AudioSampleRate(int rate)
    {
        _audioOptions.Add($"-ar {rate}");
        return this;
    }

    public CommandBuilder AudioChannels(int channels)
    {
        _audioOptions.Add($"-ac {channels}");
        return this;
    }

    public CommandBuilder AudioQuality(int quality)
    {
        _audioOptions.Add($"-q:a {quality}");
        return this;
    }

    public CommandBuilder NoAudio()
    {
        _audioOptions.Add("-an");
        return this;
    }

    #endregion

    #region Subtitle Options

    public CommandBuilder SubtitleCodec(string codec)
    {
        _subtitleOptions.Add($"-c:s {codec}");
        return this;
    }

    public CommandBuilder NoSubtitles()
    {
        _subtitleOptions.Add("-sn");
        return this;
    }

    #endregion

    #region Filters

    public CommandBuilder VideoFilter(string filter)
    {
        _videoOptions.Add($"-vf \"{filter}\"");
        return this;
    }

    public CommandBuilder AudioFilter(string filter)
    {
        _audioOptions.Add($"-af \"{filter}\"");
        return this;
    }

    public CommandBuilder FilterComplex(string filter)
    {
        _filterComplex.Add(filter);
        return this;
    }

    #endregion

    #region Mapping & Metadata

    public CommandBuilder Map(string mapping)
    {
        _mappings.Add($"-map {mapping}");
        return this;
    }

    public CommandBuilder MapAll()
    {
        _mappings.Add("-map 0");
        return this;
    }

    public CommandBuilder SetMetadata(string key, string value)
    {
        _metadata.Add($"-metadata {key}=\"{value}\"");
        return this;
    }

    public CommandBuilder CopyMetadata(int inputIndex = 0)
    {
        _metadata.Add($"-map_metadata {inputIndex}");
        return this;
    }

    public CommandBuilder CopyChapters(int inputIndex = 0)
    {
        _metadata.Add($"-map_chapters {inputIndex}");
        return this;
    }

    #endregion

    #region Trimming

    public CommandBuilder SeekTo(TimeSpan time)
    {
        _miscOptions.Add($"-ss {FormatTime(time)}");
        return this;
    }

    public CommandBuilder Duration(TimeSpan duration)
    {
        _miscOptions.Add($"-t {FormatTime(duration)}");
        return this;
    }

    public CommandBuilder EndAt(TimeSpan time)
    {
        _miscOptions.Add($"-to {FormatTime(time)}");
        return this;
    }

    #endregion

    #region Two-Pass

    public CommandBuilder TwoPass(int passNumber)
    {
        _twoPass = true;
        _passNumber = passNumber;
        return this;
    }

    #endregion

    #region Streaming

    public CommandBuilder Format(string format)
    {
        _miscOptions.Add($"-f {format}");
        return this;
    }

    public CommandBuilder MovFlags(string flags)
    {
        _miscOptions.Add($"-movflags {flags}");
        return this;
    }

    #endregion

    #region Output

    public CommandBuilder OutputFile(string path)
    {
        _output = path;
        return this;
    }

    public CommandBuilder OutputNull()
    {
        _output = "NUL";
        return this;
    }

    #endregion

    #region Custom

    public CommandBuilder Custom(string option)
    {
        _miscOptions.Add(option);
        return this;
    }

    #endregion

    /// <summary>
    /// Build the complete command-line argument string.
    /// </summary>
    public string Build()
    {
        var sb = new StringBuilder();

        // Global options
        if (_overwrite) sb.Append("-y ");
        foreach (var opt in _globalOptions)
            sb.Append($"{opt} ");

        // Input files with their options
        foreach (var input in _inputs)
        {
            if (!string.IsNullOrEmpty(input.Options))
                sb.Append($"{input.Options} ");
            sb.Append($"-i \"{input.Path}\" ");
        }

        // Filter complex
        if (_filterComplex.Count > 0)
        {
            sb.Append($"-filter_complex \"{string.Join(";", _filterComplex)}\" ");
        }

        // Mappings
        foreach (var map in _mappings)
            sb.Append($"{map} ");

        // Video options
        foreach (var opt in _videoOptions)
            sb.Append($"{opt} ");

        // Audio options
        foreach (var opt in _audioOptions)
            sb.Append($"{opt} ");

        // Subtitle options
        foreach (var opt in _subtitleOptions)
            sb.Append($"{opt} ");

        // Metadata
        foreach (var meta in _metadata)
            sb.Append($"{meta} ");

        // Two-pass
        if (_twoPass)
        {
            sb.Append($"-pass {_passNumber} ");
        }

        // Misc options
        foreach (var opt in _miscOptions)
            sb.Append($"{opt} ");

        // Output
        if (_output != null)
        {
            if (_output == "NUL")
                sb.Append($"-f null NUL");
            else
                sb.Append($"\"{_output}\"");
        }

        return sb.ToString().Trim();
    }

    public override string ToString() => Build();

    private static string FormatTime(TimeSpan time)
    {
        return $"{(int)time.TotalHours:D2}:{time.Minutes:D2}:{time.Seconds:D2}.{time.Milliseconds:D3}";
    }

    private class InputSpec
    {
        public string Path { get; set; } = "";
        public string? Options { get; set; }
    }
}
