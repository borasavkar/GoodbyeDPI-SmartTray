using System.Text.Json;
using System.Text.Json.Serialization;

namespace GoodbyeDPI.SmartTray;

public enum DpiMode
{
    Off = 0,
    Normal = 1,
    Aggressive = 2
}

public enum LaunchBehavior
{
    LastUsed = 0,
    Normal = 1,
    Aggressive = 2,
    Off = 3
}

public sealed class AppSettings
{
    public string NormalArgs { get; set; } = "-5 --fake-gen 5 --fake-resend 2 --allow-no-sni";
    public string AggressiveArgs { get; set; } = "-9 --fake-gen 5 --fake-resend 2 --allow-no-sni";

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public DpiMode LastUsedMode { get; set; } = DpiMode.Normal;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public LaunchBehavior OnAppLaunch { get; set; } = LaunchBehavior.LastUsed;

    public bool SkipUacWithTaskScheduler { get; set; } = true;
    public bool StartWithWindows { get; set; } = false;
    public bool ShowNotifications { get; set; } = true;

    private static string SettingsPath => Path.Combine(AppContext.BaseDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts);
                if (loaded is not null)
                {
                    if (loaded.LastUsedMode == DpiMode.Off)
                        loaded.LastUsedMode = DpiMode.Normal;
                    return loaded;
                }
            }
        }
        catch
        {
            // Bozuk JSON durumunda varsayılan ayarlara dön
        }

        var fresh = new AppSettings();
        fresh.Save();
        return fresh;
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(this, JsonOpts);
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // Yazma hatası uygulamayı çökertmemeli
        }
    }
}
