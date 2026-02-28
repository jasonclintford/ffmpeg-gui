using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using FFmpegStudio.Services;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

/// <summary>
/// Observable wrapper around TimelineItem for UI data-binding.
/// </summary>
public partial class TimelineClipViewModel : ObservableObject
{
    [ObservableProperty] private string _id = Guid.NewGuid().ToString();
    [ObservableProperty] private string _fileName = "";
    [ObservableProperty] private string _filePath = "";
    [ObservableProperty] private TimeSpan _sourceStart;
    [ObservableProperty] private TimeSpan _sourceEnd;
    [ObservableProperty] private TimeSpan _timelineStart;
    [ObservableProperty] private int _trackIndex;
    [ObservableProperty] private double _volume = 1.0;
    [ObservableProperty] private double _speed = 1.0;
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private string? _thumbnailPath;
    [ObservableProperty] private string _transitionType = "none";
    [ObservableProperty] private double _transitionDuration = 1.0;

    public TimeSpan Duration => SourceEnd - SourceStart;
    public TimeSpan ScaledDuration => TimeSpan.FromTicks((long)(Duration.Ticks / Speed));
    public MediaInfo? MediaInfo { get; set; }
    public FilterChain Filters { get; set; } = new();

    public TimelineItem ToModel()
    {
        var item = new TimelineItem
        {
            Id = Id,
            FilePath = FilePath,
            FileName = FileName,
            SourceStart = SourceStart,
            SourceEnd = SourceEnd,
            TimelineStart = TimelineStart,
            TrackIndex = TrackIndex,
            Volume = Volume,
            Speed = Speed,
            Filters = Filters,
            MediaInfo = MediaInfo
        };

        if (TransitionType != "none")
        {
            item.Transition = new TransitionInfo
            {
                Type = TransitionType,
                Duration = TimeSpan.FromSeconds(TransitionDuration)
            };
        }

        return item;
    }
}

/// <summary>
/// Represents a single track (row) on the timeline.
/// </summary>
public partial class TimelineTrackViewModel : ObservableObject
{
    [ObservableProperty] private string _name = "Track 1";
    [ObservableProperty] private int _index;
    [ObservableProperty] private bool _isLocked;
    [ObservableProperty] private bool _isMuted;
    [ObservableProperty] private bool _isVisible = true;
    [ObservableProperty] private double _volume = 1.0;
    [ObservableProperty] private string _type = "Video"; // Video, Audio

    public ObservableCollection<TimelineClipViewModel> Clips { get; } = [];
}

public partial class TimelineViewModel : ObservableObject
{
    private readonly ThumbnailService _thumbnailService;
    private readonly FFmpegEngine _engine = new();
    private readonly FFprobeEngine _ffprobe = new();

    // Tracks
    public ObservableCollection<TimelineTrackViewModel> Tracks { get; } = [];
    [ObservableProperty] private TimelineTrackViewModel? _selectedTrack;

    // Selected clip
    [ObservableProperty] private TimelineClipViewModel? _selectedClip;

    // Playhead / timeline state
    [ObservableProperty] private TimeSpan _playheadPosition;
    [ObservableProperty] private TimeSpan _totalDuration;
    [ObservableProperty] private double _zoomLevel = 1.0; // pixels per second
    [ObservableProperty] private double _scrollOffset;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _snapToClips = true;
    [ObservableProperty] private bool _snapToMarkers = true;
    [ObservableProperty] private bool _rippleEdit;

    // Markers
    public ObservableCollection<TimelineMarker> Markers { get; } = [];

    // Output / Render
    [ObservableProperty] private string _outputPath = "";
    [ObservableProperty] private EncodingPreset? _outputPreset;
    [ObservableProperty] private bool _isRendering;
    [ObservableProperty] private double _renderProgress;
    [ObservableProperty] private string _renderStatus = "";

    // Status
    [ObservableProperty] private string _statusText = "Timeline ready";

    // Available transitions
    public string[] TransitionTypes => ["none", .. TransitionInfo.AvailableTransitions];
    public double[] ZoomLevels => [0.25, 0.5, 1.0, 2.0, 4.0, 8.0, 16.0];

