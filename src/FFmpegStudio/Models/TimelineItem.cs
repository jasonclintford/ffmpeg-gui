namespace FFmpegStudio.Models;

/// <summary>
/// Represents a clip on the timeline.
/// </summary>
public class TimelineItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FilePath { get; set; } = "";
    public string FileName { get; set; } = "";
    public TimeSpan SourceStart { get; set; }
    public TimeSpan SourceEnd { get; set; }
    public TimeSpan TimelineStart { get; set; }
    public TimeSpan Duration => SourceEnd - SourceStart;
    public int TrackIndex { get; set; }
    public MediaInfo? MediaInfo { get; set; }

    // Filter effects applied to this clip
    public FilterChain Filters { get; set; } = new();

    // Volume for audio mixing
    public double Volume { get; set; } = 1.0;

    // Speed multiplier
    public double Speed { get; set; } = 1.0;

    // Transition to next clip
    public TransitionInfo? Transition { get; set; }
}

/// <summary>
/// Transition between two clips.
/// </summary>
public class TransitionInfo
{
    public string Type { get; set; } = "fade";
    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(1);

    public static readonly string[] AvailableTransitions =
    [
        "fade", "wipeleft", "wiperight", "wipeup", "wipedown",
        "slideleft", "slideright", "slideup", "slidedown",
        "circlecrop", "rectcrop", "distance", "fadeblack", "fadewhite",
        "radial", "smoothleft", "smoothright", "smoothup", "smoothdown",
        "circleopen", "circleclose", "vertopen", "vertclose",
        "horzopen", "horzclose", "dissolve", "pixelize",
        "diagtl", "diagtr", "diagbl", "diagbr",
        "hlslice", "hrslice", "vuslice", "vdslice",
        "hblur", "fadegrays", "squeezev", "squeezeh",
        "zoomin", "hlwind", "hrwind", "vuwind", "vdwind",
        "coverleft", "coverright", "coverup", "coverdown",
        "revealleft", "revealright", "revealup", "revealdown"
    ];
}
