# FFmpeg Studio

FFmpeg Studio is a Windows desktop GUI for common FFmpeg workflows, built with WPF on .NET 8.

## Features

- Convert media files with encoding presets
- Trim/cut, merge, batch processing, and timeline tools
- Audio and subtitle workflows
- Video filters and analysis views
- Streaming and settings pages

## Requirements

- Windows 10/11
- .NET 8 SDK (for local build)

## Build

```powershell
dotnet build FFmpegStudio.sln -c Release
```

## Run (development)

```powershell
dotnet run --project src/FFmpegStudio/FFmpegStudio.csproj
```

## Publish a portable executable

```powershell
dotnet publish src/FFmpegStudio/FFmpegStudio.csproj -c Release -r win-x64
```

The project is configured for a self-contained single-file publish.

## FFmpeg binaries

`ffmpeg.exe` and `ffprobe.exe` are embedded from `src/FFmpegStudio/Assets/`.

If you need to refresh them, use:

- `download-ffmpeg.bat`
- `dl-ffmpeg.ps1`

## Releases

Portable builds are distributed through GitHub Releases.
