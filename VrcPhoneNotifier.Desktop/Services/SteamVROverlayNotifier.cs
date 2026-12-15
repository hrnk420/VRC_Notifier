using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using OVRSharp;
using Valve.VR;
using VrcPhoneNotifier.Desktop.Models;

namespace VrcPhoneNotifier.Desktop.Services;

/// <summary>
/// SteamVR (OpenVR) 独自のオーバーレイとしてVR空間内に通知を表示するサービス。
/// XSOverlay等の外部有料ソフト不要で動作する。
/// </summary>
public class SteamVROverlayNotifier : IDisposable
{
    private const int CardWidth = 640;
    private const int CardHeight = 200;
    private const string OverlayKey = "vrcphonenotifier.overlay";
    private const string OverlayName = "VRC Phone Notifier";

    private OVRSharp.Application? _vrApp;
    private ulong _overlayHandle = OpenVR.k_ulOverlayHandleInvalid;
    private CancellationTokenSource? _hideCts;
    private readonly object _lock = new();

    /// <summary>
    /// 通知カード用のBitmapを生成する（テスト可能な純粋メソッド）。
    /// </summary>
    public static Bitmap RenderNotificationBitmap(NotificationPayload payload, AppSettings settings)
    {
        var bmp = new Bitmap(CardWidth, CardHeight, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        // 背景（半透明ダーク）
        int alpha = (int)Math.Clamp(settings.NotificationOpacity * 240, 80, 255);
        using var bgBrush = new SolidBrush(Color.FromArgb(alpha, 24, 24, 36));
        g.FillRectangle(bgBrush, 0, 0, CardWidth, CardHeight);

        // 左端アクセントバー
        using var accentBrush = new SolidBrush(Color.FromArgb(255, 88, 166, 255));
        g.FillRectangle(accentBrush, 0, 0, 10, CardHeight);

        var titleText = string.IsNullOrWhiteSpace(payload.Title)
            ? $"[{payload.AppName}]"
            : $"[{payload.AppName}] {payload.Title}";

        var bodyText = settings.PrivacyMode
            ? "(プライバシーモード: 本文非表示)"
            : payload.Text;

        using var titleFont = new Font("Yu Gothic UI", 22, FontStyle.Bold, GraphicsUnit.Pixel);
        using var bodyFont = new Font("Yu Gothic UI", 18, FontStyle.Regular, GraphicsUnit.Pixel);
        using var titleBrush = new SolidBrush(Color.White);
        using var bodyBrush = new SolidBrush(Color.FromArgb(230, 220, 225, 235));

        var titleRect = new RectangleF(26, 20, CardWidth - 44, 42);
        var bodyRect = new RectangleF(26, 72, CardWidth - 44, CardHeight - 90);

        var format = new StringFormat { Trimming = StringTrimming.EllipsisCharacter };
        g.DrawString(titleText, titleFont, titleBrush, titleRect, format);
        g.DrawString(bodyText, bodyFont, bodyBrush, bodyRect, format);

        return bmp;
    }

    public Task SendAsync(NotificationPayload payload, AppSettings settings)
    {
        EnsureOverlayInitialized();

        if (_overlayHandle == OpenVR.k_ulOverlayHandleInvalid || OpenVR.Overlay is null)
        {
            throw new InvalidOperationException("SteamVRが起動していないためオーバーレイを表示できません。");
        }

        using var bmp = RenderNotificationBitmap(payload, settings);
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var bmpData = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            // OpenVR SetOverlayRaw は RGBA 順を期待するため BGRA -> RGBA 変換
            int byteCount = Math.Abs(bmpData.Stride) * bmp.Height;
            byte[] pixels = new byte[byteCount];
            Marshal.Copy(bmpData.Scan0, pixels, 0, byteCount);
            for (int i = 0; i < pixels.Length; i += 4)
            {
                (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
            }

            var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                OpenVR.Overlay.SetOverlayRaw(_overlayHandle, pinned.AddrOfPinnedObject(), (uint)bmp.Width, (uint)bmp.Height, 4);
            }
            finally
            {
                pinned.Free();
            }
        }
        finally
        {
            bmp.UnlockBits(bmpData);
        }

        OpenVR.Overlay.ShowOverlay(_overlayHandle);

        lock (_lock)
        {
            _hideCts?.Cancel();
            _hideCts = new CancellationTokenSource();
            var ct = _hideCts.Token;
            var delayMs = (int)Math.Max(1000, settings.NotificationTimeout * 1000);
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(delayMs, ct);
                    OpenVR.Overlay?.HideOverlay(_overlayHandle);
                }
                catch (OperationCanceledException) { /* 新しい通知で延長された */ }
            }, ct);
        }

        return Task.CompletedTask;
    }

    private void EnsureOverlayInitialized()
    {
        if (_overlayHandle != OpenVR.k_ulOverlayHandleInvalid) return;

        _vrApp ??= new OVRSharp.Application(OVRSharp.Application.ApplicationType.Overlay);
        var overlay = OpenVR.Overlay;
        if (overlay is null) return;

        var err = overlay.CreateOverlay(OverlayKey, OverlayName, ref _overlayHandle);
        if (err != EVROverlayError.None)
        {
            _overlayHandle = OpenVR.k_ulOverlayHandleInvalid;
            return;
        }

        overlay.SetOverlayWidthInMeters(_overlayHandle, 0.35f);

        // HMD視界の右下付近に配置
        var transform = new HmdMatrix34_t
        {
            m0 = 1, m1 = 0, m2 = 0, m3 = 0.25f,
            m4 = 0, m5 = 1, m6 = 0, m7 = -0.18f,
            m8 = 0, m9 = 0, m10 = 1, m11 = -0.85f
        };
        overlay.SetOverlayTransformTrackedDeviceRelative(_overlayHandle, OpenVR.k_unTrackedDeviceIndex_Hmd, ref transform);
    }

    public void Dispose()
    {
        _hideCts?.Cancel();
        if (_overlayHandle != OpenVR.k_ulOverlayHandleInvalid && OpenVR.Overlay is not null)
        {
            OpenVR.Overlay.DestroyOverlay(_overlayHandle);
            _overlayHandle = OpenVR.k_ulOverlayHandleInvalid;
        }
        _vrApp?.Shutdown();
        _vrApp = null;
        GC.SuppressFinalize(this);
    }
}
