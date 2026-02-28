namespace FFmpegStudio.Models;

/// <summary>
/// Represents a chain of filters to be applied.
/// </summary>
public class FilterChain
{
    public List<FilterEntry> VideoFilters { get; set; } = [];
    public List<FilterEntry> AudioFilters { get; set; } = [];

    public string BuildVideoFilterString()
    {
        var enabled = VideoFilters.Where(f => f.IsEnabled).ToList();
        return enabled.Count == 0 ? "" : string.Join(",", enabled.Select(f => f.BuildFilterString()));
    }

    public string BuildAudioFilterString()
    {
        var enabled = AudioFilters.Where(f => f.IsEnabled).ToList();
        return enabled.Count == 0 ? "" : string.Join(",", enabled.Select(f => f.BuildFilterString()));
    }
}

/// <summary>
/// A single filter entry with name and parameters.
/// </summary>
public class FilterEntry
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Category { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
    public Dictionary<string, string> Parameters { get; set; } = new();

    public string BuildFilterString()
    {
        if (Parameters.Count == 0) return Name;
        var paramStr = string.Join(":", Parameters.Select(p =>
            string.IsNullOrEmpty(p.Value) ? p.Key : $"{p.Key}={p.Value}"));
        return $"{Name}={paramStr}";
    }
}

