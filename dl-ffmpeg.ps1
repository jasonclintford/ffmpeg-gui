$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$assetsDir = Join-Path $PSScriptRoot "src\FFmpegStudio\Assets"
$zipPath = Join-Path $env:TEMP "ffmpeg-essentials.zip"

if ((Test-Path (Join-Path $assetsDir "ffmpeg.exe")) -and (Test-Path (Join-Path $assetsDir "ffprobe.exe"))) {
    Write-Host "FFmpeg binaries already exist in Assets."
    Get-ChildItem $assetsDir -Filter "*.exe" | ForEach-Object { Write-Host "  $($_.Name) - $([math]::Round($_.Length / 1MB, 1)) MB" }
    exit 0
}

Write-Host "Downloading FFmpeg release essentials from gyan.dev ..."
$url = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip"
$wc = New-Object System.Net.WebClient
$wc.DownloadFile($url, $zipPath)
Write-Host "Downloaded: $([math]::Round((Get-Item $zipPath).Length / 1MB, 1)) MB"

Write-Host "Extracting..."
$extractDir = Join-Path $env:TEMP "ffmpeg-extract"
if (Test-Path $extractDir) { Remove-Item -Recurse -Force $extractDir }
Expand-Archive -Path $zipPath -DestinationPath $extractDir -Force

$binDir = Get-ChildItem -Path $extractDir -Directory -Recurse -Filter "bin" | Select-Object -First 1
if (-not $binDir) { throw "Could not find bin directory in extracted archive" }

if (-not (Test-Path $assetsDir)) { New-Item -ItemType Directory -Path $assetsDir | Out-Null }
Copy-Item -Path (Join-Path $binDir.FullName "ffmpeg.exe") -Destination $assetsDir -Force
Copy-Item -Path (Join-Path $binDir.FullName "ffprobe.exe") -Destination $assetsDir -Force

Remove-Item -Path $zipPath -Force -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force $extractDir -ErrorAction SilentlyContinue

Write-Host "Done! Binaries:"
Get-ChildItem $assetsDir -Filter "*.exe" | ForEach-Object { Write-Host "  $($_.Name) - $([math]::Round($_.Length / 1MB, 1)) MB" }
