using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VrcPhoneNotifier.Desktop.Models;

namespace VrcPhoneNotifier.Desktop.Services;

/// <summary>
/// XSOverlay Notification API (UDP) へ通知を送信するサービス。
/// </summary>
public class XSOverlayNotifier : IDisposable
{
    private readonly UdpClient _udpClient = new();

    public record XSOverlayMessage(
        [property: JsonPropertyName("messageType")] int MessageType,
        [property: JsonPropertyName("index")] int Index,
        [property: JsonPropertyName("timeout")] float Timeout,
        [property: JsonPropertyName("height")] float Height,
        [property: JsonPropertyName("opacity")] float Opacity,
        [property: JsonPropertyName("volume")] float Volume,
        [property: JsonPropertyName("audioPath")] string AudioPath,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("content")] string Content,
        [property: JsonPropertyName("useBase64Icon")] bool UseBase64Icon,
        [property: JsonPropertyName("icon")] string Icon,
        [property: JsonPropertyName("sourceApp")] string SourceApp
    );

    public static string BuildPayloadJson(NotificationPayload payload, AppSettings settings)
    {
        var title = string.IsNullOrWhiteSpace(payload.Title)
            ? $"[{payload.AppName}]"
            : $"[{payload.AppName}] {payload.Title}";

        var content = settings.PrivacyMode
            ? "(プライバシーモード: 本文非表示)"
            : payload.Text;

        var msg = new XSOverlayMessage(
            MessageType: 1, // 1 = Notification Popup
            Index: 0,
            Timeout: settings.NotificationTimeout,
            Height: 175f,
            Opacity: settings.NotificationOpacity,
            Volume: 0.7f,
            AudioPath: settings.AudioPath,
            Title: title,
            Content: content,
            UseBase64Icon: false,
            Icon: "default",
            SourceApp: "VrcPhoneNotifier"
        );

        return JsonSerializer.Serialize(msg);
    }

    public async Task SendAsync(NotificationPayload payload, AppSettings settings)
    {
        var json = BuildPayloadJson(payload, settings);
        var bytes = Encoding.UTF8.GetBytes(json);
        await _udpClient.SendAsync(bytes, bytes.Length, settings.XSOverlayHost, settings.XSOverlayPort);
    }

    public void Dispose()
    {
        _udpClient.Dispose();
        GC.SuppressFinalize(this);
    }
}