/// <summary>
/// Predefined filter templates for the UI.
/// </summary>
public static class FilterTemplates
{
    public static List<FilterTemplate> VideoFilterTemplates =>
    [
        // Color & Exposure
        new() { Name = "eq", DisplayName = "Brightness/Contrast/Saturation", Category = "Color & Exposure",
            Parameters = [
                new("brightness", "0", -1.0, 1.0, 0.01, "Brightness adjustment"),
                new("contrast", "1", 0.0, 3.0, 0.01, "Contrast multiplier"),
                new("saturation", "1", 0.0, 3.0, 0.01, "Saturation multiplier"),
                new("gamma", "1", 0.1, 10.0, 0.1, "Gamma correction")
            ]},
        new() { Name = "hue", DisplayName = "Hue / Saturation", Category = "Color & Exposure",
            Parameters = [
                new("h", "0", -180, 180, 1, "Hue rotation (degrees)"),
                new("s", "1", 0, 3, 0.01, "Saturation multiplier")
            ]},
        new() { Name = "colorbalance", DisplayName = "Color Balance", Category = "Color & Exposure",
            Parameters = [
                new("rs", "0", -1, 1, 0.01, "Red shadows"),
                new("gs", "0", -1, 1, 0.01, "Green shadows"),
                new("bs", "0", -1, 1, 0.01, "Blue shadows"),
                new("rm", "0", -1, 1, 0.01, "Red midtones"),
                new("gm", "0", -1, 1, 0.01, "Green midtones"),
                new("bm", "0", -1, 1, 0.01, "Blue midtones"),
                new("rh", "0", -1, 1, 0.01, "Red highlights"),
                new("gh", "0", -1, 1, 0.01, "Green highlights"),
                new("bh", "0", -1, 1, 0.01, "Blue highlights")
            ]},
        new() { Name = "colortemperature", DisplayName = "Color Temperature", Category = "Color & Exposure",
            Parameters = [
                new("temperature", "6500", 1000, 40000, 100, "Color temperature (Kelvin)")
            ]},
        new() { Name = "exposure", DisplayName = "Exposure", Category = "Color & Exposure",
            Parameters = [
                new("exposure", "0", -3, 3, 0.1, "Exposure compensation (stops)")
            ]},
        new() { Name = "vibrance", DisplayName = "Vibrance", Category = "Color & Exposure",
            Parameters = [
                new("intensity", "0", -2, 2, 0.1, "Vibrance intensity")
            ]},
        new() { Name = "curves", DisplayName = "Curves Preset", Category = "Color & Exposure",
            Parameters = [
                new("preset", "none", ["none", "color_negative", "cross_process", "darker", "increase_contrast", "lighter", "linear_contrast", "medium_contrast", "negative", "strong_contrast", "vintage"], "Curve preset")
            ]},
        new() { Name = "colorchannelmixer", DisplayName = "Channel Mixer", Category = "Color & Exposure",
            Parameters = [
                new("rr", "1", 0, 2, 0.01, "Red to Red"),
                new("rg", "0", -1, 1, 0.01, "Green to Red"),
                new("rb", "0", -1, 1, 0.01, "Blue to Red"),
                new("gr", "0", -1, 1, 0.01, "Red to Green"),
                new("gg", "1", 0, 2, 0.01, "Green to Green"),
                new("gb", "0", -1, 1, 0.01, "Blue to Green"),
                new("br", "0", -1, 1, 0.01, "Red to Blue"),
                new("bg", "0", -1, 1, 0.01, "Green to Blue"),
                new("bb", "1", 0, 2, 0.01, "Blue to Blue")
            ]},
        new() { Name = "monochrome", DisplayName = "Monochrome", Category = "Color & Exposure",
            Parameters = [
                new("cb", "0", -1, 1, 0.01, "Chroma blue"),
                new("cr", "0", -1, 1, 0.01, "Chroma red")
            ]},
        new() { Name = "negate", DisplayName = "Invert/Negate", Category = "Color & Exposure",
            Parameters = [] },

        // Blur & Sharpen
        new() { Name = "gblur", DisplayName = "Gaussian Blur", Category = "Blur & Sharpen",
            Parameters = [
                new("sigma", "1", 0.1, 100, 0.5, "Blur sigma (strength)")
            ]},
        new() { Name = "boxblur", DisplayName = "Box Blur", Category = "Blur & Sharpen",
            Parameters = [
                new("luma_radius", "2", 0, 50, 1, "Luma blur radius"),
                new("luma_power", "1", 0, 5, 1, "Luma blur power (passes)")
            ]},
        new() { Name = "unsharp", DisplayName = "Unsharp Mask (Sharpen)", Category = "Blur & Sharpen",
            Parameters = [
                new("luma_msize_x", "5", 3, 23, 2, "Luma matrix width"),
                new("luma_msize_y", "5", 3, 23, 2, "Luma matrix height"),
                new("luma_amount", "1.0", -2, 5, 0.1, "Luma amount (negative=blur)")
            ]},
        new() { Name = "cas", DisplayName = "Contrast Adaptive Sharpen", Category = "Blur & Sharpen",
            Parameters = [
                new("strength", "0.5", 0, 1, 0.05, "Sharpening strength")
            ]},
        new() { Name = "bilateral", DisplayName = "Bilateral Filter (Edge-Preserve)", Category = "Blur & Sharpen",
            Parameters = [
                new("sigmaS", "0.1", 0, 512, 1, "Spatial sigma"),
                new("sigmaR", "0.1", 0, 1, 0.01, "Range sigma")
            ]},

        // Noise
        new() { Name = "hqdn3d", DisplayName = "Denoise (HQ 3D)", Category = "Noise",
            Parameters = [
                new("luma_spatial", "4", 0, 20, 0.5, "Luma spatial strength"),
                new("chroma_spatial", "3", 0, 20, 0.5, "Chroma spatial strength"),
                new("luma_tmp", "6", 0, 20, 0.5, "Luma temporal strength")
            ]},
        new() { Name = "nlmeans", DisplayName = "Denoise (Non-Local Means)", Category = "Noise",
            Parameters = [
                new("s", "3", 0, 30, 0.5, "Denoise strength"),
                new("p", "7", 0, 99, 1, "Patch size"),
                new("r", "15", 0, 99, 1, "Research window")
            ]},
        new() { Name = "deband", DisplayName = "Deband", Category = "Noise",
            Parameters = [
                new("1thr", "0.02", 0, 0.5, 0.005, "Threshold 1"),
                new("2thr", "0.02", 0, 0.5, 0.005, "Threshold 2"),
                new("3thr", "0.02", 0, 0.5, 0.005, "Threshold 3")
            ]},
        new() { Name = "noise", DisplayName = "Add Noise/Grain", Category = "Noise",
            Parameters = [
                new("alls", "5", 0, 100, 1, "Noise strength (all)"),
                new("allf", "t+u", ["t+u", "t", "u", "a+t+u", "a+u", "a+t", "a", "p+u"], "Noise flags")
            ]},

        // Geometry
        new() { Name = "crop", DisplayName = "Crop", Category = "Geometry",
            Parameters = [
                new("w", "iw", "Output width (iw=input width)"),
                new("h", "ih", "Output height (ih=input height)"),
                new("x", "0", "X offset"),
                new("y", "0", "Y offset")
            ]},
        new() { Name = "scale", DisplayName = "Scale/Resize", Category = "Geometry",
            Parameters = [
                new("w", "-1", "Width (-1=auto, -2=auto even)"),
                new("h", "720", "Height"),
                new("flags", "lanczos", ["bilinear", "bicubic", "lanczos", "spline", "neighbor", "area", "fast_bilinear"], "Scaling algorithm")
            ]},
        new() { Name = "pad", DisplayName = "Pad/Letterbox", Category = "Geometry",
            Parameters = [
                new("w", "iw", "Output width"),
                new("h", "ih", "Output height"),
                new("x", "(ow-iw)/2", "X position"),
                new("y", "(oh-ih)/2", "Y position"),
                new("color", "black", "Pad color")
            ]},
        new() { Name = "rotate", DisplayName = "Rotate (Arbitrary)", Category = "Geometry",
            Parameters = [
                new("a", "0", "Angle in radians (PI/2=90deg)")
            ]},
        new() { Name = "transpose", DisplayName = "Rotate 90/180/270", Category = "Geometry",
            Parameters = [
                new("dir", "1", ["0", "1", "2", "3"], "Direction: 0=90ccw+vflip, 1=90cw, 2=90ccw, 3=90cw+vflip")
            ]},
        new() { Name = "hflip", DisplayName = "Flip Horizontal", Category = "Geometry", Parameters = [] },
        new() { Name = "vflip", DisplayName = "Flip Vertical", Category = "Geometry", Parameters = [] },

        // Overlay & Text
        new() { Name = "drawtext", DisplayName = "Draw Text", Category = "Overlay & Text",
            Parameters = [
                new("text", "Hello", "Text to display"),
                new("fontsize", "48", "Font size"),
                new("fontcolor", "white", "Font color"),
                new("x", "(w-text_w)/2", "X position"),
                new("y", "(h-text_h)/2", "Y position"),
                new("shadowcolor", "black", "Shadow color"),
                new("shadowx", "2", "Shadow X offset"),
                new("shadowy", "2", "Shadow Y offset")
            ]},
        new() { Name = "drawbox", DisplayName = "Draw Box", Category = "Overlay & Text",
            Parameters = [
                new("x", "10", "X position"),
                new("y", "10", "Y position"),
                new("w", "100", "Width"),
                new("h", "100", "Height"),
                new("color", "red@0.5", "Color with opacity"),
                new("t", "fill", "Thickness or 'fill'")
            ]},

        // Keying
        new() { Name = "chromakey", DisplayName = "Chroma Key (Green Screen)", Category = "Keying",
            Parameters = [
                new("color", "0x00FF00", "Key color (hex)"),
                new("similarity", "0.01", 0.01, 1.0, 0.01, "Color similarity"),
                new("blend", "0.0", 0, 1, 0.01, "Blend amount")
            ]},
        new() { Name = "colorkey", DisplayName = "Color Key", Category = "Keying",
            Parameters = [
                new("color", "black", "Key color"),
                new("similarity", "0.01", 0.01, 1.0, 0.01, "Similarity threshold"),
                new("blend", "0.0", 0, 1, 0.01, "Blend amount")
            ]},

        // Stabilization
        new() { Name = "deshake", DisplayName = "Deshake (Quick Stabilize)", Category = "Stabilization",
            Parameters = [
                new("rx", "16", 0, 64, 1, "Search range X"),
                new("ry", "16", 0, 64, 1, "Search range Y")
            ]},

        // Vignette & Effects
        new() { Name = "vignette", DisplayName = "Vignette", Category = "Effects",
            Parameters = [
                new("angle", "PI/5", "Vignette angle (PI/5 default)")
            ]},
        new() { Name = "delogo", DisplayName = "Remove Logo/Watermark", Category = "Effects",
            Parameters = [
                new("x", "0", "X position"),
                new("y", "0", "Y position"),
                new("w", "100", "Width"),
                new("h", "50", "Height")
            ]},
        new() { Name = "pixelize", DisplayName = "Pixelate/Mosaic", Category = "Effects",
            Parameters = [
                new("w", "16", 1, 128, 1, "Block width"),
                new("h", "16", 1, 128, 1, "Block height")
            ]},
        new() { Name = "pseudocolor", DisplayName = "False Color", Category = "Effects",
            Parameters = [
                new("preset", "none", ["none", "magma", "inferno", "plasma", "viridis", "turbo", "cividis"], "Color preset")
            ]},

        // Deinterlace
        new() { Name = "yadif", DisplayName = "Deinterlace (YADIF)", Category = "Deinterlace",
            Parameters = [
                new("mode", "0", ["0", "1", "2", "3"], "Mode: 0=frame/frame, 1=field/frame, 2=frame/field, 3=field/field"),
                new("parity", "-1", ["-1", "0", "1"], "Parity: -1=auto, 0=tff, 1=bff")
            ]},
        new() { Name = "bwdif", DisplayName = "Deinterlace (BWDIF)", Category = "Deinterlace",
            Parameters = [
                new("mode", "1", ["0", "1"], "Mode: 0=frame, 1=field")
            ]},

        // Speed
        new() { Name = "setpts", DisplayName = "Video Speed", Category = "Speed",
            Parameters = [
                new("expr", "PTS", "PTS expression (0.5*PTS=2x speed, 2*PTS=0.5x)")
            ]},

        // LUT
        new() { Name = "lut3d", DisplayName = "3D LUT (.cube)", Category = "LUT",
            Parameters = [
                new("file", "", "Path to .cube LUT file")
            ]},
    ];

