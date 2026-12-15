namespace VrcPhoneNotifier.Desktop.Models;

/// <summary>
/// Androidコンパニオンアプリから受信する通知ペイロード。
/// </summary>
public record NotificationPayload(
    string AppName,
    string PackageName,
    string Title,
    string Text,
    long Timestamp
);
