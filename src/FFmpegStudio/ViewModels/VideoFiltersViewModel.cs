using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

public partial class VideoFiltersViewModel : ObservableObject
{
    private readonly FFmpegEngine _engine = new();

    [ObservableProperty] private MediaInfo? _mediaInfo;

    public ObservableCollection<FilterEntry> ActiveFilters { get; } = [];
    public ObservableCollection<FilterTemplate> AvailableFilters { get; } = [];
    public ObservableCollection<string> FilterCategories { get; } = [];

    [ObservableProperty] private string _selectedCategory = "All";
    [ObservableProperty] private string _outputPath = "";
    [ObservableProperty] private string _filterPreview = "";
    [ObservableProperty] private bool _isProcessing;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";

    public VideoFiltersViewModel()
    {
        var templates = FilterTemplates.VideoFilterTemplates;
        foreach (var t in templates) AvailableFilters.Add(t);

        var categories = templates.Select(t => t.Category).Distinct().ToList();
        FilterCategories.Add("All");
        foreach (var c in categories) FilterCategories.Add(c);
    }

    [RelayCommand]
    private void AddFilter(FilterTemplate? template)
    {
        if (template == null) return;

        var entry = new FilterEntry
        {
            Name = template.Name,
            DisplayName = template.DisplayName,
            Category = template.Category,
            IsEnabled = true
        };

        foreach (var p in template.Parameters)
            entry.Parameters[p.Key] = p.DefaultValue;

        ActiveFilters.Add(entry);
        UpdateFilterPreview();
    }

    [RelayCommand]
    private void RemoveFilter(FilterEntry? entry)
    {
        if (entry != null) ActiveFilters.Remove(entry);
        UpdateFilterPreview();
    }

    [RelayCommand]
    private void MoveFilterUp(FilterEntry? entry)
    {
        if (entry == null) return;
        var idx = ActiveFilters.IndexOf(entry);
        if (idx > 0) ActiveFilters.Move(idx, idx - 1);
        UpdateFilterPreview();
    }

    [RelayCommand]
    private void MoveFilterDown(FilterEntry? entry)
    {
        if (entry == null) return;
        var idx = ActiveFilters.IndexOf(entry);
        if (idx < ActiveFilters.Count - 1) ActiveFilters.Move(idx, idx + 1);
        UpdateFilterPreview();
    }

    public void UpdateFilterPreview()
    {
        var chain = new FilterChain { VideoFilters = [.. ActiveFilters] };
        FilterPreview = chain.BuildVideoFilterString();
    }

    [RelayCommand]
    private void BrowseOutput()
    {
        var dialog = new SaveFileDialog { Title = "Save Filtered Video", Filter = "All Files|*.*" };
        if (dialog.ShowDialog() == true) OutputPath = dialog.FileName;
    }

    [RelayCommand]
    private async Task ApplyFiltersAsync()
    {
        if (MediaInfo == null || ActiveFilters.Count == 0) return;

        IsProcessing = true;
        Progress = 0;

        void OnProgress(object? s, FFmpegProgressEventArgs e)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                Progress = e.Percentage ?? 0;
                ProgressText = $"{e.Percentage:F1}%";
            });
        }

        try
        {
            if (string.IsNullOrEmpty(OutputPath))
            {
                var dir = Path.GetDirectoryName(MediaInfo.FilePath) ?? "";
                var name = Path.GetFileNameWithoutExtension(MediaInfo.FileName);
                var ext = Path.GetExtension(MediaInfo.FileName);
                OutputPath = Path.Combine(dir, $"{name}_filtered{ext}");
            }

            var chain = new FilterChain { VideoFilters = [.. ActiveFilters] };
            var filterStr = chain.BuildVideoFilterString();

            var builder = new CommandBuilder().HideBanner().Overwrite()
                .Input(MediaInfo.FilePath)
                .VideoFilter(filterStr)
                .VideoCodec("libx264").Crf(18).Preset("fast")
                .AudioCodec("copy")
                .OutputFile(OutputPath);

            _engine.ProgressChanged += OnProgress;

            var result = await _engine.ExecuteAsync(builder.Build(), MediaInfo.Duration);
            ProgressText = result.Success ? "Complete!" : "Error occurred";
            if (result.Success) Progress = 100;
        }
        finally
        {
            _engine.ProgressChanged -= OnProgress;
            IsProcessing = false;
        }
    }

    [RelayCommand]
    private void CancelProcessing() { _engine.Cancel(); IsProcessing = false; }

    // Helper: called from MainViewModel when media is loaded
    public void LoadMediaInfo(MediaInfo info)
    {
        MediaInfo = info;
        var dir = Path.GetDirectoryName(info.FilePath) ?? "";
        var name = Path.GetFileNameWithoutExtension(info.FileName);
        var ext = Path.GetExtension(info.FileName);
        OutputPath = Path.Combine(dir, $"{name}_filtered{ext}");
    }
}
