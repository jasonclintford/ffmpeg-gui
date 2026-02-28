using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FFmpegStudio.Core;
using FFmpegStudio.Models;
using FFmpegStudio.Services;
using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;

namespace FFmpegStudio.ViewModels;

/// <summary>
/// Observable wrapper around JobItem for UI binding.
/// </summary>
public partial class BatchJobViewModel : ObservableObject
{
    [ObservableProperty] private string _id = Guid.NewGuid().ToString();
    [ObservableProperty] private string _inputFile = "";
    [ObservableProperty] private string _outputFile = "";
    [ObservableProperty] private string _fileName = "";
    [ObservableProperty] private string _status = "Queued";
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _fileSizeFormatted = "";

    public static BatchJobViewModel FromFile(string filePath)
    {
        var info = new FileInfo(filePath);
        return new BatchJobViewModel
        {
            InputFile = filePath,
            FileName = Path.GetFileName(filePath),
            FileSizeFormatted = FileSizeEstimator.FormatFileSize(info.Exists ? info.Length : 0)
        };
    }
}

public partial class BatchViewModel : ObservableObject
{
    private readonly PresetService _presetService;
    private readonly FFmpegEngine _engine = new();
    private CancellationTokenSource? _batchCts;

    // Job queue
    public ObservableCollection<BatchJobViewModel> Jobs { get; } = [];
    [ObservableProperty] private BatchJobViewModel? _selectedJob;

    // Preset selection
    public ObservableCollection<EncodingPreset> AvailablePresets { get; } = [];
    [ObservableProperty] private EncodingPreset? _selectedPreset;
    public ObservableCollection<string> PresetCategories { get; } = [];
    [ObservableProperty] private string _selectedCategory = "All";

    // Output settings
    [ObservableProperty] private string _outputDirectory = "";
    [ObservableProperty] private string _outputSuffix = "_converted";
    [ObservableProperty] private bool _preserveSubfolders;
    [ObservableProperty] private bool _overwriteExisting = true;

    // Custom FFmpeg args (advanced mode)
    [ObservableProperty] private bool _useCustomArgs;
    [ObservableProperty] private string _customArgs = "";

    // Processing state
    [ObservableProperty] private bool _isProcessing;
    private int _completedCountBacking;
    public int CompletedCount
    {
        get => _completedCountBacking;
        set => SetProperty(ref _completedCountBacking, value);
    }
    private int _failedCountBacking;
    public int FailedCount
    {
        get => _failedCountBacking;
        set => SetProperty(ref _failedCountBacking, value);
    }
    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private double _overallProgress;
    [ObservableProperty] private string _statusText = "Ready";
    [ObservableProperty] private string _elapsedTime = "";
    [ObservableProperty] private string _estimatedRemaining = "";

    // Concurrency
    [ObservableProperty] private int _maxConcurrent = 1;
    public int[] ConcurrencyOptions => [1, 2, 3, 4];

    public BatchViewModel(PresetService presetService)
    {
        _presetService = presetService;
        LoadPresets();
    }

    private void LoadPresets()
    {
        var presets = _presetService.GetAllPresets();
        AvailablePresets.Clear();
        foreach (var p in presets) AvailablePresets.Add(p);

        PresetCategories.Clear();
        PresetCategories.Add("All");
        var cats = presets.Select(p => p.Category).Distinct().OrderBy(c => c);
        foreach (var c in cats) PresetCategories.Add(c);

        if (AvailablePresets.Count > 0)
            SelectedPreset = AvailablePresets[0];
    }

    partial void OnSelectedCategoryChanged(string value)
    {
        AvailablePresets.Clear();
        var presets = value == "All"
            ? _presetService.GetAllPresets()
            : _presetService.GetPresetsByCategory(value);
        foreach (var p in presets) AvailablePresets.Add(p);
        if (AvailablePresets.Count > 0) SelectedPreset = AvailablePresets[0];
    }

    /// <summary>
    /// Add a file to the batch queue. Called from MainViewModel.HandleDropAsync.
    /// </summary>
    public void AddFile(string filePath)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;
        if (Jobs.Any(j => j.InputFile == filePath)) return; // no duplicates

