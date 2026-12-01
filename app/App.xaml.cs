using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace SamsungDex.Control;

public partial class App : System.Windows.Application
{
    private static readonly string PreferencesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SamsungDexControl", "preferences.json");

    public static string ThemeName { get; private set; } = "Dark";

    public App()
    {
        InitializeComponent();
        ThemeName = ReadSavedTheme();
        ApplyThemeResources(ThemeName);
    }

    public static void SetTheme(string themeName)
    {
        ThemeName = themeName == "Light" ? "Light" : "Dark";
        ApplyThemeResources(ThemeName);
        var tempPath = PreferencesPath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PreferencesPath)!);
            File.WriteAllText(tempPath, JsonSerializer.Serialize(new { theme = ThemeName }));
            File.Move(tempPath, PreferencesPath, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); }
            catch { }
        }
    }

    private static string ReadSavedTheme()
    {
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(PreferencesPath));
            return json.RootElement.TryGetProperty("theme", out var savedTheme)
                && savedTheme.GetString() == "Light" ? "Light" : "Dark";
        }
        catch { return "Dark"; }
    }

    private static void ApplyThemeResources(string themeName)
    {
        var light = themeName == "Light";
        PutBrush("CanvasBrush", light ? "#F3F3F3" : "#0D0E0F");
        PutBrush("SidebarBrush", light ? "#E9E9E9" : "#111213");
        PutBrush("PanelBrush", light ? "#FFFFFF" : "#18191A");
        PutBrush("PanelRaisedBrush", light ? "#F1F1F1" : "#222324");
        PutBrush("LineBrush", light ? "#D4D4D4" : "#363839");
        PutBrush("TextBrush", light ? "#171717" : "#F4F4F4");
        PutBrush("MutedBrush", light ? "#505050" : "#B7B9BB");
        PutBrush("AccentBrush", light ? "#171717" : "#F4F4F4");
        PutBrush("AccentTextBrush", light ? "#FFFFFF" : "#121314");
        PutBrush("SelectionBrush", light ? "#DDDDDD" : "#303234");
    }

    private static void PutBrush(string key, string color)
    {
        Current.Resources[key] = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(color));
    }
}
