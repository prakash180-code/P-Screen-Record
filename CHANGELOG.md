# CHANGELOG - P-Screen Record

## [1.0.2] - 2026-12-12

### Recording UX
- Floating controls now open on a monitor that is **not** being recorded. With two
  displays the window goes to the other display; with more it picks the non-recorded
  display nearest the captured one. If the window is already open on the recorded
  display when a take starts, it is moved to the other display.
- Window placement uses native Win32 coordinates (`GetMonitorInfo` /
  `SetWindowPos`) so it is correct on mixed-DPI multi-monitor setups.
- Removed the automatic "open output folder after stop" behaviour and its setting.
- Added an **Open Folder** button on the Home storage card to open the configured
  recording folder on demand.

## [1.0.1] - 2026-12-07

### Audio quality and A/V sync fixes
- Rewrote audio mixing: capture now forwards raw device bytes plus the true format
  (PCM 8/16/24/32/64-bit or IEEE float, including `WAVE_FORMAT_EXTENSIBLE`).
- Added `AudioSampleConverter`: decodes device formats once, converts mono to stereo,
  and stream-resamples any rate to 48 kHz. Float bytes are no longer reinterpreted as
  integer PCM (the cause of the loud static).
- Mixer is now wall-clock driven (exact output sample count per elapsed time), sums
  sources with independent gains, and applies a per-sample peak limiter. Removes the
  old packet-cadence gating, drift, averaging attenuation and clipping.
- Silent loopback packets are ignored instead of padding with the whole reusable buffer.
- FFmpeg input is genuinely s16le 48 kHz stereo; AAC stays at 128 kbps.
- Audio starts only after FFmpeg is ready and the recording clock is anchored after the
  encoder starts, removing the fixed ~1.8-2.0 s audio head loss.
- Stop now freezes a single stop instant, flushes video to it, and stops the mixer while
  still Recording, so the audio tail is kept and video does not overrun audio.
- Verified with converter/mixer probes, 60 s mic/system/both recordings, a 130 s drift
  test, and a pause/resume test: zero clipped samples, zero audio packet gaps, skew
  within ~0.16 s, no drift. Spectrograms show no periodic distortion. Manual listening
  is still required.

## [1.0.0] - 2026-12-06

### Initial Release

#### Core Recording Engine
- Screen capture using GDI+ (Graphics.CopyFromScreen) with PrintWindow for application windows
- Microphone capture using NAudio WASAPI
- System audio capture using NAudio WASAPI Loopback
- Independent audio capture pipelines for microphone and system audio
- Audio mixing with sample averaging and clipping prevention
- FFmpeg integration with H.264 video and AAC audio encoding
- MP4 output with proper container finalization
- Recording pipeline with IDLE → RECORDING → PAUSED → STOPPED state machine

#### User Interface
- Clean, modern WPF interface with navigation (Home, Recordings, Settings, About)
- Recording source selection (entire screen, display, application window)
- Audio settings with microphone and system audio toggles
- Recording settings (resolution, frame rate, quality)
- Storage settings with custom output folder
- Start / Pause / Resume / Stop controls
- Recording duration timer and status display
- Red recording indicator

#### Floating Controls
- Always-on-top floating window
- Recording indicator, timer, pause/resume, stop buttons
- Movable, does not appear in taskbar

#### Recording Management
- Recording history with filename, date, duration, size, location
- Play recording, open containing folder, delete, refresh
- Delete confirmation

#### Settings
- Persistent JSON settings (default location, resolution, frame rate, quality, audio devices, etc.)
- Auto-open folder after stop
- Start minimized option
- Floating control always-on-top

#### Reliability
- Disk space check before recording
- Overwrite prevention
- Application shutdown handling (stops recording on exit)
- Error handling with user-visible messages
- Logging infrastructure

#### Packaging
- Self-contained .NET 8 x64 publish (no .NET installation required)
- FFmpeg bundled with application
- Portable ZIP distribution
- PowerShell-based installer script
