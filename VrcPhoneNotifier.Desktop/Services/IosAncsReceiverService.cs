using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using VrcPhoneNotifier.Desktop.Models;

namespace VrcPhoneNotifier.Desktop.Services;

/// <summary>
/// ペアリング済みiPhoneの Bluetooth ANCS (Apple Notification Center Service) から通知を受信するサービス。
/// </summary>
public class IosAncsReceiverService : IDisposable
{
    private static readonly Guid AncsServiceUuid = new("7905F431-B5CE-4E99-A40F-4B1E122D00D0");
    private static readonly Guid NotificationSourceUuid = new("9FBF120D-6301-42D9-8C58-25E699A21DBD");
    private static readonly Guid ControlPointUuid = new("69D1D8F3-45E1-49A8-9821-9BBDFDAAD9D9");
    private static readonly Guid DataSourceUuid = new("22EAC6E9-24D6-4BB5-BE44-B36ACE7C7BFB");

    private BluetoothLEDevice? _device;
    private GattCharacteristic? _notificationSource;
    private GattCharacteristic? _controlPoint;
    private GattCharacteristic? _dataSource;
    private CancellationTokenSource? _cts;

    private readonly List<byte> _dataBuffer = new();
    private readonly object _bufferLock = new();

    public event Action<NotificationPayload>? NotificationReceived;
    public event Action<string>? LogMessage;

    public bool IsConnected => _device?.ConnectionStatus == BluetoothConnectionStatus.Connected;