        var job = BatchJobViewModel.FromFile(filePath);
        UpdateJobOutput(job);
        Jobs.Add(job);
        TotalCount = Jobs.Count;
    }

    [RelayCommand]
    private void AddFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add Files to Batch",
            Filter = "Media Files|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.m4v;*.ts;*.m2ts;*.mp3;*.aac;*.flac;*.wav;*.ogg;*.m4a|All Files|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog() == true)
        {
            foreach (var file in dialog.FileNames)
                AddFile(file);
        }
    }

    [RelayCommand]
    private void AddFolder()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select Folder to Add"
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var extensions = new[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v",
                ".ts", ".m2ts", ".mp3", ".aac", ".flac", ".wav", ".ogg", ".m4a" };
            var files = Directory.GetFiles(dialog.SelectedPath, "*.*", SearchOption.AllDirectories)
                .Where(f => extensions.Contains(Path.GetExtension(f).ToLowerInvariant()));
            foreach (var file in files)
                AddFile(file);
        }
    }

    [RelayCommand]
    private void RemoveSelected()
    {
        if (SelectedJob != null && !IsProcessing)
        {
            Jobs.Remove(SelectedJob);
            TotalCount = Jobs.Count;
        }
    }

    [RelayCommand]
    private void ClearAll()
    {
        if (!IsProcessing)
        {
            Jobs.Clear();
            TotalCount = 0;
            CompletedCount = 0;
            FailedCount = 0;
            OverallProgress = 0;
        }
    }

    [RelayCommand]
    private void BrowseOutputDirectory()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select Output Directory"
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            OutputDirectory = dialog.SelectedPath;
            UpdateAllJobOutputs();
        }
    }

    partial void OnOutputSuffixChanged(string value) => UpdateAllJobOutputs();
    partial void OnSelectedPresetChanged(EncodingPreset? value) => UpdateAllJobOutputs();

    private void UpdateAllJobOutputs()
    {
        foreach (var job in Jobs)
            UpdateJobOutput(job);
    }

    private void UpdateJobOutput(BatchJobViewModel job)
    {
        var dir = !string.IsNullOrEmpty(OutputDirectory)
            ? OutputDirectory
            : Path.GetDirectoryName(job.InputFile) ?? "";

        var name = Path.GetFileNameWithoutExtension(job.FileName);
        var ext = SelectedPreset?.FileExtension ?? Path.GetExtension(job.InputFile);
        job.OutputFile = Path.Combine(dir, $"{name}{OutputSuffix}{ext}");
    }

    [RelayCommand]
    private async Task StartBatchAsync()
    {
        if (Jobs.Count == 0)
        {
            StatusText = "No files in queue";
            return;
        }

        if (SelectedPreset == null && !UseCustomArgs)
        {
            StatusText = "No preset selected";
            return;
        }

        IsProcessing = true;
        _batchCts = new CancellationTokenSource();
        CompletedCount = 0;
        FailedCount = 0;
        TotalCount = Jobs.Count;
        var startTime = DateTime.Now;

        // Reset all jobs
        foreach (var job in Jobs)
        {
            job.Status = "Queued";
            job.Progress = 0;
            job.ProgressText = "";
            job.ErrorMessage = null;
        }

        StatusText = "Processing...";

        try
        {
            // Process in batches based on concurrency
            var semaphore = new SemaphoreSlim(MaxConcurrent);
            var tasks = Jobs.Select(job => ProcessJobAsync(job, semaphore, _batchCts.Token));
            await Task.WhenAll(tasks);

            var elapsed = DateTime.Now - startTime;
            StatusText = $"Batch complete: {CompletedCount} succeeded, {FailedCount} failed ({elapsed:hh\\:mm\\:ss})";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Batch cancelled";
        }
        catch (Exception ex)
        {
            StatusText = $"Batch error: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
            _batchCts?.Dispose();
            _batchCts = null;
        }
    }

    private async Task ProcessJobAsync(BatchJobViewModel job, SemaphoreSlim semaphore, CancellationToken ct)
    {
        await semaphore.WaitAsync(ct);

        try
        {
            ct.ThrowIfCancellationRequested();

            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                job.Status = "Processing";
                job.Progress = 0;
            });

            // Ensure output directory exists
            var outDir = Path.GetDirectoryName(job.OutputFile);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            // Build command
            string arguments;
            if (UseCustomArgs)
            {
                arguments = CustomArgs
                    .Replace("{input}", $"\"{job.InputFile}\"")
                    .Replace("{output}", $"\"{job.OutputFile}\"");
            }
            else
            {
                arguments = BuildPresetCommand(job);
            }

            // Execute
            var engine = new FFmpegEngine();
            engine.ProgressChanged += (s, e) =>
            {
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    job.Progress = e.Percentage ?? 0;
                    job.ProgressText = $"{e.Percentage:F1}%";
                    UpdateOverallProgress();
                });
            };

            // Get duration for progress tracking
            TimeSpan? duration = null;
            try
            {
                var probe = new FFprobeEngine();
                var info = await probe.GetMediaInfoAsync(job.InputFile);
                duration = info?.Duration;
            }
            catch { /* ignore probe failures */ }

            var result = await engine.ExecuteAsync(arguments, duration, ct);

            if (result.Success)
            {
                Interlocked.Increment(ref _completedCountBacking);
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    job.Status = "Completed";
                    job.Progress = 100;
                    job.ProgressText = "Done";
                    OnPropertyChanged(nameof(CompletedCount));
                });
            }
            else
            {
                Interlocked.Increment(ref _failedCountBacking);
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
                {
                    job.Status = "Failed";
                    job.ErrorMessage = result.ErrorOutput.Split('\n').LastOrDefault()?.Trim() ?? "Unknown error";
                    job.ProgressText = "Failed";
                    OnPropertyChanged(nameof(FailedCount));
                });
            }
        }
        catch (OperationCanceledException)
        {
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                job.Status = "Cancelled";
                job.ProgressText = "Cancelled";
            });
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _failedCountBacking);
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                job.Status = "Failed";
                job.ErrorMessage = ex.Message;
                job.ProgressText = "Error";
                OnPropertyChanged(nameof(FailedCount));
            });
        }
        finally
        {
            semaphore.Release();
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(UpdateOverallProgress);
        }
    }

    private string BuildPresetCommand(BatchJobViewModel job)
    {
        var preset = SelectedPreset!;
        var builder = new CommandBuilder().HideBanner().Overwrite()
            .Input(job.InputFile);

        // Video
        if (!string.IsNullOrEmpty(preset.VideoCodec))
        {
            builder.VideoCodec(preset.VideoCodec);

            if (!string.IsNullOrEmpty(preset.VideoPreset))
                builder.Preset(preset.VideoPreset);
            if (!string.IsNullOrEmpty(preset.VideoProfile))
                builder.Profile(preset.VideoProfile);
            if (!string.IsNullOrEmpty(preset.VideoTune))
                builder.Tune(preset.VideoTune);

            if (!string.IsNullOrEmpty(preset.VideoBitrate))
                builder.VideoBitrate(preset.VideoBitrate);
            else if (preset.Crf > 0)
                builder.Crf(preset.Crf);

            if (!string.IsNullOrEmpty(preset.MaxRate))
                builder.MaxRate(preset.MaxRate);
            if (!string.IsNullOrEmpty(preset.BufSize))
                builder.BufSize(preset.BufSize);
            if (!string.IsNullOrEmpty(preset.PixelFormat))
                builder.PixelFormat(preset.PixelFormat);
            if (preset.FrameRate > 0)
                builder.FrameRate(preset.FrameRate);
            if (preset.KeyframeInterval > 0)
                builder.KeyframeInterval(preset.KeyframeInterval);
            if (preset.BFrames >= 0)
                builder.MaxBFrames(preset.BFrames);
            if (preset.Width > 0 && preset.Height > 0)
                builder.Scale(preset.Width, preset.Height);
        }
        else
        {
            builder.NoVideo();
        }

        // Audio
        if (!string.IsNullOrEmpty(preset.AudioCodec))
        {
            builder.AudioCodec(preset.AudioCodec);
            if (!string.IsNullOrEmpty(preset.AudioBitrate))
                builder.AudioBitrate(preset.AudioBitrate);
            if (preset.AudioSampleRate > 0)
                builder.AudioSampleRate(preset.AudioSampleRate);
            if (preset.AudioChannels > 0)
                builder.AudioChannels(preset.AudioChannels);
        }

        // Container flags
        if (preset.FastStart)
            builder.MovFlags("+faststart");

        builder.OutputFile(job.OutputFile);
        return builder.Build();
    }

    private void UpdateOverallProgress()
    {
        if (TotalCount == 0) return;
        var totalProgress = Jobs.Sum(j => j.Progress);
        OverallProgress = totalProgress / TotalCount;
    }

    [RelayCommand]
    private void CancelBatch()
    {
        _batchCts?.Cancel();
        StatusText = "Cancelling...";
        foreach (var job in Jobs.Where(j => j.Status == "Queued"))
        {
            job.Status = "Cancelled";
            job.ProgressText = "Cancelled";
        }
    }

    [RelayCommand]
    private void MoveUp()
    {
        if (SelectedJob == null) return;
        var idx = Jobs.IndexOf(SelectedJob);
        if (idx > 0) Jobs.Move(idx, idx - 1);
    }

    [RelayCommand]
    private void MoveDown()
    {
        if (SelectedJob == null) return;
        var idx = Jobs.IndexOf(SelectedJob);
        if (idx < Jobs.Count - 1) Jobs.Move(idx, idx + 1);
    }
}
