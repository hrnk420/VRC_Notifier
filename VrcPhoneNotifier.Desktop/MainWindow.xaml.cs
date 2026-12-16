using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using QRCoder;
using VrcPhoneNotifier.Desktop.Models;
using VrcPhoneNotifier.Desktop.Services;

namespace VrcPhoneNotifier.Desktop;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly HttpReceiverService _receiver = new();
    private readonly IosAncsReceiverService _iosReceiver = new();
    private readonly XSOverlayNotifier _xsNotifier = new();
    private readonly SteamVROverlayNotifier _steamVrNotifier = new();
    private readonly FilterService _filter = new();

    public MainWindow()
    {
        _settings = SettingsService.Load();
        InitializeComponent();
        ApplySettingsToUi();
        InitializeServices();
        SetupConnectionInfo();
    }

    private void ApplySettingsToUi()
    {
        if (_settings.DeviceType == TargetDeviceType.iOS)
        {
            IosRadio.IsChecked = true;
        }
        else
        {
            AndroidRadio.IsChecked = true;
        }
        PrivacyModeCheckBox.IsChecked = _settings.PrivacyMode;
        TimeoutSlider.Value = _settings.NotificationTimeout;
        TimeoutLabel.Text = $"{(int)_settings.NotificationTimeout}秒";
        foreach (System.Windows.Controls.ComboBoxItem item in DisplayModeComboBox.Items)
        {
            if (item.Tag?.ToString() == _settings.DisplayMode.ToString())
            {
                DisplayModeComboBox.SelectedItem = item;
                break;
            }
        }
    }

    private void InitializeServices()
    {
        _receiver.LogMessage += msg => Dispatcher.Invoke(() => AddLog(msg));
        _receiver.NotificationReceived += payload => _ = HandleNotificationAsync(payload);

        _iosReceiver.LogMessage += msg => Dispatcher.Invoke(() => AddLog(msg));
        _iosReceiver.NotificationReceived += payload => _ = HandleNotificationAsync(payload);

        ApplyDeviceMode();
    }

    private async Task HandleNotificationAsync(NotificationPayload payload)
    {
        if (!_filter.ShouldForward(payload, _settings))
        {
            Dispatcher.Invoke(() => AddLog($"[フィルタ除外] {payload.AppName} ({payload.PackageName})"));
            return;
        }

        try
        {
            if (_settings.DisplayMode == NotificationDisplayMode.BuiltInOverlay)
            {
                await _steamVrNotifier.SendAsync(payload, _settings);
            }
            else
            {
                await _xsNotifier.SendAsync(payload, _settings);
            }
            Dispatcher.Invoke(() => AddLog($"[転送完了] [{payload.AppName}] {payload.Title}: {payload.Text}"));
        }
        catch (Exception ex)
        {
            Dispatcher.Invoke(() => AddLog($"[送信エラー] {ex.Message}"));
        }
    }

    private void SetupConnectionInfo()
    {
        var localIp = GetLocalIpAddress();
        var endpoint = $"http://{localIp}:{_settings.ListenPort}/notify";
        EndpointTextBox.Text = endpoint;
        TokenTextBox.Text = _settings.AuthToken;

        var qrPayload = JsonSerializer.Serialize(new
        {
            url = endpoint,
            token = _settings.AuthToken,
            key = _settings.EncryptionKey
        });

        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(qrPayload, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrData);
        var pngBytes = qrCode.GetGraphic(10);

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.StreamSource = new MemoryStream(pngBytes);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        QrCodeImage.Source = bitmap;
    }

    private static string GetLocalIpAddress()
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
            socket.Connect("8.8.8.8", 65530);
            if (socket.LocalEndPoint is IPEndPoint endPoint)
            {
                return endPoint.Address.ToString();
            }
        }
        catch { /* fallback */ }

        return "127.0.0.1";
    }

    private void AddLog(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        LogListBox.Items.Insert(0, line);
        if (LogListBox.Items.Count > 200)
        {
            LogListBox.Items.RemoveAt(LogListBox.Items.Count - 1);
        }
    }

    private void ApplyDeviceMode()
    {
        if (_settings.DeviceType == TargetDeviceType.iOS)
        {
            AndroidPanel.Visibility = Visibility.Collapsed;
            IosPanel.Visibility = Visibility.Visible;
            _receiver.Stop();
            _iosReceiver.Start();
        }
        else
        {
            AndroidPanel.Visibility = Visibility.Visible;
            IosPanel.Visibility = Visibility.Collapsed;
            _iosReceiver.Stop();
            _receiver.Start(_settings.ListenPort, _settings.AuthToken, _settings.EncryptionKey);
        }
    }

    private void DeviceType_Changed(object sender, RoutedEventArgs e)
    {
        if (_settings is null || AndroidPanel is null || IosPanel is null) return;
        _settings.DeviceType = IosRadio.IsChecked == true ? TargetDeviceType.iOS : TargetDeviceType.Android;
        SettingsService.Save(_settings);
        ApplyDeviceMode();
    }

    private async void RescanIosButton_Click(object sender, RoutedEventArgs e)
    {
        AddLog("iPhone (Bluetooth ANCS) を再検索しています...");
        await _iosReceiver.RescanNowAsync();
    }

    private void DisplayModeComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_settings is null) return;
        if (DisplayModeComboBox.SelectedItem is System.Windows.Controls.ComboBoxItem item &&
            Enum.TryParse<NotificationDisplayMode>(item.Tag?.ToString(), out var mode))
        {
            _settings.DisplayMode = mode;
            SettingsService.Save(_settings);
        }
    }

    private void PrivacyModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_settings is null) return;
        _settings.PrivacyMode = PrivacyModeCheckBox.IsChecked == true;
        SettingsService.Save(_settings);
    }

    private void TimeoutSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_settings is null || TimeoutLabel is null) return;
        _settings.NotificationTimeout = (float)e.NewValue;
        TimeoutLabel.Text = $"{(int)e.NewValue}秒";
        SettingsService.Save(_settings);
    }

    private void FirewallButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "netsh",
                Arguments = $"advfirewall firewall add rule name=\"VRC Phone Notifier\" dir=in action=allow protocol=TCP localport={_settings.ListenPort}",
                Verb = "runas",
                UseShellExecute = true,
                CreateNoWindow = true
            };
            Process.Start(psi);
            AddLog($"ファイアウォール許可コマンドを実行しました (Port: {_settings.ListenPort})");
        }
        catch (Exception ex)
        {
            AddLog($"ファイアウォール設定エラー: {ex.Message}");
        }
    }

    private async void SendTestButton_Click(object sender, RoutedEventArgs e)
    {
        var testPayload = new NotificationPayload(
            AppName: "TestApp",
            PackageName: "com.example.test",
            Title: "テスト通知",
            Text: "VRC Phone Notifier からのテスト通知です。",
            Timestamp: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        );
        await HandleNotificationAsync(testPayload);
    }

    protected override void OnClosed(EventArgs e)
    {
        _receiver.Dispose();
        _iosReceiver.Dispose();
        _xsNotifier.Dispose();
        _steamVrNotifier.Dispose();
        base.OnClosed(e);
    }
}
