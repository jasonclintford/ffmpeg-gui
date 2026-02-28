using System.Windows;
using FFmpegStudio.Core;

namespace FFmpegStudio;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Extract/locate FFmpeg binaries before any UI is created,
        // so ViewModels can safely access BinaryExtractor paths.
        try
        {
            BinaryExtractor.EnsureExtracted();
        }
        catch
        {
            // Allow startup to continue; MainViewModel.InitializeAsync
            // will report the error in the status bar.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Kill any ffmpeg/ffprobe processes we spawned so they don't
        // hold file locks that block the next launch.
        BinaryExtractor.KillManagedProcesses();
        base.OnExit(e);
    }
}
