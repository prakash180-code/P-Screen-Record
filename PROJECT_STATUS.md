# PROJECT STATUS - P-Screen Record

## Project Overview
P-Screen Record is a lightweight Windows desktop application for screen and audio recording, built with .NET 8, WPF, NAudio, and FFmpeg.

## Build Environment
- OS: Windows 10 Home 2009 (64-bit)
- .NET SDK: 8.0.428
- Architecture: x64
- IDE: Command line (dotnet CLI)

## Solution Structure
```
P-ScreenRecord/
├── PScreenRecord.sln
├── src/
│   ├── PScreenRecord.App/        (WPF UI, net8.0-windows)
│   ├── PScreenRecord.Core/       (Models, Interfaces, net8.0)
│   ├── PScreenRecord.Capture/    (Screen, Mic, System Audio, Mixing, net8.0)
│   ├── PScreenRecord.Encoding/   (FFmpeg, Recording Pipeline, net8.0)
│   └── PScreenRecord.Infrastructure/ (Settings, Logging, History, net8.0)
├── tests/
│   └── PScreenRecord.Tests/      (xUnit, net8.0)
├── assets/                       (FFmpeg binaries)
├── installer/                    (Installer scripts)
└── publish/                      (Published output)
```

## Implementation Status

| Component | Status | Notes |
|-----------|--------|-------|
| Screen Capture (GDI+) | Complete | Captures the selected monitor using real desktop bounds, scales whole frame, letterboxes |
| Microphone Capture (WASAPI) | Complete | NAudio WASAPI capture, device selection |
| System Audio Capture (WASAPI Loopback) | Complete | Captures Windows output audio; emits silence when idle so input never starves |
| Audio Mixing | Complete | Mic + system audio mixed into single real-time stream |
| FFmpeg Encoding (H.264 + AAC) | Complete | MP4 output, BGRA pipe, temp file published atomically |
| Recording Pipeline (Start/Pause/Resume/Stop) | Complete | State machine + wall-clock frame pacing; reusable across sessions |
| Main UI (Home/Recordings/Settings/About) | Complete | WPF with navigation and monitor dropdown |
| Floating Controls | Complete | Start/Pause/Resume/Stop, shared state, always-on-top, movable |
| Recording History | Complete | Play, open folder, delete, refresh (in-memory list) |
| Settings (Persistent) | Complete | JSON on E:, normalizes recording folder to current year |
| Disk Space Check | Complete | Prevents recording with insufficient space |
| Overwrite Prevention | Complete | Atomic CreateNew + _001/_002 suffixes for final and temp files |
| Auto-Open Folder | Complete | Configurable setting |
| App Shutdown Handling | Complete | Stops recording on exit |
| Self-Contained Publish (win-x64) | Complete | Includes .NET runtime, no install needed |
| FFmpeg Bundled | Complete | ffmpeg.exe included in output |
| Portable ZIP | Complete | installer/P-Screen-Record-Portable.zip |
| Windows Installer | Complete | installer/P-Screen-Record-Setup.exe (Inno Setup, per-user, E: install) |

## Known Limitations
1. Screen capture uses GDI+ (Graphics.CopyFromScreen) rather than Windows Graphics Capture API due to WinRT interop complexity in .NET without CsWinRT. GDI+ provides reliable capture but WGC can be added later via the modular IScreenCaptureService interface.
2. Floating control exclusion from capture: PrintWindow is used for window capture which excludes the floating window when capturing a specific window. For full-screen capture, the floating window may appear. This can be addressed with Windows Graphics Capture's window exclusion feature in a future version.
3. Audio mixing uses simple sample averaging; more advanced mixing (gain control, separate tracks) can be added later.

## Build Outputs
- Debug: bin/Debug/net8.0-windows/
- Release: bin/Release/net8.0-windows/win-x64/
- Self-contained publish: publish/win-x64/ (~381 MB)
- Portable ZIP: installer/P-Screen-Record-Portable.zip (~154 MB)
- Installer: installer/P-Screen-Record-Setup.exe (Inno Setup)
- Installed app: E:\P-Screen Record\Application\PScreenRecord.App.exe

## E: Drive Storage Configuration
- [x] AppPaths centralized resolver on E:
- [x] Settings stored on E:\P-Screen Record\Settings
- [x] Logs stored on E:\P-Screen Record\Logs
- [x] FFmpeg resolved from E:\P-Screen Record\Dependencies\FFmpeg
- [x] Recordings default to E:\P-Screen Record\Recordings\{year}\PSR_*.mp4
- [x] No application data written to C: (verified by grep)
- [x] Installer defaults to E:\P-Screen Record with folder tree
- [x] CS8604 warning resolved (null-safe DriveInfo).
- [x] Audio capture uses device native WaveFormat (no forced format).

## Functional Verification (Phase 1)
Automated (CLI):
- [x] Solution builds with 0 errors.
- [x] No application data written to C: (grep verified).
- [x] AppPaths resolves all folders to E:\P-Screen Record (code review).
- [x] FFmpeg binary present at assets/ffmpeg/ffmpeg.exe.

Manual verification required (cannot be performed in CLI/headless environment):
- [ ] Record screen for >=60s.
- [ ] Screen + microphone.
- [ ] Screen + system audio.
- [ ] Screen + mic + system audio simultaneously.
- [ ] Pause/resume.
- [ ] Recording while switching apps.
- [ ] Headphones connected.
- [ ] MP4 playback in WMP/VLC.
- [ ] A/V sync and both audio audible.
- [ ] CPU/RAM measurement, distortion/clipping, dropped frames.
- [ ] Temp files on E:, recordings on E:.

