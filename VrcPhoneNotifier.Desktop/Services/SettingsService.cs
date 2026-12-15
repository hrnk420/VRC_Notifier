using System.IO;
using System.Text.Json;
using VrcPhoneNotifier.Desktop.Models;

namespace VrcPhoneNotifier.Desktop.Services;

/// <summary>
/// AppSettings をローカルの settings.json に保存・読み込みするサービス。
/// </summary>
public static class SettingsService
{
    private static readonly string SettingsPath = Path.Combine(
        AppContext.BaseDirectory,
        "settings.json"
    );

    private static readonly JsonSerializerOptions JsonOptions = new()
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
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    return loaded;
                }
            }
        }
        catch
        {
            // 読み込み失敗時はデフォルト設定を返す
        }

        var defaults = new AppSettings();
        Save(defaults);
        return defaults;
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
            // 保存失敗は無視
        }
    }
}