    public void Start()
    {
        if (_cts is not null) return;
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => ConnectLoopAsync(_cts.Token));
    }

    public Task RescanNowAsync() => TryConnectToPairedIphoneAsync();

    public void Stop()
    {
        _cts?.Cancel();
        _cts = null;
        CleanupDevice();
    }

    private async Task ConnectLoopAsync(CancellationToken ct)
    {
        LogMessage?.Invoke("iOS Bluetooth ANCS 待機を開始しました（ペアリング済みiPhoneを検索中...）");
        while (!ct.IsCancellationRequested)
        {
            if (_device is null || !IsConnected)
            {
                await TryConnectToPairedIphoneAsync();
            }
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task TryConnectToPairedIphoneAsync()
    {
        try
        {
            // 1. ANCSサービスUUIDを持つGATTデバイスを直接検索
            var ancsSelector = GattDeviceService.GetDeviceSelectorFromUuid(AncsServiceUuid);
            var ancsServices = await DeviceInformation.FindAllAsync(ancsSelector);
            LogMessage?.Invoke($"[ANCS検索] 直接一致: {ancsServices.Count}件");
            foreach (var svcInfo in ancsServices)
            {
                var service = await GattDeviceService.FromIdAsync(svcInfo.Id);
                if (service is null) continue;

                if (await SubscribeServiceAsync(service, svcInfo.Name))
                {
                    return;
                }
            }

            // 2. フォールバック: ペアリング済みBLEデバイスから検索
            var selector = BluetoothLEDevice.GetDeviceSelectorFromPairingState(true);
            var devices = await DeviceInformation.FindAllAsync(selector);
            LogMessage?.Invoke($"[ANCS検索] ペアリング済みBLE: {devices.Count}件");
            foreach (var info in devices)
            {
                var ble = await BluetoothLEDevice.FromIdAsync(info.Id);
                if (ble is null) continue;

                var gattResult = await ble.GetGattServicesForUuidAsync(AncsServiceUuid, BluetoothCacheMode.Uncached);
                LogMessage?.Invoke($"[ANCS検索] {ble.Name}: Status={gattResult.Status}, Services={gattResult.Services.Count}");
                if (gattResult.Status != GattCommunicationStatus.Success || gattResult.Services.Count == 0)
                {
                    ble.Dispose();
                    continue;
                }

                _device = ble;
                if (await SubscribeServiceAsync(gattResult.Services[0], ble.Name))
                {
                    return;
                }
                ble.Dispose();
                _device = null;
            }
        }
        catch (Exception ex)
        {
            LogMessage?.Invoke($"iOS ANCS 接続待機中: {ex.Message}");
        }
    }

    private async Task<bool> SubscribeServiceAsync(GattDeviceService service, string deviceName)
    {
        var nsRes = await service.GetCharacteristicsForUuidAsync(NotificationSourceUuid);
        var cpRes = await service.GetCharacteristicsForUuidAsync(ControlPointUuid);
        var dsRes = await service.GetCharacteristicsForUuidAsync(DataSourceUuid);

        if (nsRes.Characteristics.Count == 0 || cpRes.Characteristics.Count == 0 || dsRes.Characteristics.Count == 0)
        {
            return false;
        }

        _notificationSource = nsRes.Characteristics[0];
        _controlPoint = cpRes.Characteristics[0];
        _dataSource = dsRes.Characteristics[0];

        _dataSource.ValueChanged += OnDataSourceValueChanged;
        await _dataSource.WriteClientCharacteristicConfigurationDescriptorAsync(
            GattClientCharacteristicConfigurationDescriptorValue.Notify);

        _notificationSource.ValueChanged += OnNotificationSourceValueChanged;
        await _notificationSource.WriteClientCharacteristicConfigurationDescriptorAsync(
            GattClientCharacteristicConfigurationDescriptorValue.Notify);

        LogMessage?.Invoke($"iOS ANCS 接続完了: {deviceName}");
        return true;
    }

    private async void OnNotificationSourceValueChanged(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        var data = args.CharacteristicValue.ToArray();
        if (data.Length < 8) return;

        byte eventId = data[0]; // 0 = Added
        if (eventId != 0 || _controlPoint is null) return;

        // GetNotificationAttributes: CommandID(0), NotificationUID(4B), AppID(0), Title(1, max 64), Message(3, max 256)
        var cmd = new byte[]
        {
            0x00,
            data[4], data[5], data[6], data[7],
            0x00,
            0x01, 0x40, 0x00,
            0x03, 0x00, 0x01
        };

        try
        {
            await _controlPoint.WriteValueAsync(cmd.AsBuffer());
        }
        catch { /* ignore */ }
    }

    private void OnDataSourceValueChanged(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        var chunk = args.CharacteristicValue.ToArray();
        lock (_bufferLock)
        {
            _dataBuffer.AddRange(chunk);
            TryParseAttributes();
        }
    }

    private void TryParseAttributes()
    {
        // 最小ヘッダ: CommandID(1) + UID(4) = 5 bytes
        if (_dataBuffer.Count < 5 || _dataBuffer[0] != 0x00)
        {
            _dataBuffer.Clear();
            return;
        }

        int pos = 5;
        string appId = "iOS";
        string title = "";
        string message = "";

        for (int i = 0; i < 3; i++)
        {
            if (pos + 3 > _dataBuffer.Count) return; // まだチャンクが足りない
            byte attrId = _dataBuffer[pos++];
            int len = _dataBuffer[pos] | (_dataBuffer[pos + 1] << 8);
            pos += 2;
            if (pos + len > _dataBuffer.Count) return; // まだチャンクが足りない

            var val = Encoding.UTF8.GetString(_dataBuffer.Skip(pos).Take(len).ToArray());
            pos += len;

            switch (attrId)
            {
                case 0x00: appId = val; break;
                case 0x01: title = val; break;
                case 0x03: message = val; break;
            }
        }

        _dataBuffer.RemoveRange(0, pos);
        var appName = appId.Split('.').LastOrDefault() ?? appId;
        NotificationReceived?.Invoke(new NotificationPayload(
            AppName: appName,
            PackageName: appId,
            Title: title,
            Text: message,
            Timestamp: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        ));
    }

    private void CleanupDevice()
    {
        if (_notificationSource is not null) _notificationSource.ValueChanged -= OnNotificationSourceValueChanged;
        if (_dataSource is not null) _dataSource.ValueChanged -= OnDataSourceValueChanged;
        _device?.Dispose();
        _device = null;
    }

    public void Dispose()
    {
        Stop();
        GC.SuppressFinalize(this);
    }
}
