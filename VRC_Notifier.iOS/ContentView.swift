import SwiftUI

struct ContentView: View {
    @AppStorage("endpoint_url") private var endpointUrl = ""
    @AppStorage("auth_token") private var authToken = ""
    @AppStorage("encryption_key") private var encryptionKey = ""
    @State private var statusMessage = "PCとBluetoothペアリングするとiPhoneの通知が自動でVR内に届きます"

    var body: some View {
        NavigationView {
            Form {
                Section(header: Text("iOS 通知連携 (Bluetooth ANCS)")) {
                    Text("1. iPhoneの「設定 > Bluetooth」からPCとペアリングしてください。")
                        .font(.subheadline)
                    Text("2. ペアリング後、PCアプリが自動で通知を受信してVR内に表示します。")
                        .font(.subheadline)
                }

                Section(header: Text("Wi-Fi 暗号化テスト送信 (AES-256-GCM)")) {
                    TextField("PC Endpoint URL", text: $endpointUrl)
                        .autocapitalization(.none)
                    TextField("Auth Token", text: $authToken)
                        .autocapitalization(.none)
                    TextField("Encryption Key (Base64)", text: $encryptionKey)
                        .autocapitalization(.none)

                    Button("PCへテスト通知を送信") {
                        sendTestNotification()
                    }
                    .disabled(endpointUrl.isEmpty || encryptionKey.isEmpty)
                }

                Section(header: Text("ステータス")) {
                    Text(statusMessage)
                        .font(.footnote)
                        .foregroundColor(.secondary)
                }
            }
            .navigationTitle("VRC Phone Notifier")
        }
    }

    private func sendTestNotification() {
        guard let url = URL(string: endpointUrl) else {
            statusMessage = "無効なURLです"
            return
        }

        let payload: [String: Any] = [
            "appName": "VRC Notifier iOS",
            "packageName": "com.vrcphonenotifier.ios",
            "title": "iPhoneからのテスト通知",
            "text": "AES-256-GCM暗号化通信に成功しました！",
            "timestamp": Int64(Date().timeIntervalSince1970 * 1000)
        ]

        guard let plainData = try? JSONSerialization.data(withJSONObject: payload),
              let plainText = String(data: plainData, encoding: .utf8),
              let encryptedBody = try? CryptoHelper.encryptToJson(plaintext: plainText, keyBase64: encryptionKey) else {
            statusMessage = "暗号化に失敗しました"
            return
        }

        var request = URLRequest(url: url)
        request.httpMethod = "POST"
        request.setValue("application/json; charset=UTF-8", forHTTPHeaderField: "Content-Type")
        if !authToken.isEmpty {
            request.setValue(authToken, forHTTPHeaderField: "X-Auth-Token")
        }
        request.httpBody = encryptedBody

        URLSession.shared.dataTask(with: request) { _, response, error in
            DispatchQueue.main.async {
                if let error = error {
                    statusMessage = "接続エラー: \(error.localizedDescription)"
                } else if let http = response as? HTTPURLResponse, http.statusCode == 200 {
                    statusMessage = "✅ テスト送信成功！VR内を確認してください"
                } else {
                    statusMessage = "送信エラー"
                }
            }
        }.resume()
    }
}
