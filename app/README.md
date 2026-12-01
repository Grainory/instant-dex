# Instant Dex

Native Windows control app for configuring Samsung DeX virtual displays and managing ADB + Scrcpy streaming over USB.

## Run from source

Requirements: Windows 10/11 and the .NET 8 SDK.

```powershell
dotnet run --project .\app\SamsungDex.App.csproj
```

The app can install Android Platform Tools and Scrcpy through WinGet. Connect a Samsung phone over USB, authorize this computer on the phone, choose a display profile, and start a session.

## Stream settings

The app includes common and custom display resolutions, density, codec, frame-rate cap, bitrate, and fullscreen/windowed mode. The main action changes with the session; restarting applies edited settings to a running session. Scrcpy reads these options at launch, so restarting briefly reconnects the stream.

The settings cards reflow into a single column at narrower window widths while keeping the same spacing and control order.

Use the Light/Dark controls in the title area to change the interface appearance. The selection is saved in `%AppData%\SamsungDexControl\preferences.json`.

The Scrcpy display runs in its own window; the app manages the connection and stream profile.
