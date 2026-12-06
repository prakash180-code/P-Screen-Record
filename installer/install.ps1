#!/usr/bin/env pwsh
# P-Screen Record Installer
# Installs P-Screen Record to Program Files and creates shortcuts

param(
    [string]$InstallDir = "E:\P-Screen Record",
    [string]$ShortcutName = "P-Screen Record"
)

# Validate E: drive
$drive = [System.IO.Path]::GetPathRoot($InstallDir)
if ($drive -notmatch '^[Ee]:\\$') {
    Write-Error "Installation must be on the E: drive. Selected: $InstallDir"
    exit 1
}
if (-Not (Test-Path "E:\")) {
    Write-Error "E: drive is not available."
    exit 1
}

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  P-Screen Record Installer" -ForegroundColor Cyan
Write-Host "  Screen & Audio Recorder for Windows" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# Determine source directory (where this script lives)
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$PublishDir = Join-Path $ScriptDir "..\publish\win-x64"
if (Test-Path $PublishDir) {
    $PublishDir = (Resolve-Path $PublishDir).Path
}

if (-Not (Test-Path $PublishDir)) {
    Write-Error "Publish directory not found: $PublishDir"
    Write-Host "Please build and publish the application first." -ForegroundColor Red
    exit 1
}

# Create folder structure
$folders = @("Application","Dependencies\FFmpeg","Cache\VideoCache","Cache\AudioCache","Cache\ProcessingCache","Temp\Temporary Recording Files","Recordings","Logs","Settings","Thumbnails","Backups")
foreach ($f in $folders) {
    $p = Join-Path $InstallDir $f
    if (-Not (Test-Path $p)) { New-Item -ItemType Directory -Path $p -Force | Out-Null }
}

# Copy files into Application
$AppDir = Join-Path $InstallDir "Application"
Write-Host "Copying files..." -ForegroundColor Yellow
Get-ChildItem $PublishDir -Recurse | ForEach-Object {
    $RelativePath = $_.FullName.Substring($PublishDir.Length)
    $DestPath = Join-Path $AppDir $RelativePath
    if ($_.PSIsContainer) {
        if (-Not (Test-Path $DestPath)) { New-Item -ItemType Directory -Path $DestPath | Out-Null }
    } else {
        Copy-Item $_.FullName -Destination $DestPath -Force
    }
}
# Copy ffmpeg to Dependencies\FFmpeg if present in publish
$ffmpegSrc = Join-Path $PublishDir "ffmpeg.exe"
if (Test-Path $ffmpegSrc) {
    Copy-Item $ffmpegSrc -Destination (Join-Path $InstallDir "Dependencies\FFmpeg\ffmpeg.exe") -Force
}
Write-Host "Files copied." -ForegroundColor Green

# Create desktop shortcut
$Desktop = [Environment]::GetFolderPath("Desktop")
$ShortcutPath = Join-Path $Desktop "$ShortcutName.lnk"
$WshShell = New-Object -ComObject WScript.Shell
$Shortcut = $WshShell.CreateShortcut($ShortcutPath)
$Shortcut.TargetPath = Join-Path $InstallDir "Application\PScreenRecord.App.exe"
$Shortcut.WorkingDirectory = $InstallDir
$Shortcut.Description = "P-Screen Record - Screen & Audio Recorder"
$Shortcut.Save()
Write-Host "Desktop shortcut created." -ForegroundColor Green

# Create Start Menu shortcut
$StartMenu = [Environment]::GetFolderPath("StartMenu")
$ProgramsDir = Join-Path $StartMenu "Programs\P-Screen Record"
if (-Not (Test-Path $ProgramsDir)) { New-Item -ItemType Directory -Path $ProgramsDir -Force | Out-Null }
$StartShortcut = Join-Path $ProgramsDir "$ShortcutName.lnk"
$SShortcut = $WshShell.CreateShortcut($StartShortcut)
$SShortcut.TargetPath = Join-Path $InstallDir "Application\PScreenRecord.App.exe"
$SShortcut.WorkingDirectory = $InstallDir
$SShortcut.Description = "P-Screen Record - Screen & Audio Recorder"
$SShortcut.Save()
Write-Host "Start Menu shortcut created." -ForegroundColor Green

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Installation Complete!" -ForegroundColor Green
Write-Host "  Installed to: $InstallDir" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