    public TimelineViewModel(ThumbnailService thumbnailService)
    {
        _thumbnailService = thumbnailService;

        // Initialize with default tracks
        Tracks.Add(new TimelineTrackViewModel { Name = "Video 1", Index = 0, Type = "Video" });
        Tracks.Add(new TimelineTrackViewModel { Name = "Video 2", Index = 1, Type = "Video" });
        Tracks.Add(new TimelineTrackViewModel { Name = "Audio 1", Index = 2, Type = "Audio" });
        Tracks.Add(new TimelineTrackViewModel { Name = "Audio 2", Index = 3, Type = "Audio" });

        SelectedTrack = Tracks[0];
    }

    #region Clip Management

    [RelayCommand]
    private async Task AddClipAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add Clip to Timeline",
            Filter = "Media Files|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.m4v;*.ts;*.mp3;*.aac;*.flac;*.wav;*.ogg|All Files|*.*",
            Multiselect = true
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (var file in dialog.FileNames)
                await AddClipToTrackAsync(file, SelectedTrack ?? Tracks[0]);
        }
    }

    public async Task AddClipToTrackAsync(string filePath, TimelineTrackViewModel track)
    {
        try
        {
            var info = await _ffprobe.GetMediaInfoAsync(filePath);
            if (info == null) return;

            // Find the end of the last clip on this track
            var lastEnd = track.Clips.Count > 0
                ? track.Clips.Max(c => c.TimelineStart + c.ScaledDuration)
                : TimeSpan.Zero;

            var clip = new TimelineClipViewModel
            {
                FileName = info.FileName,
                FilePath = filePath,
                SourceStart = TimeSpan.Zero,
                SourceEnd = info.Duration,
                TimelineStart = lastEnd,
                TrackIndex = track.Index,
                MediaInfo = info
            };

            // Generate thumbnail
            var thumb = await _thumbnailService.GetThumbnailAsync(filePath, TimeSpan.FromSeconds(1));
            clip.ThumbnailPath = thumb;

            track.Clips.Add(clip);
            UpdateTotalDuration();
            StatusText = $"Added: {info.FileName}";
        }
        catch (Exception ex)
        {
            StatusText = $"Error adding clip: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RemoveSelectedClip()
    {
        if (SelectedClip == null) return;

        var track = Tracks.FirstOrDefault(t => t.Index == SelectedClip.TrackIndex);
        if (track != null)
        {
            track.Clips.Remove(SelectedClip);

            if (RippleEdit)
                RippleClipsAfterRemoval(track, SelectedClip.TimelineStart);

            SelectedClip = null;
            UpdateTotalDuration();
        }
    }

    [RelayCommand]
    private void DuplicateSelectedClip()
    {
        if (SelectedClip == null) return;

        var track = Tracks.FirstOrDefault(t => t.Index == SelectedClip.TrackIndex);
        if (track == null) return;

        var newClip = new TimelineClipViewModel
        {
            FileName = SelectedClip.FileName,
            FilePath = SelectedClip.FilePath,
            SourceStart = SelectedClip.SourceStart,
            SourceEnd = SelectedClip.SourceEnd,
            TimelineStart = SelectedClip.TimelineStart + SelectedClip.ScaledDuration,
            TrackIndex = SelectedClip.TrackIndex,
            Volume = SelectedClip.Volume,
            Speed = SelectedClip.Speed,
            ThumbnailPath = SelectedClip.ThumbnailPath,
            MediaInfo = SelectedClip.MediaInfo,
            Filters = SelectedClip.Filters
        };

        track.Clips.Add(newClip);
        SelectedClip = newClip;
        UpdateTotalDuration();
    }

    [RelayCommand]
    private void SplitAtPlayhead()
    {
        if (SelectedClip == null) return;

        var clip = SelectedClip;
        var track = Tracks.FirstOrDefault(t => t.Index == clip.TrackIndex);
        if (track == null) return;

        // Check if playhead is within this clip
        var clipEnd = clip.TimelineStart + clip.ScaledDuration;
        if (PlayheadPosition <= clip.TimelineStart || PlayheadPosition >= clipEnd) return;

        // Calculate the split point in source time
        var timeIntoClip = PlayheadPosition - clip.TimelineStart;
        var sourceTimeIntoClip = TimeSpan.FromTicks((long)(timeIntoClip.Ticks * clip.Speed));
        var splitSourceTime = clip.SourceStart + sourceTimeIntoClip;

        // Create second half
        var secondHalf = new TimelineClipViewModel
        {
            FileName = clip.FileName,
            FilePath = clip.FilePath,
            SourceStart = splitSourceTime,
            SourceEnd = clip.SourceEnd,
            TimelineStart = PlayheadPosition,
            TrackIndex = clip.TrackIndex,
            Volume = clip.Volume,
            Speed = clip.Speed,
            ThumbnailPath = clip.ThumbnailPath,
            MediaInfo = clip.MediaInfo
        };

        // Trim first half
        clip.SourceEnd = splitSourceTime;

        track.Clips.Add(secondHalf);
        StatusText = "Clip split at playhead";
    }

    #endregion

    #region Track Management

    [RelayCommand]
    private void AddTrack(string type)
    {
        var trackType = type == "Audio" ? "Audio" : "Video";
        var existingCount = Tracks.Count(t => t.Type == trackType);
        var track = new TimelineTrackViewModel
        {
            Name = $"{trackType} {existingCount + 1}",
            Index = Tracks.Count,
            Type = trackType
        };
        Tracks.Add(track);
    }

    [RelayCommand]
    private void RemoveTrack(TimelineTrackViewModel? track)
    {
        if (track == null || Tracks.Count <= 1) return;
        Tracks.Remove(track);
        // Re-index
        for (int i = 0; i < Tracks.Count; i++)
            Tracks[i].Index = i;
    }

    #endregion

    #region Markers

    [RelayCommand]
    private void AddMarker()
    {
        var marker = new TimelineMarker
        {
            Position = PlayheadPosition,
            Name = $"Marker {Markers.Count + 1}",
            Color = "#FFD700"
        };
        Markers.Add(marker);
    }

    [RelayCommand]
    private void RemoveMarker(TimelineMarker? marker)
    {
        if (marker != null) Markers.Remove(marker);
    }

    [RelayCommand]
    private void GoToMarker(TimelineMarker? marker)
    {
        if (marker != null) PlayheadPosition = marker.Position;
    }

    #endregion

    #region Playback

    [RelayCommand]
    private void TogglePlayback()
    {
        IsPlaying = !IsPlaying;
        // Actual playback is handled by the UI control
    }

    [RelayCommand]
    private void GoToStart() => PlayheadPosition = TimeSpan.Zero;

    [RelayCommand]
    private void GoToEnd() => PlayheadPosition = TotalDuration;

    [RelayCommand]
    private void StepForward() => PlayheadPosition += TimeSpan.FromMilliseconds(33.33); // ~1 frame at 30fps

    [RelayCommand]
    private void StepBackward()
    {
        var newPos = PlayheadPosition - TimeSpan.FromMilliseconds(33.33);
        PlayheadPosition = newPos < TimeSpan.Zero ? TimeSpan.Zero : newPos;
    }

    [RelayCommand]
    private void ZoomIn()
    {
        var idx = Array.IndexOf(ZoomLevels, ZoomLevel);
        if (idx < ZoomLevels.Length - 1) ZoomLevel = ZoomLevels[idx + 1];
    }

    [RelayCommand]
    private void ZoomOut()
    {
        var idx = Array.IndexOf(ZoomLevels, ZoomLevel);
        if (idx > 0) ZoomLevel = ZoomLevels[idx - 1];
    }

    [RelayCommand]
    private void ZoomToFit()
    {
        // UI will calculate based on actual width
        ZoomLevel = 1.0;
    }

    #endregion

    #region Rendering

    [RelayCommand]
    private void BrowseOutput()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Rendered Output",
            Filter = "MP4 Video|*.mp4|MKV Video|*.mkv|MOV Video|*.mov|AVI Video|*.avi|All Files|*.*",
            DefaultExt = ".mp4"
        };
        if (dialog.ShowDialog() == true) OutputPath = dialog.FileName;
    }

    [RelayCommand]
    private async Task RenderAsync()
    {
        if (string.IsNullOrEmpty(OutputPath))
        {
            RenderStatus = "No output path set";
            return;
        }

        var allClips = Tracks.SelectMany(t => t.Clips).ToList();
        if (allClips.Count == 0)
        {
            RenderStatus = "No clips on timeline";
            return;
        }

        IsRendering = true;
        RenderProgress = 0;
        RenderStatus = "Building render command...";

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                RenderProgress = e.Percentage ?? 0;
                RenderStatus = $"Rendering: {e.Percentage:F1}% | {e.Speed:F1}x | {e.CurrentTime:hh\\:mm\\:ss}";
            });
        }

        try
        {
            var arguments = BuildRenderCommand(allClips);

            _engine.ProgressChanged += OnProgress;

            RenderStatus = "Rendering...";
            var result = await _engine.ExecuteAsync(arguments, TotalDuration);

            if (result.Success)
            {
                RenderProgress = 100;
                RenderStatus = "Render complete!";
            }
            else
            {
                RenderStatus = $"Render failed: {result.ErrorOutput.Split('\n').LastOrDefault()?.Trim()}";
            }
        }
        catch (Exception ex)
        {
            RenderStatus = $"Error: {ex.Message}";
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
            IsRendering = false;
        }
    }

    private string BuildRenderCommand(List<TimelineClipViewModel> clips)
    {
        var builder = new CommandBuilder().HideBanner().Overwrite();

        // Sort clips by timeline position
        var sortedClips = clips.OrderBy(c => c.TrackIndex).ThenBy(c => c.TimelineStart).ToList();

        // Simple mode: if all clips are on one video track with no overlaps, use concat
        var videoClips = sortedClips.Where(c =>
        {
            var track = Tracks.FirstOrDefault(t => t.Index == c.TrackIndex);
            return track?.Type == "Video";
        }).OrderBy(c => c.TimelineStart).ToList();

        if (videoClips.Count == 1)
        {
            // Single clip - simple trim
            var clip = videoClips[0];
            builder.InputWithSeek(clip.FilePath, clip.SourceStart, clip.Duration);

            if (clip.Speed != 1.0)
            {
                builder.VideoFilter($"setpts={1.0 / clip.Speed:F4}*PTS");
                builder.AudioFilter(BuildAtempoFilter(clip.Speed));
            }

            if (clip.Filters.VideoFilters.Count > 0)
            {
                var vf = clip.Filters.BuildVideoFilterString();
                if (!string.IsNullOrEmpty(vf)) builder.VideoFilter(vf);
            }

            builder.VideoCodec("libx264").Crf(18).Preset("fast")
                .AudioCodec("aac").AudioBitrate("192k")
                .OutputFile(OutputPath);
        }
        else if (videoClips.Count > 1 && videoClips.All(c => c.TransitionType == "none"))
        {
            // Multiple clips, no transitions - use concat filter
            foreach (var clip in videoClips)
                builder.InputWithSeek(clip.FilePath, clip.SourceStart, clip.Duration);

            var filterParts = new List<string>();
            for (int i = 0; i < videoClips.Count; i++)
            {
                var clip = videoClips[i];
                var speed = clip.Speed != 1.0 ? $"setpts={1.0 / clip.Speed:F4}*PTS," : "";
                filterParts.Add($"[{i}:v]{speed}scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2[v{i}]");
                filterParts.Add($"[{i}:a]{BuildAtempoFilter(clip.Speed)}[a{i}]");
            }

            var concatInputs = string.Join("", videoClips.Select((_, i) => $"[v{i}][a{i}]"));
            filterParts.Add($"{concatInputs}concat=n={videoClips.Count}:v=1:a=1[outv][outa]");

            foreach (var part in filterParts)
                builder.FilterComplex(part);

            builder.Map("[outv]").Map("[outa]")
                .VideoCodec("libx264").Crf(18).Preset("fast")
                .AudioCodec("aac").AudioBitrate("192k")
                .OutputFile(OutputPath);
        }
        else
        {
            // Complex mode with transitions - use xfade
            foreach (var clip in videoClips)
                builder.InputWithSeek(clip.FilePath, clip.SourceStart, clip.Duration);

            var filterParts = new List<string>();
            // Scale all inputs
            for (int i = 0; i < videoClips.Count; i++)
            {
                filterParts.Add($"[{i}:v]scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2[v{i}]");
            }

            // Chain xfade transitions
            if (videoClips.Count == 2)
            {
                var transition = videoClips[0].TransitionType != "none" ? videoClips[0].TransitionType : "fade";
                var dur = videoClips[0].TransitionDuration;
                var offset = videoClips[0].Duration.TotalSeconds - dur;
                filterParts.Add($"[v0][v1]xfade=transition={transition}:duration={dur:F2}:offset={offset:F2}[outv]");
                filterParts.Add($"[0:a][1:a]acrossfade=d={dur:F2}[outa]");
            }
            else
            {
                // Chain multiple xfade
                var prevLabel = "v0";
                double cumulativeOffset = 0;

                for (int i = 1; i < videoClips.Count; i++)
                {
                    var transition = videoClips[i - 1].TransitionType != "none" ? videoClips[i - 1].TransitionType : "fade";
                    var dur = videoClips[i - 1].TransitionDuration;
                    cumulativeOffset += videoClips[i - 1].Duration.TotalSeconds - dur;
                    var outLabel = i == videoClips.Count - 1 ? "outv" : $"xf{i}";
                    filterParts.Add($"[{prevLabel}][v{i}]xfade=transition={transition}:duration={dur:F2}:offset={cumulativeOffset:F2}[{outLabel}]");
                    prevLabel = outLabel;
                }

                // Audio crossfades
                var prevAudioLabel = "0:a";
                for (int i = 1; i < videoClips.Count; i++)
                {
                    var dur = videoClips[i - 1].TransitionDuration;
                    var outLabel = i == videoClips.Count - 1 ? "outa" : $"xa{i}";
                    filterParts.Add($"[{prevAudioLabel}][{i}:a]acrossfade=d={dur:F2}[{outLabel}]");
                    prevAudioLabel = outLabel;
                }
            }

            foreach (var part in filterParts)
                builder.FilterComplex(part);

            builder.Map("[outv]").Map("[outa]")
                .VideoCodec("libx264").Crf(18).Preset("fast")
                .AudioCodec("aac").AudioBitrate("192k")
                .OutputFile(OutputPath);
        }

        return builder.Build();
    }

    [RelayCommand]
    private void CancelRender()
    {
        _engine.Cancel();
        IsRendering = false;
        RenderStatus = "Render cancelled";
    }

    #endregion

    #region Helpers

    private void UpdateTotalDuration()
    {
        var maxEnd = TimeSpan.Zero;
        foreach (var track in Tracks)
        {
            foreach (var clip in track.Clips)
            {
                var end = clip.TimelineStart + clip.ScaledDuration;
                if (end > maxEnd) maxEnd = end;
            }
        }
        TotalDuration = maxEnd;
    }

    private void RippleClipsAfterRemoval(TimelineTrackViewModel track, TimeSpan gapStart)
    {
        var clipsAfter = track.Clips
            .Where(c => c.TimelineStart >= gapStart)
            .OrderBy(c => c.TimelineStart)
            .ToList();

        if (clipsAfter.Count == 0) return;

        // Shift all subsequent clips backward
        var gap = clipsAfter[0].TimelineStart - gapStart;
        foreach (var clip in clipsAfter)
            clip.TimelineStart -= gap;
    }

    [RelayCommand]
    private void ClearTimeline()
    {
        foreach (var track in Tracks)
            track.Clips.Clear();

        Markers.Clear();
        PlayheadPosition = TimeSpan.Zero;
        TotalDuration = TimeSpan.Zero;
        SelectedClip = null;
        StatusText = "Timeline cleared";
    }

    /// <summary>
    /// Build an atempo filter chain for the given speed.
    /// FFmpeg's atempo filter only supports 0.5-100.0, so speeds below 0.5
    /// must be achieved by chaining multiple atempo filters.
    /// E.g., speed 0.25 → "atempo=0.5,atempo=0.5"
    /// </summary>
    private static string BuildAtempoFilter(double speed)
    {
        var parts = new List<string>();
        var remaining = speed;

        if (remaining < 0.5)
        {
            while (remaining < 0.5)
            {
                parts.Add("atempo=0.5");
                remaining /= 0.5;
            }
            parts.Add(string.Format(CultureInfo.InvariantCulture, "atempo={0:F4}", remaining));
        }
        else if (remaining > 100.0)
        {
            while (remaining > 100.0)
            {
                parts.Add("atempo=100.0");
                remaining /= 100.0;
            }
            parts.Add(string.Format(CultureInfo.InvariantCulture, "atempo={0:F4}", remaining));
        }
        else
        {
            parts.Add(string.Format(CultureInfo.InvariantCulture, "atempo={0:F4}", remaining));
        }

        return string.Join(",", parts);
    }

    #endregion
}

/// <summary>
/// A marker on the timeline.
/// </summary>
public class TimelineMarker
{
    public string Name { get; set; } = "";
    public TimeSpan Position { get; set; }
    public string Color { get; set; } = "#FFD700";
    public string? Note { get; set; }
}
