using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using FFmpegStudio.Services;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly FFprobeEngine _ffprobe = new();
    private readonly PresetService _presetService = new();
    private readonly ThumbnailService _thumbnailService = new();
    private readonly HardwareDetector _hwDetector = new();

    [ObservableProperty] private string _currentPage = "Dashboard";
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private bool _isProcessing;
    [ObservableProperty] private double _globalProgress;
    [ObservableProperty] private MediaInfo? _currentMediaInfo;
    [ObservableProperty] private string _windowTitle = "FFmpeg Studio";
    [ObservableProperty] private bool _isInitialized;
    [ObservableProperty] private string _initializationStatus = "Initializing...";

    // Sub-ViewModels
    public MediaInfoViewModel MediaInfoVM { get; }
    public ConvertViewModel ConvertVM { get; }
    public CutTrimViewModel CutTrimVM { get; }
    public MergeViewModel MergeVM { get; }
    public VideoFiltersViewModel VideoFiltersVM { get; }
    public AudioViewModel AudioVM { get; }
    public ImageViewModel ImageVM { get; }
    public SubtitlesViewModel SubtitlesVM { get; }
    public StreamingViewModel StreamingVM { get; }
    public BatchViewModel BatchVM { get; }
    public TimelineViewModel TimelineVM { get; }
    public SettingsViewModel SettingsVM { get; }

    // Recent files
    public ObservableCollection<string> RecentFiles { get; } = [];

    public MainViewModel()
    {
        MediaInfoVM = new MediaInfoViewModel(_ffprobe);
        ConvertVM = new ConvertViewModel(_presetService, _hwDetector);
        CutTrimVM = new CutTrimViewModel(_thumbnailService);
        MergeVM = new MergeViewModel();
        VideoFiltersVM = new VideoFiltersViewModel();
        AudioVM = new AudioViewModel();
        ImageVM = new ImageViewModel();
        SubtitlesVM = new SubtitlesViewModel();
        StreamingVM = new StreamingViewModel();
        BatchVM = new BatchViewModel(_presetService);
        TimelineVM = new TimelineViewModel(_thumbnailService);
        SettingsVM = new SettingsViewModel(_hwDetector);
    }

    public async Task InitializeAsync()
    {
        try
        {
            InitializationStatus = "Extracting FFmpeg binaries...";
            await BinaryExtractor.EnsureExtractedAsync();

            InitializationStatus = "Detecting hardware capabilities...";
            await _hwDetector.GetAcceleratorsAsync();

            InitializationStatus = "Ready";
            IsInitialized = true;
            StatusMessage = "FFmpeg Studio ready";
        }
        catch (Exception ex)
        {
            InitializationStatus = $"Error: {ex.Message}";
            StatusMessage = $"Initialization failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void NavigateTo(string page)
    {
        CurrentPage = page;
    }

    [RelayCommand]
    private async Task OpenFileAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open Media File",
            Filter = "All Media Files|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.m4v;*.mpg;*.mpeg;*.ts;*.m2ts;*.3gp;*.ogv;*.mp3;*.aac;*.flac;*.wav;*.ogg;*.m4a;*.wma;*.opus;*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tiff;*.webp;*.avif|Video Files|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.m4v;*.mpg;*.mpeg;*.ts;*.m2ts;*.3gp;*.ogv|Audio Files|*.mp3;*.aac;*.flac;*.wav;*.ogg;*.m4a;*.wma;*.opus|Image Files|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tiff;*.webp;*.avif|All Files|*.*",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            await LoadFileAsync(dialog.FileName);
        }
    }

    public async Task LoadFileAsync(string filePath)
    {
        if (!File.Exists(filePath)) return;

        StatusMessage = $"Analyzing {Path.GetFileName(filePath)}...";
        IsProcessing = true;

        try
        {
            var info = await _ffprobe.GetMediaInfoAsync(filePath);
            if (info != null)
            {
                CurrentMediaInfo = info;
                WindowTitle = $"FFmpeg Studio - {info.FileName}";

                // Update sub-ViewModels
                MediaInfoVM.LoadMediaInfo(info);
                ConvertVM.LoadMediaInfo(info);
                CutTrimVM.LoadMediaInfo(info);
                VideoFiltersVM.LoadMediaInfo(info);
                AudioVM.LoadMediaInfo(info);
                ImageVM.LoadMediaInfo(info);
                SubtitlesVM.LoadMediaInfo(info);
                StreamingVM.LoadMediaInfo(info);

                // Add to recent files
                if (!RecentFiles.Contains(filePath))
                {
                    RecentFiles.Insert(0, filePath);
                    if (RecentFiles.Count > 10) RecentFiles.RemoveAt(10);
                }

                StatusMessage = $"Loaded: {info.FileName} ({info.DurationFormatted}, {info.FileSizeFormatted})";
            }
            else
            {
                StatusMessage = "Failed to analyze file";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
        }
    }

    [RelayCommand]
    private async Task HandleDropAsync(string[] files)
    {
        if (files.Length > 0)
        {
            // If on merge page, add all files
            if (CurrentPage == "Merge")
            {
                foreach (var file in files)
                {
                    var info = await _ffprobe.GetMediaInfoAsync(file);
                    if (info != null) MergeVM.AddFile(info);
                }
            }
            else if (CurrentPage == "Batch")
            {
                foreach (var file in files) BatchVM.AddFile(file);
            }
            else
            {
                // Load the first file
                await LoadFileAsync(files[0]);
            }
        }
    }
}
