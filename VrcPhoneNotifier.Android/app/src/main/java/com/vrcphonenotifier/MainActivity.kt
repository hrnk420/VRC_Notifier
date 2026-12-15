package com.vrcphonenotifier

import android.content.Context
import android.content.Intent
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.os.Bundle
import android.provider.Settings
import android.view.View
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import org.json.JSONObject
import java.io.OutputStreamWriter
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.Executors

class MainActivity : AppCompatActivity() {

    private lateinit var urlInput: EditText
    private lateinit var tokenInput: EditText
    private lateinit var allowedPackagesInput: EditText
    private lateinit var statusBadge: TextView
    private val executor = Executors.newSingleThreadExecutor()

    private val qrLauncher = registerForActivityResult(ScanContract()) { result ->
        val contents = result.contents ?: return@registerForActivityResult
        try {
            val json = JSONObject(contents)
            val url = json.optString("url", "")
            val token = json.optString("token", "")
            val key = json.optString("key", "")
            if (url.isNotBlank() && key.isNotBlank()) {
                urlInput.setText(url)
                tokenInput.setText(token)
                saveSettings(url, token, key)
                updateStatusBadge()
                Toast.makeText(this, "QRコードから暗号化鍵と設定を読み込みました", Toast.LENGTH_SHORT).show()
            } else {
                Toast.makeText(this, "無効なQRコードです", Toast.LENGTH_SHORT).show()
            }
        } catch (e: Exception) {
            Toast.makeText(this, "QRコードの解析に失敗しました", Toast.LENGTH_SHORT).show()
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        val prefs = getSharedPreferences("vrc_notifier_prefs", Context.MODE_PRIVATE)

        val titleText = TextView(this).apply {
            text = "VRC Phone Notifier"
            textSize = 22f
            setTextColor(Color.WHITE)
            setPadding(0, 0, 0, 8)
        }

        statusBadge = TextView(this).apply {
            textSize = 13f
            setPadding(24, 12, 24, 12)
        }
        updateStatusBadge()

        val qrButton = createStyledButton("📷 QRコードを読み取る", "#89B4FA", "#1E1E2E") {
            val options = ScanOptions().apply {
                setPrompt("PCアプリのQRコードを枠内に合わせてください")
                setBeepEnabled(false)
                setOrientationLocked(false)
            }
            qrLauncher.launch(options)
        }

        val testSendButton = createStyledButton("🚀 PCへテスト送信", "#A6E3A1", "#1E1E2E") {
            val url = urlInput.text.toString().trim()
            val token = tokenInput.text.toString().trim()
            if (url.isBlank()) {
                Toast.makeText(this, "先にQRコードを読み取ってください", Toast.LENGTH_SHORT).show()
                return@createStyledButton
            }
            sendTestNotification(url, token)
        }

        val permButton = createStyledButton("🔔 通知アクセス権限を開く", "#313244", "#CDD6F4") {
            startActivity(Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS))
        }

        // 詳細設定（折りたたみ可能）
        urlInput = EditText(this).apply {
            hint = "PC Endpoint URL"
            setTextColor(Color.WHITE)
            setHintTextColor(Color.GRAY)
            setText(prefs.getString("endpoint_url", ""))
        }
        tokenInput = EditText(this).apply {
            hint = "Auth Token"
            setTextColor(Color.WHITE)
            setHintTextColor(Color.GRAY)
            setText(prefs.getString("auth_token", ""))
        }
        allowedPackagesInput = EditText(this).apply {
            hint = "許可パッケージ (空欄=全て / 例: jp.naver.line.android)"
            setTextColor(Color.WHITE)
            setHintTextColor(Color.GRAY)
            setText(prefs.getString("allowed_packages", ""))
        }
        val saveButton = createStyledButton("詳細設定を保存", "#45475A", "#CDD6F4") {
            saveSettings(urlInput.text.toString().trim(), tokenInput.text.toString().trim())
            Toast.makeText(this, "保存しました", Toast.LENGTH_SHORT).show()
        }

        val advancedContainer = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            visibility = View.GONE
            setPadding(0, 16, 0, 0)
            addView(urlInput)
            addView(tokenInput)
            addView(allowedPackagesInput)
            addView(saveButton)
        }

        val toggleAdvanced = TextView(this).apply {
            text = "▶ 詳細設定・アプリフィルタを開く"
            textSize = 14f
            setTextColor(Color.parseColor("#89B4FA"))
            setPadding(0, 24, 0, 8)
            setOnClickListener {
                if (advancedContainer.visibility == View.GONE) {
                    advancedContainer.visibility = View.VISIBLE
                    text = "▼ 詳細設定・アプリフィルタを閉じる"
                } else {
                    advancedContainer.visibility = View.GONE
                    text = "▶ 詳細設定・アプリフィルタを開く"
                }
            }
        }

