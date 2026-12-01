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

## License

Instant Dex is released under the MIT License. See [LICENSE](LICENSE).
