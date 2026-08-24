using System.IO;
using System.Text.Json;

namespace BrazMarkdown;

public enum AppTheme
{
    Light,
    Dark
}

internal static class AppSettings
{
    private class SettingsData
    {
        public AppTheme Theme { get; set; } = AppTheme.Dark;
    }

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BrazMarkdown", "settings.json");

    private static SettingsData _data = new();

    public static AppTheme Theme
    {
        get => _data.Theme;
        set
        {
            _data.Theme = value;
            Save();
        }
    }

    public static void Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                _data = JsonSerializer.Deserialize<SettingsData>(json) ?? new SettingsData();
            }
        }
        catch
        {
            _data = new SettingsData();
        }
    }

    private static void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath)!;
            Directory.CreateDirectory(directory);
            var json = JsonSerializer.Serialize(_data);
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Preferência não persistida; a sessão atual continua funcionando normalmente.
        }
    }
}