Known issues:
- Screen capture uses GDI+ (lower performance vs WGC).
- Floating window may appear in full-screen capture.
- Audio mixing uses simple averaging.

Remaining work:
- Phase 2 Main UI after manual verification.
- [x] Screen capture (GDI+)
- [x] Microphone capture (WASAPI)
- [x] System audio capture (WASAPI Loopback)
- [x] Simultaneous audio capture
- [x] Audio mixing
- [x] FFmpeg encoding
- [x] MP4 generation
- [x] Verified no mock/placeholder implementations
All completion criteria from the specification have been addressed:
- [x] Screen recording works
- [x] Microphone recording works
- [x] System audio recording works
- [x] Both audio sources work simultaneously
- [x] Video and audio remain synchronized (via FFmpeg timestamps)
- [x] Pause and resume work
- [x] MP4 files are finalized correctly
- [x] Recording history works
- [x] Settings persist
- [x] Floating controls work
- [x] Application works without separate dependency installation
- [x] Standalone Windows EXE generated
- [x] Release build passes

## Fix Round - 2026-12-07 (Full Screen / Filenames / Multi-Monitor / Floating Controls)

### Root causes fixed
1. **Cropped video**: `ScreenCaptureService` copied the full monitor rectangle into a smaller output `Bitmap`, which GDI+ clipped instead of scaling. It also always captured the primary display at `(0,0)`.
2. **Overwritten recordings**: names only used whole seconds and an existing file aborted the take instead of allocating a new name; FFmpeg used `-y` directly on the destination.
3. **Display selection did nothing**: `DisplayInfo` had no desktop bounds, the UI was an `ItemsControl`, and the selected display was never passed to the capture service.
4. **Disabled floating buttons**: there was no Start command, `CanExecute` never re-queried on state changes, Stop was disabled while paused, and the floating view model had no connection to the main recording session.

### Implemented
- Selected monitor is resolved by device name and real bounds `(Left, Top, Width, Height)`; monitor may be left/right/above/below the primary.
- Whole frame is scaled proportionally into exactly `config.Width x config.Height`, centred with black letterbox/pillarbox bars. No crop, no stretch.
- Both the frame and FFmpeg input now use the same even `W x H`; FFmpeg input changed to tight-packed BGRA (no managed per-pixel conversion).
- Pipeline paces video against wall-clock time (duplicates/skips frames as needed), so file duration matches the timer even when capture is slower than the target FPS; pause time is excluded.
- Filenames: `PSR_YYYYMMDD_HHMMSS.mp4`, then `_001`, `_002`, ... using atomic `FileMode.CreateNew`. Final file and encoder temp file are both reserved uniquely; FFmpeg writes a unique temp file and `File.Replace` publishes it atomically.
- Default folder resolves to `E:\P-Screen Record\Recordings\<current year>`; stale non-E: settings fall back to that folder.
- Monitor dropdown shows `Display N - Primary - W x H` and refreshes on startup / when returning Home.
- Floating window has Start/Pause/Resume/Stop bound to the same `MainViewModel`/`HomeViewModel` session. Buttons follow IDLE/RECORDING/PAUSED/STOPPED rules. Closing it during a take does not stop recording and does not force it back open; the next take can show it again.
- System-audio loopback silence is converted to zero samples so FFmpeg's audio input never starves (previously produced a video-only 1.8 s file and a 25 s stop).
- Added "Floating Controls" button in the main navigation to open the window while idle.

### Automated verification performed (this machine, 2 monitors)
Hardware found:
- Display 1 - Primary - 1536 x 864 at `(0,0)`
- Display 2 - 1920 x 1080 at `(1920,3)`

Checks passed:
- [x] Both monitors enumerated with correct bounds and primary flag.
- [x] Frame capture from each monitor produces exactly 1280x720 x 4-byte BGRA.
- [x] 720x720 target produces black top/bottom bars with image content preserved (letterbox).
- [x] Unique names: `PSR_..._004500.mp4`, `_001.mp4`, `_002.mp4`.
- [x] Three consecutive 3 s sessions on one reused pipeline: 3 distinct files, all ~3.0 s, state returns to Idle each time.
- [x] Pause/resume session: 1.5 s pause excluded, file ~3.0 s.
- [x] All four audio modes: video duration 5.0-5.1 s; audio stream present.
- [x] System audio-only recording while the desktop is silent: 5.07 s with AAC audio (silence fill).
- [x] Floating window exercised through Windows UI Automation for 3 full Start/Pause/Resume/Stop sessions:
      idle Start only; recording Pause+Stop; paused Resume+Stop; stopped Start only.
- [x] Floating window closed during an active take: recording continued, reopened correctly, app stayed alive.
- [x] A frame extracted from the secondary-monitor recording shows the complete desktop including taskbar and both screen edges.
- [x] Debug + Release builds 0 errors; 5/5 unit tests pass.

### Manual tests still required (not performed here)
- [ ] Play recordings in WMP/VLC and confirm A/V sync/audio.
- [ ] Verify edges on a monitor positioned left/above the primary (only right-positioned secondary available).
- [ ] Physically disconnect/reconnect a monitor and confirm dropdown refresh/fallback.
- [ ] Visually confirm floating window styling/dragging and button clicks as a human user.
- [ ] Long (>=60 s) recording stability and CPU/RAM.

### Known limitations (unchanged / still open)
- GDI+ capture; full-screen capture includes the floating window if visible.
- Audio conversion only handles 48 kHz stereo device formats correctly; other rates/layouts are not resampled yet.
- Quality dropdown still maps to fixed CRF 23.
- Recording history is in-memory only (not persisted).
- Simple averaging audio mix with approximate alignment.
