import Foundation
import CryptoKit

struct EncryptedPayload: Codable {
    let iv: String
    let ciphertext: String
    let tag: String
}

enum CryptoHelper {
    static func encryptToJson(plaintext: String, keyBase64: String) throws -> Data {
        guard let keyData = Data(base64Encoded: keyBase64),
              let plainData = plaintext.data(using: .utf8) else {
            throw NSError(domain: "CryptoHelper", code: -1, userInfo: [NSLocalizedDescriptionKey: "Invalid key or text"])
        }

        let key = SymmetricKey(data: keyData)
        let sealedBox = try AES.GCM.seal(plainData, using: key)

        let payload = EncryptedPayload(
            iv: sealedBox.nonce.withUnsafeBytes { Data($0).base64EncodedString() },
            ciphertext: sealedBox.ciphertext.base64EncodedString(),
            tag: sealedBox.tag.base64EncodedString()
        )
        return try JSONEncoder().encode(payload)
    }
}
