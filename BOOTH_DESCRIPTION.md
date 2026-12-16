【iOS・Android端末 両方対応しました！】
# 【VRChat / SteamVR対応】VRC Phone Notifier（スマホ通知をVR内に表示）

VRChatをプレイ中、「スマホに届いたLINEやDiscordの通知を、HMDを外さずに確認したい！」を叶えるツールです。

## ✨ このツールの特徴
- **iOS (iPhone) / Android 両方対応！**
  - **iPhone (iOS)**: Windows 11標準の「スマートフォン連携」アプリでiPhoneとペアリングし、iPhoneの「システム通知を共有」をオンにするだけで、アプリ不要で通知をVR内に表示できます（Bluetooth ANCS対応）。
  - **Android**: 専用アプリでPCのQRコードを読み取るだけで、Wi-Fi経由で通知をVR内に表示できます。

- **追加の有料ソフト不要！これ単体で動作**
  SteamVR標準のオーバーレイ機能（OpenVR）を内蔵しているため、XSOverlayやOVR Toolkitなどの有料ソフトを持っていなくても、そのままVR内の視界右下に通知を表示できます！（※XSOverlayをお持ちの方向けの連携モードも搭載）

- **安心のAES-256-GCM暗号化＆完全ローカル通信**
  通知データは自宅Wi-Fi（またはBluetooth）経由でPCにのみ送信され、外部サーバーには一切送信されません。AndroidとのWi-Fi通信はQRコードで共有した256bit鍵でAES-256-GCM暗号化されるため、同じWi-Fi上の第三者にも盗聴されません。

- **プライバシーモード搭載**
  配信中やフレンドといる時でも安心な「本文非表示（アプリ名とタイトルのみ表示）」モードをワンクリックで切り替えられます。

- **ソースコード公開（GitHub）**
  野良APKを入れる不安をなくすため、PC版・Android版・iOS版ともに全ソースコードをGitHubで公開しています。
  https://github.com/hrnk420/VRC_Notifier

## 📦 同梱内容
- PC用アプリ（Windows 10 / 11）
- Android用アプリ（APKファイル）
- iOS用コンパニオンアプリ ソースコード（SwiftUI）
- 説明書（README.md） / ライセンス表記（THIRD-PARTY-NOTICES.txt）

## 🛠 動作環境
- **PC**: Windows 10 / 11、SteamVR（VRChat等のVRゲーム）
  - Android利用時：PCとスマホが同じWi-Fi（ローカルネットワーク）に接続されている必要があります。
  - iOS利用時：PCにBluetooth機能（内蔵またはUSBアダプタ）が必要です。
- **スマホ**: Android 8.0 以降 / iOS（iPhone）

## 💬 その他
何か不具合等ご相談がございましたら、X (https://x.com/Sonohen____ll) のDMにてお気軽にご連絡ください。

## ⚠️ ご注意事項
- 本ツールはVRChat本体を改ざんするものではなく、SteamVRの公式オーバーレイ機能を使用しているため、VRChatの利用規約に違反しません。
- 本ソフトウェアの使用によって生じた損害について、制作者は一切の責任を負いません。

## 📜 利用規約・ライセンス
本リポジトリのソースコードは、安全性確認のための閲覧および個人利用のみ許可します。無断での再配布・改変配布・転売・商用利用は一切禁止します。
