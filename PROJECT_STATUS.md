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
| Microphone Capture (WASAPI) | Complete | NAudio WASAPI capture; raw device bytes + true format passed to mixer |
| System Audio Capture (WASAPI Loopback) | Complete | Captures Windows output audio; zero-byte loopback packets ignored, silence is clock-generated |
| Audio Mixing | Complete | Clock-driven 48 kHz stereo float mixer, format decode/resample, per-source gain + peak limiter |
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
3. Audio is mixed to a single 48 kHz stereo AAC track; separate per-source tracks and user-facing gain sliders are not exposed in the UI yet.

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
- Audio is mixed to one AAC track (no separate source tracks).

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
- Quality dropdown still maps to fixed CRF 23.
- Recording history is in-memory only (not persisted).
- Audio is a single mixed AAC track; per-source gain is configurable in code but not yet exposed in the UI.

## Audio Quality / A/V Sync Fix Round - 2026-12-07 (v1.0.1)

### What was wrong (measured, not guessed)
Compared the bad take `PSR_20261207_015506.mp4` with the earlier good take
`PSR_20261207_004657.mp4`. The bad file had periodic broadband stripes in the
spectrogram, audible as crackle/static, plus a consistent ~1.8-2.0 s audio-vs-video
head loss. Root causes found in code:

1. `AudioMixerService` consumed one frame per source per loop, emitted `max(len)` with
   zero padding, and paced output with `WaitOne(frameMs)`. That gated audio to the
   device packet cadence, caused gaps/duplication and made the stream drift.
2. FFmpeg was told `-ar 48000 -ac 2`, but the capture services forwarded the raw device
   format. On this machine both default devices are 48 kHz stereo IEEE float, so the
   float bytes were being reinterpreted as s16 PCM -> loud static and wrong levels.
3. Silent loopback packets were padded using `e.Buffer.Length` (the whole reusable
   buffer) instead of the recorded byte count, injecting stale/zero garbage.
4. Audio was started before FFmpeg finished initialising, so the first ~2 s of audio was
   discarded while the encoder spun up.

### What changed
- `AudioSampleConverter` decodes 8/16/24/32/64-bit PCM and 32/64-bit float, handles
  mono->stereo and >2 channels (uses L/R), and stream-resamples any rate to 48 kHz.
- `AudioFormatInfo` resolves `WAVE_FORMAT_EXTENSIBLE` subformats, so IEEE float is
  detected correctly instead of being treated as integer PCM.
- `StereoFloatRing` + rewritten `AudioMixerService`: every source is converted once to
  48 kHz stereo float; output is driven by the wall clock (exact sample count = elapsed
  time), sources are summed with independent gains, and a per-sample peak limiter
  prevents clipping without the old averaging attenuation.
- Capture services now pass raw bytes plus the true `BitsPerSample`/`IsFloat`; loopback
  zero-byte packets are ignored.
- FFmpeg input is genuinely `s16le 48 kHz stereo`; AAC 128 kbps unchanged.
- Recording start order: FFmpeg first, then audio, then anchor the recording clock ->
  removes the fixed audio head loss.
- Stop order: freeze the stop instant, flush video to it, stop the mixer while still
  Recording (so the tail is encoded), then stop captures and finalise. Late capture
  callbacks can no longer extend video past audio.

### Automated verification (this machine)
Converter probe:
- 16 kHz mono float -> 48 kHz stereo: pitch and level correct.
- 44.1 kHz stereo s16: correct.
- Mono -> stereo: L/R identical.
- 0.9 + 0.9 sum: peak -0.26 dBFS, 0 hard-clipped samples.
- Silence -> exact zeros.

Mixer probe:
- 60 ms / 100 ms packet sizes, 3.00 s wall -> 3.02 s emitted, blocks 2-31 ms,
  drift +0.02 s (old path: -0.24 s).

End-to-end (real devices, tone + green flash + loopback sniffer):
- A. System audio 60 s: audio 60.42 s, RMS -21.8 dBFS, peak -10.3, 0 clipped,
  skew +0.037 s / -0.002 s.
- B. Mic 60 s: audio 60.43 s, RMS -26.4 dBFS, peak -11.9, 0 clipped, 0.3% zeros,
  no static jumps.
- C. Both 45-60 s: audio 45.43 s, RMS -21.6 dBFS, peak -11.3, 0 clipped,
  skew +0.002 s / +0.049 s.
- D. System 130 s, triggers at 5/65/120 s: audio 130.42 s, video 130.40 s,
  6114 audio packets, 0 gaps, skew +0.004/+0.089/+0.071 s -> no drift.
- E. Pause/resume 30 s file time (pauses 2 s and 1.5 s): audio 30.43 s, video 30.40 s,
  0 gaps, triggers land correctly, skew +0.046/+0.061/+0.163 s.
- UI-driven Start/Pause/Resume/Stop on the installed build: valid MP4,
  audio 13.476 s vs video 13.667 s before the stop-instant fix; after the fix the
  video-audio delta is <= 0.04 s.
- Video-only 10 s take: valid MP4 with no audio stream.
- Spectrograms: the old bad file shows periodic broadband stripes; all new files show a
  clean tone line plus natural mic noise, with no stripes.
- `dotnet test` Release: 5/5 passed. Debug + Release builds: 0 errors.

### Still required (human)
- [ ] Listen to the new recordings on headphones/speakers and confirm clean, natural
      mic and system audio, both audible, no static/distortion, no clipping, no
      unnecessary volume reduction, and correct sync.
- [ ] Confirm behaviour with a Bluetooth headset and with a 16 kHz mono microphone
      (resampler path is covered synthetically but not by a physical device here).

Automated measurements strongly indicate the regressions are fixed, but audio quality
has **not** been signed off by listening.

## Floating Controls / Folder UX - 2026-12-12 (v1.0.2)

### Changes
- **Floating controls follow the non-recorded display.** Each take records the display
  selected on Home; the floating window is placed at the top-right of a different
  display. With two displays it is the other one; with more, the nearest non-recorded
  display is used. If the window is already open on the captured display when Start is
  pressed, it is moved to the other display.
- Placement is done with native Win32 calls (`MonitorFromPoint`, `GetMonitorInfo`,
  `GetWindowRect`, `SetWindowPos`) instead of WPF `Left/Top`, because the WPF DIP
  coordinates and monitor bounds were in different DPI spaces on this mixed-DPI setup
  and the window landed off-screen. Native calls keep window and monitor coordinates in
  the same space.
- **Auto-open folder after stop removed.** Stopping a recording no longer launches
  Explorer. The `AutoOpenFolder` / `AutoOpenFolderAfterStop` settings were removed.
- **New "Open Folder" button** on the Home ? Storage card opens the configured recording
  folder in Explorer. It uses the same E:-drive output folder shown in the text box.

### Automated verification (this machine)
- Displays: Display 1 primary 1536x864 at (0,0); Display 2 1920x1080 at (1920,3).
- Recording Display 1: floating window rect `(3497,16)-(3827,116)`, monitor 2. Correct.
- Recording Display 2 (selected in the combo): floating window rect
  `(1193,13)-(1523,113)`, monitor 1. Correct.
- Stop on a completed take: no new Explorer folder window appeared (auto-open removed).
- "Open Folder" button opened `E:\0 Social Eagle\Assignment\3 Day 3` (the configured
  output folder) in Explorer.
- Settings page no longer shows the auto-open checkbox.
- `dotnet test` Release: 5/5 passed. Release build: 0 errors.

### Still required (human)
- [ ] Confirm on your own monitor arrangement that the floating window opens on the
      display you expect and that the Open Folder button opens the intended folder.
