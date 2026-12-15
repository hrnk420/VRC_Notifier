using VrcPhoneNotifier.Desktop.Models;

namespace VrcPhoneNotifier.Desktop.Services;

/// <summary>
/// 受信した通知をアプリ単位の設定に基づいてフィルタリングするサービス。
/// </summary>
public class FilterService
{
    public bool ShouldForward(NotificationPayload payload, AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(payload.PackageName))
        {
            return false;
        }

        if (settings.UseWhitelist)
        {
            return settings.AllowedPackages.Contains(payload.PackageName, StringComparer.OrdinalIgnoreCase);
        }

        return !settings.BlockedPackages.Contains(payload.PackageName, StringComparer.OrdinalIgnoreCase);
    }
}
