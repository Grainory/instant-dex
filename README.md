# Instant Dex

Control Samsung DeX from Windows over USB. Adjust display size, DPI, bitrate, codec, and frame rate with ADB and Scrcpy.

[![Windows 10 / 11](https://img.shields.io/badge/Windows-10%20%2F%2011-blue.svg)](https://microsoft.com/windows)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

## ✨ What you can do

- Find a connected Samsung phone and check its USB debugging status.
- Start, stop, or restart a DeX session.
- Change the virtual display size, DPI, bitrate, video codec, frame rate, and window mode.
- Save custom resolutions and DPI values for later.
- Switch between Light and Dark mode; Instant Dex remembers your choice.

## 🚀 Get started

1. [Download InstantDex.exe](https://github.com/Grainory/instant-dex/releases/latest/download/InstantDex.exe). It is a self-contained Windows x64 app; you do not need to install .NET separately.
2. Connect your Samsung phone by USB. Turn on **USB debugging** and approve the prompt on your phone.
3. Open `InstantDex.exe`. If ADB or Scrcpy is missing, choose **Install tools**.
4. Select your phone, choose your display and stream settings, then click **Start DeX**.

Changing settings during a session marks the profile for restart. Click **Restart session** to apply the new values; the stream reconnects briefly.

## 🛠️ Run from source

You need Windows 10/11 and the .NET 8 SDK.

```powershell
git clone https://github.com/Grainory/instant-dex.git
cd instant-dex
dotnet run --project .\app\SamsungDex.App.csproj
```

## Optional command-line tools

The original PowerShell bridge is still included for automated setups:

```powershell
.\start-dex.bat
# Or set a custom profile:
.\dex-monitor.ps1 -Resolution 1920x1080 -Dpi 220 -Bitrate 40M
```

## Technical reference

### How the connection works

Instant Dex sends display settings to the phone through Android Debug Bridge (ADB), then starts Scrcpy with the selected video and input options. The phone creates a virtual display, and Scrcpy streams that display to a Windows window. Keyboard and mouse input use Scrcpy's HID support.

```text
Samsung phone ── USB / ADB ──> Instant Dex ──> virtual display
                                      │              │
                                      └── Scrcpy <───┘
                                             │
                                             └── video + HID input ──> Windows
```

### Windows and phone requirements

- Windows 10 or 11, 64-bit.
- A Samsung phone with USB debugging enabled. Approve this computer on the phone when prompted.
- Android Platform Tools (`adb`) and Scrcpy 3.0 or newer. Instant Dex can install them through WinGet if they are missing.
- The downloaded app is self-contained. Building from source requires the .NET 8 SDK.

### Samsung device compatibility

Instant Dex lists Samsung phones that ADB can identify. These common model patterns are recognized:

| Device family | Example model pattern |
| :--- | :--- |
| Galaxy S25 Ultra | `SM-S938*` |
| Galaxy S24 Ultra | `SM-S928*` |
| Galaxy S23 Ultra | `SM-S918*` |
| Galaxy Z Fold 6 | `SM-F956*` |
| Galaxy Z Fold 5 | `SM-F946*` |
| Other Samsung Galaxy phones | Detected from the Samsung manufacturer and model reported by ADB |

Model suffixes vary by region. Other Samsung phones may also work if their Android version supports desktop mode and virtual displays.

### Display and stream settings

The app launches Scrcpy with these settings:

| Setting | Description |
| :--- | :--- |
| Resolution | Auto uses the primary Windows display; preset and saved custom sizes create a virtual phone display. |
| DPI | Sets the virtual display's Android interface density. |
| Bitrate | Controls video quality and USB bandwidth use. |
| Codec | H.265 is more bandwidth-efficient; H.264 is available as an alternative. |
| Frame rate | Caps the stream at 60, 90, or 120 fps, or leaves it uncapped. |
| Window mode | Opens Scrcpy fullscreen or windowed. |

Scrcpy reads these settings when it starts. Restart a running session to apply changes.

### Legacy script parameters

The PowerShell bridge accepts the following options:

| Parameter | Default | Purpose |
| :--- | :--- | :--- |
| `-Resolution` | `auto` | Uses the primary display or a specified size such as `1920x1080`. |
| `-Dpi` | `0` | Sets the virtual display density. |
| `-Bitrate` | `40M` | Sets Scrcpy video bitrate; accepts `K` or `M` suffixes. |
| `-Fullscreen` | `$true` | Opens the Scrcpy session fullscreen. |
| `-FlexDisplay` | `$false` | Resizes the virtual display to match the Scrcpy window. |
| `-CustomAdbPath` | — | Specifies the path to `adb.exe`. |
| `-CustomScrcpyPath` | — | Specifies the path to `scrcpy.exe`. |

Example:

```powershell
.\dex-monitor.ps1 -Resolution 1920x1080 -Dpi 220 -Bitrate 50M -Fullscreen:$false
```

### Scrcpy keyboard shortcuts

When the Scrcpy window is focused:

| Shortcut | Action |
| :--- | :--- |
| `F11` or `Alt + F` | Toggle fullscreen. |
| `Alt + G` | Fit a windowed session to the display's pixel size. |
| `Alt + Q` | Close the Scrcpy session. |
| `Alt + P` | Turn the phone screen off or on while streaming. |
| `Alt + H` | Send the Android Home action. |
| `Alt + B` or right-click | Send the Android Back action. |
| `Alt + S` | Open the Android app switcher. |

### Troubleshooting

- **ADB reports `unauthorized`:** Unlock the phone and approve the USB debugging prompt. Select **Always allow from this computer** if you want to avoid repeating it.
- **Scrcpy or ADB is missing:** Choose **Install tools** in Instant Dex, or install `Google.PlatformTools` and `Genymobile.scrcpy` with WinGet.
- **The image looks soft in a window:** Try fullscreen or use `Alt + G` to match the Scrcpy window to the display's pixel size.
- **The phone is not detected:** Check the USB cable, enable USB debugging, and make sure Windows can see the device through ADB.

### Project layout

```text
instant-dex/
├── app/                 # WPF control app
├── dex-monitor.ps1      # Legacy PowerShell bridge
├── start-dex.bat        # Legacy script launcher
├── LICENSE
└── README.md
```

## License

Instant Dex is released under the MIT License. See [LICENSE](LICENSE).
