# WMF Sniffer

A modern C# WPF application that monitors Windows Media Foundation (WMF) events and displays currently playing media information with per-session controls.

## Features

- **Real-time Media Monitoring**: Automatically detects and displays information from all active media sessions
- **Per-Session Windows**: Each active media session gets its own compact, semi-transparent window with controls
- **Media Controls**: Play/pause, stop, skip next/previous for each session
- **Seekbar**: Visual progress indicator with position and duration display
- **Event Log**: Comprehensive log of all media events across all sessions
- **Manual Event Triggering**: Test and trigger WMF events manually
- **Dark Mode UI**: Modern Material Design interface with dark theme

## Requirements

- Windows 10 version 19041 or later
- .NET 8.0 Runtime

## Usage

Run the application:

```bash
wmf-sniffer.exe
```

### Command Line Options

- `--no-log`: Don't show the Event Log window on startup
- `--no-custom`: Don't show the Manual Event Dialog window on startup

Example:
```bash
wmf-sniffer.exe --no-log --no-custom
```

## How It Works

The application uses Windows Media Foundation APIs to:
- Monitor all active media sessions across the system
- Display real-time information (title, artist, album, position, etc.)
- Control playback for each session independently
- Log all media events (track changes, play/pause, etc.)

## Building

```bash
dotnet build -c Release
```

The executable will be in `bin/Release/net8.0-windows10.0.19041.0/wmf-sniffer.exe`

## License

MIT
