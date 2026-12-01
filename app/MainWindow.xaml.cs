using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SamsungDex.Control;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<DeviceEntry> _devices = [];
    private readonly ObservableCollection<DisplayOption> _resolutionOptions =
    [
        new("Auto · primary display", 0, 0),
        new("1920 × 1080", 1920, 1080),
        new("2560 × 1440", 2560, 1440),
        new("3840 × 2160", 3840, 2160),
        new("＋ Add custom resolution…", 0, 0, IsAction: true)
    ];
    private readonly ObservableCollection<DisplayOption> _dpiOptions =
    [
        new("160 DPI", 160),
        new("220 DPI", 220),
        new("320 DPI", 320),
        new("＋ Add custom DPI…", 0, IsAction: true)
    ];
    private readonly DispatcherTimer _deviceTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Dictionary<FrameworkElement, int> _visibilityAnimationVersions = [];
    private DisplayOption? _lastResolutionOption;
    private DisplayOption? _lastDpiOption;
    private string? _adbPath;
    private string? _scrcpyPath;
    private Process? _scrcpy;
    private string? _activeSerial;
    private string? _appliedProfile;
    private bool _loading = true;
    private bool _refreshing;
    private bool _installing;
    private bool _settingsStacked;
    private bool _restoringCustomSelection;

    private static string CustomOptionsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SamsungDexControl", "custom-display-options.json");

    public MainWindow()
    {
        InitializeComponent();
        UpdateThemeButtons();
        DeviceCombo.ItemsSource = _devices;
        ResolutionCombo.ItemsSource = _resolutionOptions;
        DpiCombo.ItemsSource = _dpiOptions;
        LoadCustomOptions();
        ResolutionCombo.SelectedIndex = 0;
        CodecCombo.SelectedIndex = 0;
        FpsCombo.SelectedIndex = 0;
        DpiCombo.SelectedIndex = 1;
        _lastResolutionOption = ResolutionCombo.SelectedItem as DisplayOption;
        _lastDpiOption = DpiCombo.SelectedItem as DisplayOption;
        WindowModeCombo.SelectedIndex = 0;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _loading = false;
        _deviceTimer.Tick += async (_, _) => await RefreshDevicesAsync();
        _deviceTimer.Start();
        await RefreshDevicesAsync();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _deviceTimer.Stop();
        StopSession();
    }

    private async Task RefreshDevicesAsync()
    {
        if (_refreshing || _installing) return;
        _refreshing = true;
        try
        {
            LocateTools();
            if (_adbPath is null)
            {
                SetDeviceState("ADB not installed", "Install the Android platform tools to scan USB devices.", "Setup required");
                InstallButton.Visibility = Visibility.Visible;
                DeviceHint.Text = "Android Platform Tools are missing";
                return;
            }

            var output = await CaptureAsync(_adbPath, ["devices", "-l"]);
            var found = new List<DeviceEntry>();
            foreach (var line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Skip(1))
            {
                var parts = Regex.Split(line.Trim(), @"\s+");
                if (parts.Length < 2) continue;
                var serial = parts[0];
                var state = parts[1];
                var modelToken = parts.FirstOrDefault(x => x.StartsWith("model:", StringComparison.OrdinalIgnoreCase));
                var model = modelToken is null ? "" : modelToken[6..].Replace('_', ' ');
                var samsung = model.Contains("SM-", StringComparison.OrdinalIgnoreCase) || model.Contains("SM_", StringComparison.OrdinalIgnoreCase);

                if (state == "device" && !samsung)
                {
                    var details = await CaptureAsync(_adbPath, ["-s", serial, "shell", "getprop", "ro.product.manufacturer"]);
                    samsung = details.Contains("samsung", StringComparison.OrdinalIgnoreCase);
                    if (samsung)
                        model = (await CaptureAsync(_adbPath, ["-s", serial, "shell", "getprop", "ro.product.model"])).Trim();
                }
                if (samsung || (state == "unauthorized" && model.Contains("SM", StringComparison.OrdinalIgnoreCase)))
                    found.Add(new DeviceEntry(serial, string.IsNullOrWhiteSpace(model) ? "Samsung Galaxy" : model, state));
            }

            var prior = (DeviceCombo.SelectedItem as DeviceEntry)?.Serial;
            _devices.Clear();
            foreach (var item in found) _devices.Add(item);
            DeviceCombo.SelectedItem = _devices.FirstOrDefault(x => x.Serial == prior) ?? _devices.FirstOrDefault(x => x.State == "device") ?? _devices.FirstOrDefault();

            var selected = DeviceCombo.SelectedItem as DeviceEntry;
            if (selected is null)
            {
                SetDeviceState("Looking for your phone", "Connect a Samsung phone with USB debugging enabled.", "Looking for device");
                DeviceHint.Text = "No Samsung phone detected";
                if (_scrcpy is null) SessionState.Text = "Not running";
            }
            else if (selected.State == "unauthorized")
            {
                SetDeviceState("Authorize this computer", "Unlock your phone and approve the USB debugging prompt.", "Authorization needed");
                DeviceHint.Text = "Tap “Always allow from this computer” on your phone";
            }
            else
            {
                SetDeviceState(selected.Model, "Connected over ADB · USB", _scrcpy is { HasExited: false } ? "Session active" : "Device connected");
                DeviceHint.Text = $"USB debugging ready · {selected.Serial}";
            }

            if (_scrcpy is { HasExited: false } && !_devices.Any(x => x.Serial == _activeSerial && x.State == "device"))
            {
                StopSession();
                SetSessionState("Phone disconnected", "Connect the device again to resume.");
            }
            InstallButton.Visibility = _scrcpyPath is null ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            SetDeviceState("Device scan failed", ex.Message, "ADB error");
        }
        finally { _refreshing = false; }
    }

    private void LocateTools()
    {
        _adbPath ??= FindExecutable("adb.exe", [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Android", "Sdk", "platform-tools", "adb.exe"),
            @"C:\platform-tools\adb.exe"]) ;
        _scrcpyPath ??= FindExecutable("scrcpy.exe", [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "scrcpy", "scrcpy.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "scoop", "apps", "scrcpy", "current", "scrcpy.exe"),
            @"C:\Program Files\scrcpy\scrcpy.exe", @"C:\scrcpy\scrcpy.exe"]);

        var winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Packages");
        if (Directory.Exists(winget))
        {
            _adbPath ??= SearchPackage(winget, "Google.PlatformTools", "adb.exe");
            _scrcpyPath ??= SearchPackage(winget, "Genymobile.scrcpy", "scrcpy.exe");
        }
    }

    private static string? SearchPackage(string root, string prefix, string executable)
    {
        try
        {
            var package = Directory.EnumerateDirectories(root, prefix + "*").FirstOrDefault();
            return package is null ? null : Directory.EnumerateFiles(package, executable, SearchOption.AllDirectories).FirstOrDefault();
        }
        catch { return null; }
    }

    private static string? FindExecutable(string name, IEnumerable<string> fallbacks)
    {
        var fromPath = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator)
            .Select(path => Path.Combine(path.Trim(), name)).FirstOrDefault(File.Exists);
        return fromPath ?? fallbacks.FirstOrDefault(File.Exists);
    }

    private async void StartButton_Click(object sender, RoutedEventArgs e)
    {
        await StartSessionAsync();
    }

    private async void RestartSessionButton_Click(object sender, RoutedEventArgs e) => await StartSessionAsync();

    private void StopSessionButton_Click(object sender, RoutedEventArgs e)
    {
        StopSession();
        SetSessionState("Session stopped", "Ready when you are.");
        MarkSettingsChanged();
    }

    private async Task StartSessionAsync()
    {
        if (_scrcpy is { HasExited: false }) StopSession();
        var device = DeviceCombo.SelectedItem as DeviceEntry;
        if (device is null || device.State != "device")
        {
            SetSessionState("Phone not ready", "Connect and authorize a Samsung device first.");
            return;
        }
        LocateTools();
        if (_adbPath is null || _scrcpyPath is null)
        {
            InstallButton.Visibility = Visibility.Visible;
            SetSessionState("Setup required", "Install ADB and Scrcpy to start a session.");
            return;
        }

        StartButton.IsEnabled = false;
        SetSessionState("Starting DeX…", "Preparing the virtual display and input.");
        try
        {
            await CaptureAsync(_adbPath, ["-s", device.Serial, "shell", "settings", "put", "global", "force_desktop_mode_on_external_displays", "1"]);
            await CaptureAsync(_adbPath, ["-s", device.Serial, "shell", "settings", "put", "global", "enable_freeform_support", "1"]);

            var size = SelectedResolution();
            var dpi = SelectedDpi();
            var bitrate = (int)BitrateSlider.Value;
            var codec = CodecCombo.SelectedIndex == 1 ? "h264" : "h265";
            var args = new List<string> { "-s", device.Serial, $"--new-display={size}/{dpi}", "-K", "-M", "-w", "-b", $"{bitrate}M", $"--video-codec={codec}" };
            if (FpsCombo.SelectedIndex < 3)
            {
                var fps = FpsCombo.SelectedIndex switch { 0 => "60", 1 => "90", _ => "120" };
                args.Add("--max-fps=" + fps);
            }
            args.Add("--window-title=Samsung DeX Control");
            if (WindowModeCombo.SelectedIndex == 0) args.Add("-f");

            var start = new ProcessStartInfo(_scrcpyPath) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var arg in args) start.ArgumentList.Add(arg);
            _scrcpy = Process.Start(start) ?? throw new InvalidOperationException("Scrcpy did not start.");
            _scrcpy.EnableRaisingEvents = true;
            _activeSerial = device.Serial;
            _appliedProfile = CurrentProfileKey();
            _scrcpy.Exited += (_, _) => Dispatcher.Invoke(() =>
            {
                _scrcpy = null;
                _activeSerial = null;
                _appliedProfile = null;
                UpdateSessionControls();
                SetSessionState("Session ended", "Ready when you are.");
                _ = RefreshDevicesAsync();
            });

            UpdateSessionControls();
            SetSessionState("DeX is running", $"{size} · {bitrate} Mbps · {codec.ToUpperInvariant()}");
            PendingLabel.Text = "Profile active";
            PendingLabel.Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush");
            TopStatus.Text = "Session active";
            SidebarStatus.Text = "DeX session is active";
        }
        catch (Exception ex)
        {
            UpdateSessionControls();
            SetSessionState("Could not start session", ex.Message);
        }
        finally
        {
            StartButton.IsEnabled = true;
            MarkSettingsChanged();
        }
    }

    private void StopSession()
    {
        try
        {
            if (_scrcpy is { HasExited: false }) _scrcpy.Kill(true);
        }
        catch { }
        _scrcpy?.Dispose();
        _scrcpy = null;
        _activeSerial = null;
        _appliedProfile = null;
        UpdateSessionControls();
        TopStatus.Text = "Device connected";
        SidebarStatus.Text = "Looking for your phone";
    }

    private async void InstallButton_Click(object sender, RoutedEventArgs e)
    {
        if (_installing) return;
        _installing = true;
        InstallButton.IsEnabled = false;
        try
        {
            await RunWingetAsync("Google.PlatformTools");
            await RunWingetAsync("Genymobile.scrcpy");
            _adbPath = null;
            _scrcpyPath = null;
            LocateTools();
            await RefreshDevicesAsync();
            if (_adbPath is not null && _scrcpyPath is not null) InstallButton.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) { SetDeviceState("Install failed", ex.Message, "SETUP ERROR"); }
        finally { _installing = false; InstallButton.IsEnabled = true; }
    }

    private static async Task RunWingetAsync(string package)
    {
        var process = Process.Start(new ProcessStartInfo("winget")
        {
            UseShellExecute = true,
            Arguments = $"install {package} --accept-source-agreements --accept-package-agreements"
        }) ?? throw new InvalidOperationException("Could not start WinGet.");
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new InvalidOperationException($"WinGet could not install {package} (exit code {process.ExitCode}).");
    }

    private static async Task<string> CaptureAsync(string executable, IEnumerable<string> args)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {Path.GetFileName(executable)}.");
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        return output;
    }

    private string SelectedResolution()
    {
        if (ResolutionCombo.SelectedItem is DisplayOption option && !option.IsAction && option.Value > 0)
            return $"{option.Value}x{option.SecondaryValue}";
        return System.Windows.Forms.Screen.PrimaryScreen is { } screen
            ? $"{screen.Bounds.Width}x{screen.Bounds.Height}"
            : "1920x1080";
    }

    private int SelectedDpi() => DpiCombo.SelectedItem is DisplayOption option && !option.IsAction && option.Value > 0
        ? option.Value
        : 220;

    private void SetDeviceState(string label, string hint, string status)
    {
        DeviceLabel.Text = label;
        SessionDetail.Text = hint;
        TopStatus.Text = status;
        SidebarStatus.Text = label;
        if (_scrcpy is not { HasExited: false } && label != "Looking for your phone") SessionState.Text = status == "Authorization needed" ? "Needs authorization" : "Not running";
    }

    private void SetSessionState(string state, string detail)
    {
        SessionState.Text = state;
        SessionDetail.Text = detail;
    }

    private void DeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading)
        {
            MarkSettingsChanged();
            _ = RefreshDevicesAsync();
        }
    }

    private void ResolutionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _restoringCustomSelection) return;
        if (ResolutionCombo.SelectedItem is not DisplayOption option) return;

        if (option.IsAction)
        {
            _restoringCustomSelection = true;
            ResolutionCombo.SelectedItem = _lastResolutionOption;
            _restoringCustomSelection = false;

            var dialog = new CustomValueDialog(
                "Custom resolution",
                "Set the virtual display width and height in pixels.",
                "Width (pixels)", 2560, 320, 16384,
                "Height (pixels)", 1440)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                var existing = _resolutionOptions.FirstOrDefault(x => !x.IsAction
                    && x.Value == dialog.FirstValue && x.SecondaryValue == dialog.SecondValue);
                if (existing is null)
                {
                    existing = new DisplayOption($"{dialog.FirstValue} × {dialog.SecondValue}", dialog.FirstValue, dialog.SecondValue, IsCustom: true);
                    _resolutionOptions.Insert(_resolutionOptions.Count - 1, existing);
                    SaveCustomOptions();
                }
                ResolutionCombo.SelectedItem = existing;
            }
            return;
        }

        _lastResolutionOption = option;
        MarkSettingsChanged();
    }

    private void DpiCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _restoringCustomSelection) return;
        if (DpiCombo.SelectedItem is not DisplayOption option) return;

        if (option.IsAction)
        {
            _restoringCustomSelection = true;
            DpiCombo.SelectedItem = _lastDpiOption;
            _restoringCustomSelection = false;

            var dialog = new CustomValueDialog(
                "Custom interface density",
                "Set the virtual display interface density.",
                "Density (DPI)", 280, 72, 1000)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                var existing = _dpiOptions.FirstOrDefault(x => !x.IsAction && x.Value == dialog.FirstValue);
                if (existing is null)
                {
                    existing = new DisplayOption($"{dialog.FirstValue} DPI", dialog.FirstValue, IsCustom: true);
                    _dpiOptions.Insert(_dpiOptions.Count - 1, existing);
                    SaveCustomOptions();
                }
                DpiCombo.SelectedItem = existing;
            }
            return;
        }

        _lastDpiOption = option;
        MarkSettingsChanged();
    }

    private void DeleteCustomOption_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not System.Windows.Controls.Button { Tag: DisplayOption { IsCustom: true } option }) return;

        if (_resolutionOptions.Contains(option))
        {
            if (ReferenceEquals(ResolutionCombo.SelectedItem, option)) ResolutionCombo.SelectedItem = _resolutionOptions[0];
            _resolutionOptions.Remove(option);
            _lastResolutionOption = ResolutionCombo.SelectedItem as DisplayOption;
        }
        else if (_dpiOptions.Contains(option))
        {
            if (ReferenceEquals(DpiCombo.SelectedItem, option)) DpiCombo.SelectedItem = _dpiOptions.First(x => !x.IsAction && x.Value == 220);
            _dpiOptions.Remove(option);
            _lastDpiOption = DpiCombo.SelectedItem as DisplayOption;
        }

        SaveCustomOptions();
        MarkSettingsChanged();
    }

    private void LoadCustomOptions()
    {
        try
        {
            if (!File.Exists(CustomOptionsPath)) return;
            var saved = JsonSerializer.Deserialize<CustomOptionsDocument>(File.ReadAllText(CustomOptionsPath));
            if (saved is null) return;

            foreach (var item in saved.Resolutions ?? [])
            {
                if (item.Width is < 320 or > 16384 || item.Height is < 320 or > 16384) continue;
                if (_resolutionOptions.Any(x => !x.IsAction && x.Value == item.Width && x.SecondaryValue == item.Height)) continue;
                _resolutionOptions.Insert(_resolutionOptions.Count - 1,
                    new DisplayOption($"{item.Width} × {item.Height}", item.Width, item.Height, IsCustom: true));
            }

            foreach (var dpi in saved.Dpis ?? [])
            {
                if (dpi is < 72 or > 1000 || _dpiOptions.Any(x => !x.IsAction && x.Value == dpi)) continue;
                _dpiOptions.Insert(_dpiOptions.Count - 1, new DisplayOption($"{dpi} DPI", dpi, IsCustom: true));
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"Saved custom display options could not be loaded.\n\n{ex.Message}", "Display options", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void SaveCustomOptions()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CustomOptionsPath)!);
            var saved = new CustomOptionsDocument
            {
                Resolutions = _resolutionOptions.Where(x => x.IsCustom)
                    .Select(x => new SavedResolution(x.Value, x.SecondaryValue)).ToList(),
                Dpis = _dpiOptions.Where(x => x.IsCustom).Select(x => x.Value).ToList()
            };
            File.WriteAllText(CustomOptionsPath, JsonSerializer.Serialize(saved, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"Custom display options are available until the app closes, but could not be saved.\n\n{ex.Message}", "Display options", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Settings_Changed(object sender, SelectionChangedEventArgs e) => MarkSettingsChanged();

    private void SettingsGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var stackForWidth = _settingsStacked ? e.NewSize.Width < 800 : e.NewSize.Width < 760;
        if (stackForWidth == _settingsStacked) return;
        _settingsStacked = stackForWidth;
        if (_settingsStacked)
        {
            SettingsGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            SettingsGrid.ColumnDefinitions[1].Width = new GridLength(0);
            VideoCard.Margin = new Thickness(0, 0, 0, 16);
            DisplayCard.Margin = new Thickness(0);
            Grid.SetColumn(DisplayCard, 0);
            Grid.SetRow(DisplayCard, 1);
        }
        else
        {
            SettingsGrid.ColumnDefinitions[0].Width = new GridLength(1.08, GridUnitType.Star);
            SettingsGrid.ColumnDefinitions[1].Width = new GridLength(0.92, GridUnitType.Star);
            VideoCard.Margin = new Thickness(0, 0, 8, 0);
            DisplayCard.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(DisplayCard, 1);
            Grid.SetRow(DisplayCard, 0);
        }
    }

    private void DarkThemeButton_Click(object sender, RoutedEventArgs e)
    {
        App.SetTheme("Dark");
        UpdateThemeButtons();
    }

    private void LightThemeButton_Click(object sender, RoutedEventArgs e)
    {
        App.SetTheme("Light");
        UpdateThemeButtons();
    }

    private void UpdateThemeButtons()
    {
        var dark = App.ThemeName == "Dark";
        DarkThemeButton.Background = (System.Windows.Media.Brush)FindResource(dark ? "AccentBrush" : "PanelRaisedBrush");
        DarkThemeButton.Foreground = (System.Windows.Media.Brush)FindResource(dark ? "AccentTextBrush" : "TextBrush");
        LightThemeButton.Background = (System.Windows.Media.Brush)FindResource(dark ? "PanelRaisedBrush" : "AccentBrush");
        LightThemeButton.Foreground = (System.Windows.Media.Brush)FindResource(dark ? "TextBrush" : "AccentTextBrush");
    }

    private void BitrateSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (BitrateValue is not null) BitrateValue.Text = $"{(int)e.NewValue} Mbps";
        MarkSettingsChanged();
    }

    private void MarkSettingsChanged()
    {
        if (_loading || BitrateValue is null) return;
        var active = _scrcpy is { HasExited: false };
        var dirty = IsProfileDirty();
        UpdateSessionControls();
        RestartSessionButton.Content = dirty ? "Restart to apply" : "Restart session";
        PendingLabel.Text = dirty ? "Restart DeX to apply settings" : active ? "Profile active" : "Ready to start";
        PendingLabel.Foreground = (System.Windows.Media.Brush)FindResource(active ? "AccentBrush" : "MutedBrush");
    }

    private void UpdateSessionControls()
    {
        var active = _scrcpy is { HasExited: false };
        AnimateVisibility(StartButton, !active);
        AnimateVisibility(RunningActions, active);
        StopSessionButton.IsEnabled = active;
        RestartSessionButton.IsEnabled = active;
    }

    private void AnimateVisibility(FrameworkElement element, bool visible)
    {
        if (visible && element.Visibility == Visibility.Visible && element.Opacity >= 0.99)
        {
            element.IsHitTestVisible = true;
            return;
        }
        if (!visible && element.Visibility == Visibility.Collapsed) return;

        var version = _visibilityAnimationVersions.GetValueOrDefault(element) + 1;
        _visibilityAnimationVersions[element] = version;
        element.BeginAnimation(UIElement.OpacityProperty, null);

        if (visible)
        {
            element.Visibility = Visibility.Visible;
            element.IsHitTestVisible = true;
            element.Opacity = 0;
        }
        else
        {
            element.IsHitTestVisible = false;
        }

        var animation = new DoubleAnimation
        {
            From = visible ? 0 : element.Opacity,
            To = visible ? 1 : 0,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        animation.Completed += (_, _) =>
        {
            if (_visibilityAnimationVersions.GetValueOrDefault(element) != version) return;
            if (!visible)
            {
                element.Visibility = Visibility.Collapsed;
                element.Opacity = 1;
            }
        };
        element.BeginAnimation(UIElement.OpacityProperty, animation);
    }

    private bool IsProfileDirty() => _scrcpy is { HasExited: false }
        && !string.Equals(_appliedProfile, CurrentProfileKey(), StringComparison.Ordinal);

    private string CurrentProfileKey() => string.Join("|",
        (DeviceCombo.SelectedItem as DeviceEntry)?.Serial ?? "",
        SelectedResolution(), SelectedDpi(), (int)BitrateSlider.Value,
        CodecCombo.SelectedIndex, FpsCombo.SelectedIndex, WindowModeCombo.SelectedIndex);
}

public sealed record DeviceEntry(string Serial, string Model, string State)
{
    public string Label => $"{Model}  ·  {State}";
}

public sealed record DisplayOption(string Label, int Value, int SecondaryValue = 0, bool IsCustom = false, bool IsAction = false);

public sealed class CustomOptionsDocument
{
    public List<SavedResolution> Resolutions { get; set; } = [];
    public List<int> Dpis { get; set; } = [];
}

public sealed record SavedResolution(int Width, int Height);
