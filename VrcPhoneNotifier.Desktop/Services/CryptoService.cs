using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VrcPhoneNotifier.Desktop.Services;

public record EncryptedPayload(string Iv, string Ciphertext, string Tag);

/// <summary>
/// AES-256-GCM によるエンドツーエンド暗号化・復号サービス。
/// </summary>
public static class CryptoService
{
    public static string GenerateKeyBase64()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(key);
    }

    public static EncryptedPayload Encrypt(string plaintext, string keyBase64)
    {
        var key = Convert.FromBase64String(keyBase64);
        var iv = RandomNumberGenerator.GetBytes(12);
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[16];

        using var aes = new AesGcm(key, 16);
        aes.Encrypt(iv, plainBytes, cipherBytes, tag);

        return new EncryptedPayload(
            Convert.ToBase64String(iv),
            Convert.ToBase64String(cipherBytes),
            Convert.ToBase64String(tag)
        );
    }

    public static string Decrypt(EncryptedPayload payload, string keyBase64)
    {
        var key = Convert.FromBase64String(keyBase64);
        var iv = Convert.FromBase64String(payload.Iv);
        var cipherBytes = Convert.FromBase64String(payload.Ciphertext);
        var tag = Convert.FromBase64String(payload.Tag);
        var plainBytes = new byte[cipherBytes.Length];

        using var aes = new AesGcm(key, 16);
        aes.Decrypt(iv, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