    public static List<FilterTemplate> AudioFilterTemplates =>
    [
        // Volume & Dynamics
        new() { Name = "volume", DisplayName = "Volume", Category = "Volume & Dynamics",
            Parameters = [
                new("volume", "1.0", 0, 5, 0.1, "Volume multiplier (1.0=original, dB also supported)")
            ]},
        new() { Name = "loudnorm", DisplayName = "Loudness Normalize (EBU R128)", Category = "Volume & Dynamics",
            Parameters = [
                new("I", "-24", -70, -5, 1, "Integrated loudness target (LUFS)"),
                new("TP", "-2", -9, 0, 0.1, "True peak target (dBTP)"),
                new("LRA", "7", 1, 20, 1, "Loudness range target (LU)")
            ]},
        new() { Name = "dynaudnorm", DisplayName = "Dynamic Normalize", Category = "Volume & Dynamics",
            Parameters = [
                new("f", "500", 10, 8000, 10, "Frame length (samples)"),
                new("g", "31", 3, 301, 2, "Gaussian window size")
            ]},
        new() { Name = "acompressor", DisplayName = "Compressor", Category = "Volume & Dynamics",
            Parameters = [
                new("threshold", "0.125", 0, 1, 0.01, "Threshold"),
                new("ratio", "2", 1, 20, 0.5, "Compression ratio"),
                new("attack", "20", 0.01, 2000, 1, "Attack (ms)"),
                new("release", "250", 0.01, 9000, 1, "Release (ms)"),
                new("makeup", "1", 1, 64, 0.5, "Makeup gain")
            ]},
        new() { Name = "alimiter", DisplayName = "Limiter", Category = "Volume & Dynamics",
            Parameters = [
                new("limit", "1", 0.0625, 1, 0.01, "Limit level"),
                new("attack", "5", 0.1, 80, 0.1, "Attack (ms)"),
                new("release", "50", 1, 8000, 1, "Release (ms)")
            ]},
        new() { Name = "agate", DisplayName = "Noise Gate", Category = "Volume & Dynamics",
            Parameters = [
                new("threshold", "0.01", 0, 1, 0.001, "Threshold"),
                new("ratio", "2", 1, 9000, 1, "Ratio"),
                new("attack", "20", 0.01, 9000, 1, "Attack (ms)"),
                new("release", "250", 0.01, 9000, 1, "Release (ms)")
            ]},

        // EQ & Tone
        new() { Name = "equalizer", DisplayName = "Parametric EQ Band", Category = "EQ & Tone",
            Parameters = [
                new("f", "1000", 20, 20000, 1, "Center frequency (Hz)"),
                new("width_type", "o", ["o", "h", "q"], "Width type: o=octave, h=Hz, q=Q"),
                new("width", "1", 0.01, 10, 0.1, "Width"),
                new("g", "0", -30, 30, 0.5, "Gain (dB)")
            ]},
        new() { Name = "bass", DisplayName = "Bass Boost/Cut", Category = "EQ & Tone",
            Parameters = [
                new("g", "0", -20, 20, 0.5, "Gain (dB)"),
                new("f", "100", 20, 500, 1, "Frequency (Hz)")
            ]},
        new() { Name = "treble", DisplayName = "Treble Boost/Cut", Category = "EQ & Tone",
            Parameters = [
                new("g", "0", -20, 20, 0.5, "Gain (dB)"),
                new("f", "3000", 1000, 20000, 100, "Frequency (Hz)")
            ]},
        new() { Name = "highpass", DisplayName = "Highpass Filter", Category = "EQ & Tone",
            Parameters = [
                new("f", "200", 1, 20000, 1, "Cutoff frequency (Hz)")
            ]},
        new() { Name = "lowpass", DisplayName = "Lowpass Filter", Category = "EQ & Tone",
            Parameters = [
                new("f", "3000", 1, 20000, 1, "Cutoff frequency (Hz)")
            ]},

        // Effects
        new() { Name = "aecho", DisplayName = "Echo", Category = "Effects",
            Parameters = [
                new("in_gain", "0.6", 0, 1, 0.1, "Input gain"),
                new("out_gain", "0.3", 0, 1, 0.1, "Output gain"),
                new("delays", "1000", "Delay in ms (use | for multiple)"),
                new("decays", "0.5", "Decay factor (use | for multiple)")
            ]},
        new() { Name = "chorus", DisplayName = "Chorus", Category = "Effects",
            Parameters = [
                new("in_gain", "0.4", 0, 1, 0.1, "Input gain"),
                new("out_gain", "0.4", 0, 1, 0.1, "Output gain"),
                new("delays", "25", "Delay(s) in ms"),
                new("decays", "0.4", "Decay factor(s)"),
                new("speeds", "2", "Modulation speed(s)"),
                new("depths", "1", "Modulation depth(s)")
            ]},
        new() { Name = "flanger", DisplayName = "Flanger", Category = "Effects",
            Parameters = [
                new("delay", "0", 0, 30, 1, "Base delay (ms)"),
                new("depth", "2", 0, 10, 0.5, "Sweep depth (ms)"),
                new("speed", "0.5", 0.1, 10, 0.1, "Sweep speed (Hz)")
            ]},
        new() { Name = "aphaser", DisplayName = "Phaser", Category = "Effects",
            Parameters = [
                new("in_gain", "0.4", 0, 1, 0.1, "Input gain"),
                new("out_gain", "0.74", 0, 1, 0.1, "Output gain"),
                new("delay", "3.0", 0.1, 5, 0.1, "Delay (ms)"),
                new("speed", "0.5", 0.1, 2, 0.1, "Speed (Hz)")
            ]},
        new() { Name = "tremolo", DisplayName = "Tremolo", Category = "Effects",
            Parameters = [
                new("f", "5", 0.1, 20000, 0.1, "Frequency (Hz)"),
                new("d", "0.5", 0, 1, 0.1, "Depth")
            ]},
        new() { Name = "vibrato", DisplayName = "Vibrato", Category = "Effects",
            Parameters = [
                new("f", "5", 0.1, 20000, 0.1, "Frequency (Hz)"),
                new("d", "0.5", 0, 1, 0.1, "Depth")
            ]},
        new() { Name = "crystalizer", DisplayName = "Crystalizer", Category = "Effects",
            Parameters = [
                new("i", "2", -10, 10, 0.1, "Intensity")
            ]},
        new() { Name = "aexciter", DisplayName = "Harmonic Exciter", Category = "Effects",
            Parameters = [
                new("level_in", "1", 0, 64, 0.5, "Input level"),
                new("amount", "1", 0, 64, 0.5, "Amount"),
                new("freq", "7500", 2000, 12000, 100, "Frequency (Hz)")
            ]},

        // Stereo & Spatial
        new() { Name = "stereowiden", DisplayName = "Stereo Widen", Category = "Stereo & Spatial",
            Parameters = [
                new("delay", "20", 1, 100, 1, "Delay (ms)"),
                new("feedback", "0.3", 0, 0.9, 0.1, "Feedback"),
                new("crossfeed", "0.3", 0, 0.8, 0.1, "Crossfeed")
            ]},
        new() { Name = "extrastereo", DisplayName = "Extra Stereo", Category = "Stereo & Spatial",
            Parameters = [
                new("m", "2.5", 0, 10, 0.1, "Multiplier (>1 wider, <1 narrower)")
            ]},
        new() { Name = "crossfeed", DisplayName = "Headphone Crossfeed", Category = "Stereo & Spatial",
            Parameters = [
                new("strength", "0.2", 0, 1, 0.05, "Crossfeed strength")
            ]},

        // Noise & Repair
        new() { Name = "afftdn", DisplayName = "FFT Denoise", Category = "Noise & Repair",
            Parameters = [
                new("nf", "-25", -80, -10, 1, "Noise floor (dB)")
            ]},
        new() { Name = "arnndn", DisplayName = "RNN Denoise", Category = "Noise & Repair",
            Parameters = [
                new("m", "", "Model file path (optional)")
            ]},
        new() { Name = "silenceremove", DisplayName = "Remove Silence", Category = "Noise & Repair",
            Parameters = [
                new("start_periods", "1", "Number of leading silence periods to trim"),
                new("start_threshold", "-50dB", "Start threshold"),
                new("stop_periods", "-1", "Number of trailing silence periods (-1=all)"),
                new("stop_threshold", "-50dB", "Stop threshold")
            ]},
        new() { Name = "adeclick", DisplayName = "De-click", Category = "Noise & Repair",
            Parameters = [
                new("w", "55", 10, 100, 1, "Window size"),
                new("o", "75", 50, 100, 1, "Overlap")
            ]},
        new() { Name = "adeclip", DisplayName = "De-clip", Category = "Noise & Repair",
            Parameters = [
                new("w", "55", 10, 100, 1, "Window size")
            ]},
        new() { Name = "dialoguenhance", DisplayName = "Dialogue Enhance", Category = "Noise & Repair",
            Parameters = [
                new("original", "1", 0, 1, 0.1, "Original level"),
                new("enhance", "1", 0, 3, 0.1, "Enhanced level")
            ]},

        // Fade
        new() { Name = "afade", DisplayName = "Fade In/Out", Category = "Fade",
            Parameters = [
                new("t", "in", ["in", "out"], "Fade type"),
                new("st", "0", "Start time (seconds)"),
                new("d", "3", "Duration (seconds)"),
                new("curve", "tri", ["tri", "qsin", "hsin", "esin", "log", "ipar", "qua", "cub", "squ", "cbr", "par", "exp", "iqsin", "ihsin", "dese", "desi", "losi", "sinc", "isinc", "nofade"], "Curve type")
            ]},

        // Tempo & Pitch
        new() { Name = "atempo", DisplayName = "Tempo Change", Category = "Tempo & Pitch",
            Parameters = [
                new("tempo", "1.0", 0.5, 100, 0.05, "Tempo multiplier (0.5=half, 2.0=double)")
            ]},
        new() { Name = "asetrate", DisplayName = "Pitch Shift (via Sample Rate)", Category = "Tempo & Pitch",
            Parameters = [
                new("r", "44100", 8000, 192000, 100, "New sample rate (affects pitch)")
            ]},
    ];
}

/// <summary>
/// Template for creating filter entries in the UI.
/// </summary>
public class FilterTemplate
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Category { get; set; } = "";
    public List<FilterParameterDef> Parameters { get; set; } = [];
}

/// <summary>
/// Definition of a filter parameter with UI hints.
/// </summary>
public class FilterParameterDef
{
    public string Key { get; set; }
    public string DefaultValue { get; set; }
    public double? Min { get; set; }
    public double? Max { get; set; }
    public double? Step { get; set; }
    public string Description { get; set; }
    public string[]? Options { get; set; } // For dropdown selections

    // Numeric slider parameter
    public FilterParameterDef(string key, string defaultValue, double min, double max, double step, string description)
    {
        Key = key; DefaultValue = defaultValue; Min = min; Max = max; Step = step; Description = description;
    }

    // Dropdown parameter
    public FilterParameterDef(string key, string defaultValue, string[] options, string description)
    {
        Key = key; DefaultValue = defaultValue; Options = options; Description = description;
    }

    // Text parameter
    public FilterParameterDef(string key, string defaultValue, string description)
    {
        Key = key; DefaultValue = defaultValue; Description = description;
    }

    public FilterParameterDef() { Key = ""; DefaultValue = ""; Description = ""; }
}