        val privacyNote = TextView(this).apply {
            text = "🔒 通知データはAES-256-GCMで暗号化され、自宅Wi-Fi内のPCにのみ送信されます。外部サーバーには一切送信されません。"
            textSize = 12f
            setTextColor(Color.parseColor("#A6ADC8"))
            setPadding(0, 24, 0, 0)
        }

        val mainLayout = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.parseColor("#1E1E2E"))
            setPadding(48, 72, 48, 48)
            addView(titleText)
            addView(statusBadge)
            addView(qrButton)
            addView(testSendButton)
            addView(permButton)
            addView(toggleAdvanced)
            addView(advancedContainer)
            addView(privacyNote)
        }

        setContentView(ScrollView(this).apply {
            setBackgroundColor(Color.parseColor("#1E1E2E"))
            addView(mainLayout)
        })
    }

    private fun createStyledButton(label: String, bgHex: String, fgHex: String, onClick: () -> Unit): Button {
        return Button(this).apply {
            text = label
            setTextColor(Color.parseColor(fgHex))
            background = GradientDrawable().apply {
                setColor(Color.parseColor(bgHex))
                cornerRadius = 24f
            }
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            ).apply {
                setMargins(0, 20, 0, 0)
            }
            layoutParams = params
            setOnClickListener { onClick() }
        }
    }

    private fun updateStatusBadge() {
        val prefs = getSharedPreferences("vrc_notifier_prefs", Context.MODE_PRIVATE)
        val hasUrl = !prefs.getString("endpoint_url", "").isNullOrBlank()
        val hasKey = !prefs.getString("encryption_key", "").isNullOrBlank()
        if (hasUrl && hasKey) {
            statusBadge.text = "✅ ペアリング済み (AES-256-GCM 暗号化有効)"
            statusBadge.setTextColor(Color.parseColor("#A6E3A1"))
        } else {
            statusBadge.text = "⚠️ 未設定（PCのQRコードを読み取ってください）"
            statusBadge.setTextColor(Color.parseColor("#F9E2AF"))
        }
    }

    private fun saveSettings(url: String, token: String, key: String? = null) {
        val editor = getSharedPreferences("vrc_notifier_prefs", Context.MODE_PRIVATE)
            .edit()
            .putString("endpoint_url", url)
            .putString("auth_token", token)
            .putString("allowed_packages", allowedPackagesInput.text.toString().trim())
        if (key != null) {
            editor.putString("encryption_key", key)
        }
        editor.apply()
    }

    private fun sendTestNotification(endpointUrl: String, authToken: String) {
        val encKey = getSharedPreferences("vrc_notifier_prefs", Context.MODE_PRIVATE)
            .getString("encryption_key", "") ?: ""
        if (encKey.isBlank()) {
            Toast.makeText(this, "先にQRコードを読み取って暗号化鍵を取得してください", Toast.LENGTH_SHORT).show()
            return
        }
        val plainJson = JSONObject().apply {
            put("appName", "VRC Notifier")
            put("packageName", packageName)
            put("title", "スマホからのテスト通知")
            put("text", "AES-256-GCM暗号化通信に成功しました！")
            put("timestamp", System.currentTimeMillis())
        }.toString()
        val json = CryptoHelper.encryptToJson(plainJson, encKey)

        executor.execute {
            try {
                val conn = (URL(endpointUrl).openConnection() as HttpURLConnection).apply {
                    requestMethod = "POST"
                    connectTimeout = 3000
                    readTimeout = 3000
                    doOutput = true
                    setRequestProperty("Content-Type", "application/json; charset=UTF-8")
                    if (authToken.isNotBlank()) {
                        setRequestProperty("X-Auth-Token", authToken)
                    }
                }
                OutputStreamWriter(conn.outputStream, Charsets.UTF_8).use { it.write(json) }
                val code = conn.responseCode
                conn.disconnect()
                runOnUiThread {
                    if (code == 200) {
                        Toast.makeText(this, "テスト送信成功！VR内を確認してください", Toast.LENGTH_SHORT).show()
                    } else {
                        Toast.makeText(this, "送信エラー (HTTP $code)", Toast.LENGTH_SHORT).show()
                    }
                }
            } catch (e: Exception) {
                runOnUiThread {
                    Toast.makeText(this, "接続失敗: ${e.message}", Toast.LENGTH_LONG).show()
                }
            }
        }
    }
}
