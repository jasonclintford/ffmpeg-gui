using System.Diagnostics;
using System.IO;

namespace FFmpegStudio.Core;

/// <summary>
/// Wraps ffmpeg.exe process execution with progress reporting, cancellation, and output capture.
/// </summary>
public class FFmpegEngine
{
    public event EventHandler<FFmpegProgressEventArgs>? ProgressChanged;
    public event EventHandler<string>? OutputReceived;
    public event EventHandler<string>? ErrorReceived;
    public event EventHandler<int>? ProcessCompleted;

    private Process? _currentProcess;
    private CancellationTokenSource? _cts;

    public bool IsRunning => _currentProcess != null && !_currentProcess.HasExited;

    /// <summary>
    /// Execute an ffmpeg command with progress reporting.
    /// </summary>
    public async Task<FFmpegResult> ExecuteAsync(string arguments, TimeSpan? totalDuration = null, CancellationToken cancellationToken = default)
    {
        var ffmpegPath = BinaryExtractor.FFmpegPath;
        var result = new FFmpegResult();
        var errorOutput = new List<string>();
        var progressParser = new ProgressParser(totalDuration);

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        };

        _currentProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };

        var tcs = new TaskCompletionSource<int>();

        _currentProcess.Exited += (s, e) =>
        {
            try { tcs.TrySetResult(_currentProcess.ExitCode); }
            catch { tcs.TrySetResult(-1); }
        };

        _currentProcess.ErrorDataReceived += (s, e) =>
        {
            if (e.Data == null) return;
            errorOutput.Add(e.Data);
            ErrorReceived?.Invoke(this, e.Data);

            // Parse progress from stderr (ffmpeg outputs progress to stderr)
            var progress = progressParser.Parse(e.Data);
            if (progress != null)
            {
                ProgressChanged?.Invoke(this, progress);
            }
        };

        _currentProcess.OutputDataReceived += (s, e) =>
        {
            if (e.Data != null)
                OutputReceived?.Invoke(this, e.Data);
        };

        try
        {
            _currentProcess.Start();
            _currentProcess.BeginErrorReadLine();
            _currentProcess.BeginOutputReadLine();

            // Register cancellation
            _cts.Token.Register(() =>
            {
                try
                {
                    if (_currentProcess != null && !_currentProcess.HasExited)
                    {
                        // Send 'q' to ffmpeg for graceful stop
                        _currentProcess.StandardInput.Write("q");
                        _currentProcess.StandardInput.Flush();

                        // Give it a moment to finish gracefully
                        if (!_currentProcess.WaitForExit(3000))
                        {
                            _currentProcess.Kill(true);
                        }
                    }
                }
                catch { /* Process already exited */ }
            });

            var exitCode = await tcs.Task;

            result.ExitCode = exitCode;
            result.Success = exitCode == 0;
            result.ErrorOutput = string.Join(Environment.NewLine, errorOutput);
            ProcessCompleted?.Invoke(this, exitCode);
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorOutput = ex.Message;
            result.ExitCode = -1;
        }
        finally
        {
            _currentProcess?.Dispose();
            _currentProcess = null;
            _cts?.Dispose();
            _cts = null;
        }

        return result;
    }

    /// <summary>
    /// Execute a simple ffmpeg command and return the output.
    /// </summary>
    public async Task<string> ExecuteSimpleAsync(string arguments, CancellationToken cancellationToken = default)
    {
        var ffmpegPath = BinaryExtractor.FFmpegPath;

        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(psi);
        if (process == null) return string.Empty;

        // Read stdout and stderr concurrently to avoid deadlock
        // when one pipe buffer fills while the other is being waited on.
        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(outputTask, errorTask);
        await process.WaitForExitAsync(cancellationToken);

        var output = outputTask.Result;
        var error = errorTask.Result;
        return string.IsNullOrEmpty(output) ? error : output;
    }

    /// <summary>
    /// Cancel the current running operation
    /// </summary>
    public void Cancel()
    {
        _cts?.Cancel();
    }

    /// <summary>
    /// Generate a thumbnail at the specified timestamp
    /// </summary>
    public async Task<bool> GenerateThumbnailAsync(string inputFile, string outputFile, TimeSpan timestamp, int width = 320, int height = -1)
    {
        var args = $"-ss {timestamp:hh\\:mm\\:ss\\.fff} -i \"{inputFile}\" -vframes 1 -vf scale={width}:{height} -y \"{outputFile}\"";
        var result = await ExecuteAsync(args);
        return result.Success;
    }
}

public class FFmpegResult
{
    public bool Success { get; set; }
    public int ExitCode { get; set; }
    public string ErrorOutput { get; set; } = string.Empty;
}

public class FFmpegProgressEventArgs : EventArgs
{
    public TimeSpan CurrentTime { get; set; }
    public TimeSpan? TotalDuration { get; set; }
    public double? Percentage { get; set; }
    public double? Speed { get; set; }
    public long? Size { get; set; }
    public double? Bitrate { get; set; }
    public int? Frame { get; set; }
    public double? Fps { get; set; }
}
