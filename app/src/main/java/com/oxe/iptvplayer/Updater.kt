package com.oxe.iptvplayer

import android.app.Activity
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.provider.Settings
import android.view.Gravity
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.FileProvider
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.File
import java.net.HttpURLConnection
import java.net.URL

/**
 * Atualização do próprio aplicativo.
 * O GitHub publica a versão mais nova em uma "release" fixa (oxe-latest) com um version.json.
 * Ao abrir a tela inicial, o app confere; se houver versão nova, oferece baixar e instalar.
 */
object Updater {
    private const val BASE = "https://github.com/ademiltonf/QA-Testes/releases/download/oxe-latest/"
    private var checked = false
    private var pendingApk: File? = null

    private class Release(val code: Int, val name: String, val url: String, val notes: String)

    /** Confere uma vez por abertura do app. */
    fun check(act: AppCompatActivity) {
        if (checked) return
        checked = true
        act.lifecycleScope.launch {
            val rel = withContext(Dispatchers.IO) { runCatching { fetch() }.getOrNull() } ?: return@launch
            if (rel.code <= BuildConfig.VERSION_CODE || act.isFinishing) return@launch
            AlertDialog.Builder(act)
                .setTitle("Nova versão disponível")
                .setMessage("Versão ${rel.name} já está disponível.\n\n${rel.notes}".trim())
                .setPositiveButton("Atualizar") { _, _ -> download(act, rel) }
                .setNegativeButton("Depois", null)
                .show()
        }
    }

    /** Chamado no onResume: se o usuário foi liberar a permissão de instalar, continua a instalação. */
    fun resume(act: Activity) {
        val apk = pendingApk ?: return
        if (canInstall(act)) {
            pendingApk = null
            install(act, apk)
        }
    }

    private fun fetch(): Release? {
        val conn = (URL(BASE + "version.json?t=" + System.currentTimeMillis()).openConnection() as HttpURLConnection).apply {
            connectTimeout = 10_000
            readTimeout = 10_000
            instanceFollowRedirects = true
        }
        try {
            if (conn.responseCode != 200) return null
            val root = JSONObject(conn.inputStream.bufferedReader().readText())
            val o = root.optJSONObject(if (BuildConfig.PRO) "pro" else "player") ?: return null
            return Release(
                o.optInt("code"),
                o.optString("name"),
                BASE + o.optString("file"),
                root.optString("notes")
            )
        } finally {
            conn.disconnect()
        }
    }

    private fun download(act: AppCompatActivity, rel: Release) {
        val bar = ProgressBar(act, null, android.R.attr.progressBarStyleHorizontal).apply { max = 100 }
        val label = TextView(act).apply { text = "Baixando… 0%"; gravity = Gravity.CENTER }
        val box = LinearLayout(act).apply {
            orientation = LinearLayout.VERTICAL
            val p = (24 * resources.displayMetrics.density).toInt()
            setPadding(p, p, p, p / 2)
            addView(bar)
            addView(label)
        }
        val dialog = AlertDialog.Builder(act)
            .setTitle("Atualizando para ${rel.name}")
            .setView(box)
            .setCancelable(false)
            .show()

        act.lifecycleScope.launch {
            val file = withContext(Dispatchers.IO) {
                runCatching {
                    // Android antigo (até 6) não lê arquivos privados do app na instalação
                    val base = if (Build.VERSION.SDK_INT < 24) act.externalCacheDir ?: act.cacheDir else act.cacheDir
                    val dir = File(base, "update").apply { mkdirs() }
                    val out = File(dir, "atualizacao.apk")
                    val conn = (URL(rel.url).openConnection() as HttpURLConnection).apply {
                        connectTimeout = 15_000
                        readTimeout = 30_000
                        instanceFollowRedirects = true
                    }
                    val total = conn.contentLength.toLong()
                    conn.inputStream.use { input ->
                        out.outputStream().use { output ->
                            val buf = ByteArray(64 * 1024)
                            var done = 0L
                            var last = -1
                            while (true) {
                                val n = input.read(buf)
                                if (n < 0) break
                                output.write(buf, 0, n)
                                done += n
                                if (total > 0) {
                                    val pct = (done * 100 / total).toInt()
                                    if (pct != last) {
                                        last = pct
                                        withContext(Dispatchers.Main) {
                                            bar.progress = pct
                                            label.text = "Baixando… $pct%"
                                        }
                                    }
                                }
                            }
                        }
                    }
                    conn.disconnect()
                    out
                }.getOrNull()
            }
            runCatching { dialog.dismiss() }
            if (file == null || file.length() < 100_000) {
                Toast.makeText(act, "Não foi possível baixar a atualização. Tente de novo mais tarde.", Toast.LENGTH_LONG).show()
                checked = false
                return@launch
            }
            if (canInstall(act)) install(act, file)
            else {
                // Android 8+: precisa liberar "instalar apps desconhecidos" para este app (só uma vez)
                pendingApk = file
                Toast.makeText(act, "Permita instalar atualizações e volte para o app", Toast.LENGTH_LONG).show()
                runCatching {
                    act.startActivity(
                        Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + act.packageName))
                    )
                }.onFailure { pendingApk = null; install(act, file) }
            }
        }
    }

    private fun canInstall(act: Activity): Boolean =
        Build.VERSION.SDK_INT < 26 || act.packageManager.canRequestPackageInstalls()

    private fun install(act: Activity, file: File) {
        val uri = if (Build.VERSION.SDK_INT < 24) Uri.fromFile(file)
        else FileProvider.getUriForFile(act, act.packageName + ".files", file)
        val intent = Intent(Intent.ACTION_VIEW)
            .setDataAndType(uri, "application/vnd.android.package-archive")
            .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
        runCatching { act.startActivity(intent) }
            .onFailure { Toast.makeText(act, "Não foi possível abrir o instalador.", Toast.LENGTH_LONG).show() }
    }
}
