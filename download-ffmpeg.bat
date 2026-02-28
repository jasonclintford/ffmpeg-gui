@echo off
REM Download FFmpeg binaries for embedding into FFmpeg Studio
REM This script downloads ffmpeg and ffprobe from BtbN's GitHub releases

setlocal enabledelayedexpansion

set "ASSETS_DIR=%~dp0src\FFmpegStudio\Assets"
set "TEMP_DIR=%TEMP%\ffmpeg-download"
set "FFMPEG_URL=https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip"

echo ============================================
echo   FFmpeg Studio - Binary Downloader
echo ============================================
echo.

if exist "%ASSETS_DIR%\ffmpeg.exe" (
    if exist "%ASSETS_DIR%\ffprobe.exe" (
        echo FFmpeg binaries already exist in Assets folder.
        echo Delete them manually if you want to re-download.
        goto :done
    )
)

echo Downloading FFmpeg from BtbN GitHub releases...
echo URL: %FFMPEG_URL%
echo.

if not exist "%TEMP_DIR%" mkdir "%TEMP_DIR%"

echo Downloading...
powershell -Command "& { [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; Invoke-WebRequest -Uri '%FFMPEG_URL%' -OutFile '%TEMP_DIR%\ffmpeg.zip' -UseBasicParsing }"

if %ERRORLEVEL% NEQ 0 (
    echo ERROR: Failed to download FFmpeg. Check your internet connection.
    goto :error
)

echo Extracting...
powershell -Command "& { Expand-Archive -Path '%TEMP_DIR%\ffmpeg.zip' -DestinationPath '%TEMP_DIR%\extracted' -Force }"

if %ERRORLEVEL% NEQ 0 (
    echo ERROR: Failed to extract FFmpeg archive.
    goto :error
)

echo Copying binaries to Assets folder...
if not exist "%ASSETS_DIR%" mkdir "%ASSETS_DIR%"

REM Find the bin directory inside the extracted folder
for /d %%D in ("%TEMP_DIR%\extracted\ffmpeg-*") do (
    copy /Y "%%D\bin\ffmpeg.exe" "%ASSETS_DIR%\ffmpeg.exe"
    copy /Y "%%D\bin\ffprobe.exe" "%ASSETS_DIR%\ffprobe.exe"
)

if not exist "%ASSETS_DIR%\ffmpeg.exe" (
    echo ERROR: ffmpeg.exe not found in extracted archive.
    goto :error
)

if not exist "%ASSETS_DIR%\ffprobe.exe" (
    echo ERROR: ffprobe.exe not found in extracted archive.
    goto :error
)

echo Cleaning up temporary files...
rd /s /q "%TEMP_DIR%"

echo.
echo ============================================
echo   FFmpeg binaries downloaded successfully!
echo   Location: %ASSETS_DIR%
echo ============================================

:done
echo.
echo You can now build FFmpeg Studio:
echo   dotnet publish src/FFmpegStudio/FFmpegStudio.csproj -c Release
echo.
goto :eof

:error
echo.
echo Download failed. You can manually download FFmpeg from:
echo   https://github.com/BtbN/FFmpeg-Builds/releases
echo.
echo Place ffmpeg.exe and ffprobe.exe in:
echo   %ASSETS_DIR%
echo.
exit /b 1
