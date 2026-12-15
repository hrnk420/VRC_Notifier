using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using VrcPhoneNotifier.Desktop.Models;

namespace VrcPhoneNotifier.Desktop.Services;

/// <summary>
/// ローカルネットワーク上のAndroidアプリからHTTP POSTで通知を受信するサービス。
/// 管理者権限不要で外部IPからの接続を受け付けるため TcpListener を使用する。
/// </summary>
public class HttpReceiverService : IDisposable
{
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public event Action<NotificationPayload>? NotificationReceived;
    public event Action<string>? LogMessage;

    public bool IsRunning { get; private set; }

    public void Start(int port, string expectedToken, string encryptionKey)
    {
        if (IsRunning) return;

        _cts = new CancellationTokenSource();
        _listener = new TcpListener(IPAddress.Any, port);
        _listener.Start();
        IsRunning = true;
        LogMessage?.Invoke($"HTTP受信サーバーを開始しました (Port: {port}, AES-256-GCM暗号化有効)");
        _ = Task.Run(() => ListenLoopAsync(expectedToken, encryptionKey, _cts.Token));
    }

    public void Stop()
    {
        IsRunning = false;
        _cts?.Cancel();
        _listener?.Stop();
        _listener = null;
        LogMessage?.Invoke("HTTP受信サーバーを停止しました。");
    }

    private async Task ListenLoopAsync(string expectedToken, string encryptionKey, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener is not null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(ct);
                _ = Task.Run(() => HandleClientAsync(client, expectedToken, encryptionKey, ct), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, string expectedToken, string encryptionKey, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);

                var requestLine = await reader.ReadLineAsync(ct);
                if (string.IsNullOrWhiteSpace(requestLine)) return;

                var parts = requestLine.Split(' ');
                if (parts.Length < 2)
                {
                    await WriteResponseAsync(stream, 400, "{\"error\":\"bad request\"}");
                    return;
                }

                var method = parts[0];
                var path = parts[1].Split('?')[0];

                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string? line;
                while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync(ct)))
                {
                    var idx = line.IndexOf(':');
                    if (idx > 0)
                    {
                        headers[line[..idx].Trim()] = line[(idx + 1)..].Trim();
                    }
                }

                if (method != "POST" || path != "/notify")
                {
                    await WriteResponseAsync(stream, 404, "{\"error\":\"not found\"}");
                    return;
                }

                headers.TryGetValue("X-Auth-Token", out var token);
                if (!string.IsNullOrEmpty(expectedToken) && token != expectedToken)
                {
                    LogMessage?.Invoke("認証トークン不一致のリクエストを拒否しました。");
                    await WriteResponseAsync(stream, 401, "{\"error\":\"unauthorized\"}");
                    return;
                }

                int contentLength = 0;
                if (headers.TryGetValue("Content-Length", out var clStr))
                {
                    int.TryParse(clStr, out contentLength);
                }

                // UTF-8マルチバイト文字で文字数 < Content-Length(バイト数)になるため、
                // 残りのレスポンスが来るまでブロックしないよう利用可能な分だけ読み取るか、
                // 1文字ずつ読んでタイムアウトで抜けるのではなく、短時間タイムアウトで読み切る
                using var readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                readCts.CancelAfter(TimeSpan.FromSeconds(2));
                var sb = new StringBuilder();
                var charBuf = new char[4096];
                try
                {
                    while (Encoding.UTF8.GetByteCount(sb.ToString()) < contentLength)
                    {
                        int read = await reader.ReadAsync(charBuf, 0, charBuf.Length);
                        if (read == 0) break;
                        sb.Append(charBuf, 0, read);
                    }
                }
                catch (OperationCanceledException) { /* 読み取り完了 */ }

                var body = sb.ToString();
                var encrypted = JsonSerializer.Deserialize<EncryptedPayload>(body, _jsonOptions);
                if (encrypted is null || string.IsNullOrEmpty(encrypted.Ciphertext))
                {
                    await WriteResponseAsync(stream, 400, "{\"error\":\"encrypted payload required\"}");
                    return;
                }

                string decryptedJson;
                try
                {
                    decryptedJson = CryptoService.Decrypt(encrypted, encryptionKey);
                }
                catch
                {
                    LogMessage?.Invoke("暗号化データの復号に失敗しました（鍵不一致または改ざん）。");
                    await WriteResponseAsync(stream, 401, "{\"error\":\"decryption failed\"}");
                    return;
                }

                var payload = JsonSerializer.Deserialize<NotificationPayload>(decryptedJson, _jsonOptions);
                if (payload is null)
                {
                    await WriteResponseAsync(stream, 400, "{\"error\":\"invalid json\"}");
                    return;
                }

                NotificationReceived?.Invoke(payload);
                await WriteResponseAsync(stream, 200, "{\"status\":\"ok\"}");
            }
            catch (Exception ex)
            {
                LogMessage?.Invoke($"リクエスト処理エラー: {ex.Message}");
            }
        }
    }

    private static async Task WriteResponseAsync(NetworkStream stream, int statusCode, string jsonBody)
    {
        var statusText = statusCode switch
        {
            200 => "OK",
            400 => "Bad Request",
            401 => "Unauthorized",
            404 => "Not Found",
            _ => "Internal Server Error"
        };
        var bodyBytes = Encoding.UTF8.GetBytes(jsonBody);
        var header = $"HTTP/1.1 {statusCode} {statusText}\r\nContent-Type: application/json\r\nContent-Length: {bodyBytes.Length}\r\nConnection: close\r\n\r\n";
        var headerBytes = Encoding.UTF8.GetBytes(header);
        await stream.WriteAsync(headerBytes);
        await stream.WriteAsync(bodyBytes);
        await stream.FlushAsync();
    }

    public void Dispose()
    {
        Stop();
        GC.SuppressFinalize(this);
    }
}
