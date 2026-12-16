namespace VrcPhoneNotifier.Desktop.Models;

public enum NotificationDisplayMode
{
    BuiltInOverlay,
    XSOverlay
}

public enum TargetDeviceType
{
    Android,
    iOS
}

/// <summary>
/// アプリケーションの設定モデル。
/// </summary>
public class AppSettings
{
    public TargetDeviceType DeviceType { get; set; } = TargetDeviceType.Android;
    public NotificationDisplayMode DisplayMode { get; set; } = NotificationDisplayMode.BuiltInOverlay;
    public int ListenPort { get; set; } = 5055;
    public string AuthToken { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string EncryptionKey { get; set; } = Services.CryptoService.GenerateKeyBase64();

    public string XSOverlayHost { get; set; } = "127.0.0.1";
    public int XSOverlayPort { get; set; } = 42069;
    public float NotificationTimeout { get; set; } = 5.0f;
    public float NotificationOpacity { get; set; } = 0.9f;
    public string AudioPath { get; set; } = "default";

    /// <summary>
    /// true の場合、通知本文を隠しアプリ名とタイトルのみを表示する。
    /// </summary>
    public bool PrivacyMode { get; set; } = false;

    /// <summary>
    /// true の場合、AllowedPackages に含まれるアプリのみ通知する。
    /// false の場合、BlockedPackages 以外のすべてのアプリを通知する。
    /// </summary>
    public bool UseWhitelist { get; set; } = false;

    public List<string> AllowedPackages { get; set; } = new();
    public List<string> BlockedPackages { get; set; } = new()
    {
        "com.android.systemui",
        "android"
    };
}
