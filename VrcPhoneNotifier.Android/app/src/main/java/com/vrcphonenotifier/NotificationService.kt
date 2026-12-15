package com.vrcphonenotifier

import android.app.Notification
import android.content.Context
import android.service.notification.NotificationListenerService
import android.service.notification.StatusBarNotification
import org.json.JSONObject
import java.io.OutputStreamWriter
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.Executors

class NotificationService : NotificationListenerService() {

    private val executor = Executors.newSingleThreadExecutor()

    override fun onNotificationPosted(sbn: StatusBarNotification?) {
        if (sbn == null) return
        val pkg = sbn.packageName ?: return
        if (pkg == packageName) return

        val extras = sbn.notification.extras
        val title = extras.getCharSequence(Notification.EXTRA_TITLE)?.toString() ?: ""
        val text = extras.getCharSequence(Notification.EXTRA_TEXT)?.toString() ?: ""
        if (title.isBlank() && text.isBlank()) return

        val appName = try {
            val pm = applicationContext.packageManager
            val appInfo = pm.getApplicationInfo(pkg, 0)
            pm.getApplicationLabel(appInfo).toString()
        } catch (e: Exception) {
            pkg
        }

        val prefs = getSharedPreferences("vrc_notifier_prefs", Context.MODE_PRIVATE)
        val endpointUrl = prefs.getString("endpoint_url", "") ?: ""
        val authToken = prefs.getString("auth_token", "") ?: ""
        val encKey = prefs.getString("encryption_key", "") ?: ""
        val allowedRaw = prefs.getString("allowed_packages", "") ?: ""
        if (endpointUrl.isBlank() || encKey.isBlank()) return

        if (allowedRaw.isNotBlank()) {
            val allowedList = allowedRaw.split(",").map { it.trim() }.filter { it.isNotEmpty() }
            if (allowedList.isNotEmpty() && !allowedList.contains(pkg)) return
        }

        val plainJson = JSONObject().apply {
            put("appName", appName)
            put("packageName", pkg)
            put("title", title)
            put("text", text)
            put("timestamp", sbn.postTime)
        }.toString()

        val encryptedJson = try {
            CryptoHelper.encryptToJson(plainJson, encKey)
        } catch (_: Exception) {
            return
        }

        executor.execute {
            sendToPc(endpointUrl, authToken, encryptedJson)
        }
    }

    private fun sendToPc(endpointUrl: String, authToken: String, jsonBody: String) {
        try {
            val url = URL(endpointUrl)
            val conn = (url.openConnection() as HttpURLConnection).apply {
                requestMethod = "POST"
                connectTimeout = 3000
                readTimeout = 3000
                doOutput = true
                setRequestProperty("Content-Type", "application/json; charset=UTF-8")
                if (authToken.isNotBlank()) {
                    setRequestProperty("X-Auth-Token", authToken)
                }
            }
            OutputStreamWriter(conn.outputStream, Charsets.UTF_8).use { it.write(jsonBody) }
            conn.responseCode // trigger request
            conn.disconnect()
        } catch (_: Exception) {
            // ローカルネットワーク未接続時などは無視
        }
    }
}
