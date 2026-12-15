using System.Text.Json;
using VrcPhoneNotifier.Desktop.Models;
using VrcPhoneNotifier.Desktop.Services;
using Xunit;

namespace VrcPhoneNotifier.Tests;

public class NotifierTests
{
    [Fact]
    public void BuildPayloadJson_IncludesAppNameAndTitle()
    {
        var payload = new NotificationPayload("LINE", "jp.naver.line.android", "Alice", "Hello!", 1700000000);
        var settings = new AppSettings { PrivacyMode = false };

        var json = XSOverlayNotifier.BuildPayloadJson(payload, settings);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(1, root.GetProperty("messageType").GetInt32());
        Assert.Equal("[LINE] Alice", root.GetProperty("title").GetString());
        Assert.Equal("Hello!", root.GetProperty("content").GetString());
    }

    [Fact]
    public void BuildPayloadJson_HidesContentInPrivacyMode()
    {
        var payload = new NotificationPayload("LINE", "jp.naver.line.android", "Alice", "Secret message", 1700000000);
        var settings = new AppSettings { PrivacyMode = true };

        var json = XSOverlayNotifier.BuildPayloadJson(payload, settings);
        using var doc = JsonDocument.Parse(json);
        var content = doc.RootElement.GetProperty("content").GetString();

        Assert.DoesNotContain("Secret message", content);
        Assert.Contains("プライバシーモード", content);
    }

    [Fact]
    public void FilterService_RespectsBlacklistAndWhitelist()
    {
        var filter = new FilterService();
        var systemPayload = new NotificationPayload("System", "com.android.systemui", "Battery", "100%", 0);
        var linePayload = new NotificationPayload("LINE", "jp.naver.line.android", "Bob", "Hi", 0);

        var blacklistSettings = new AppSettings
        {
            UseWhitelist = false,
            BlockedPackages = new List<string> { "com.android.systemui" }
        };

        Assert.False(filter.ShouldForward(systemPayload, blacklistSettings));
        Assert.True(filter.ShouldForward(linePayload, blacklistSettings));

        var whitelistSettings = new AppSettings
        {
            UseWhitelist = true,
            AllowedPackages = new List<string> { "jp.naver.line.android" }
        };

        Assert.False(filter.ShouldForward(systemPayload, whitelistSettings));
        Assert.True(filter.ShouldForward(linePayload, whitelistSettings));
    }

    [Fact]
    public void RenderNotificationBitmap_ReturnsExpectedDimensions()
    {
        var payload = new NotificationPayload("Discord", "com.discord", "Server", "New message", 0);
        var settings = new AppSettings { PrivacyMode = false };

        using var bmp = SteamVROverlayNotifier.RenderNotificationBitmap(payload, settings);

        Assert.Equal(640, bmp.Width);
        Assert.Equal(200, bmp.Height);
    }

    [Fact]
    public void CryptoService_EncryptDecrypt_RoundTripSucceeds()
    {
        var key = CryptoService.GenerateKeyBase64();
        var original = "{\"title\":\"テスト\",\"text\":\"秘密のメッセージ\"}";

        var encrypted = CryptoService.Encrypt(original, key);
        var decrypted = CryptoService.Decrypt(encrypted, key);

        Assert.Equal(original, decrypted);
    }
}
