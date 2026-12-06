# CHANGELOG - P-Screen Record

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
