package com.oxe.iptvplayer

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.ImageView
import android.widget.TextView
import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.isVisible
import androidx.lifecycle.lifecycleScope
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import android.os.Handler
import android.os.Looper
import android.widget.Toast
import coil.load
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class HomeActivity : AppCompatActivity() {

    private class Tile(
        val type: ContentType,
        val viewId: Int,
        @StringRes val label: Int,
        @DrawableRes val icon: Int,
        @DrawableRes val wallpaper: Int
    )

    private val tiles = listOf(
        Tile(ContentType.LIVE, R.id.tile_live, R.string.live, R.drawable.ic_live_tv, R.drawable.art_live),
        Tile(ContentType.MOVIE, R.id.tile_movies, R.string.movies, R.drawable.ic_movie, R.drawable.art_movies),
        Tile(ContentType.SERIES, R.id.tile_series, R.string.series, R.drawable.ic_series, R.drawable.art_series)
    )

    private val continueAdapter = ContinueAdapter(
        onClick = { item ->
            Repository.playQueue = listOf(PlayItem(item.title, item.url, item.image))
            startActivity(PlayerActivity.intent(this, 0, live = false))
        },
        onLongClick = { item ->
            WatchProgress.remove(this, item.url)
            Toast.makeText(this, R.string.continue_removed, Toast.LENGTH_SHORT).show()
            showContinue()
        }
    )

    // Confere de 30 em 30 minutos se está na hora de atualizar sozinho
    private val autoHandler = Handler(Looper.getMainLooper())
    private val autoCheck = object : Runnable {
        override fun run() {
            autoRefreshIfDue()
            autoHandler.postDelayed(this, 30 * 60_000L)
        }
    }

    private val posterIds = listOf(
        R.id.poster1, R.id.poster2, R.id.poster3, R.id.poster4, R.id.poster5, R.id.poster6
    )

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        if (!Repository.ensure(this)) {
            WelcomeActivity.restart(this)
            finish()
            return
        }
        setContentView(R.layout.activity_home)

        findViewById<TextView>(R.id.account_name).text = Repository.account?.name.orEmpty()

        tiles.forEach { t ->
            val tile = findViewById<View>(t.viewId)
            tile.clipToOutline = true
            tile.focusZoom(1.04f)
            tile.findViewById<ImageView>(R.id.tile_image).setImageResource(t.wallpaper)
            tile.findViewById<ImageView>(R.id.tile_icon).setImageResource(t.icon)
            tile.findViewById<TextView>(R.id.tile_label).setText(t.label)
            tile.setOnClickListener { BrowseActivity.start(this, t.type) }
        }

        findViewById<View>(R.id.refresh_button).setOnClickListener {
            Repository.refresh()
            loadTiles()
        }
        findViewById<View>(R.id.fav_bar).apply {
            focusZoom(1.02f)
            setOnClickListener { BrowseActivity.startFavorites(this@HomeActivity) }
        }
        findViewById<View>(R.id.settings_button).setOnClickListener {
            startActivity(Intent(this, SettingsActivity::class.java))
        }

        findViewById<RecyclerView>(R.id.continue_list).apply {
            layoutManager = LinearLayoutManager(this@HomeActivity, RecyclerView.HORIZONTAL, false)
            adapter = continueAdapter
        }

        loadTiles()
        Prefs.markRefreshed(this)
        loadExpiry()
        findViewById<View>(R.id.tile_live).requestFocus()
        Updater.check(this)
    }

    override fun onResume() {
        super.onResume()
        Updater.resume(this)
        if (BuildConfig.PRO) {
            // Teste acabou (ou aparelho bloqueado)? Volta para a tela de ativação.
            if (!License.allowedOffline(this)) {
                LicenseActivity.lock(this)
                finish()
                return
            }
            // Confere a licença no servidor em segundo plano
            lifecycleScope.launch {
                val s = withContext(Dispatchers.IO) { runCatching { License.check(this@HomeActivity) }.getOrNull() }
                if (s != null && !s.allowed) {
                    LicenseActivity.lock(this@HomeActivity)
                    finish()
                }
            }
        }
        showContinue()
        autoHandler.removeCallbacks(autoCheck)
        autoHandler.post(autoCheck)
        findViewById<TextView>(R.id.fav_count)?.text =
            getString(R.string.items_count, FavoritesStore.count(this))
    }

    override fun onPause() {
        super.onPause()
        autoHandler.removeCallbacks(autoCheck)
    }

    private fun showContinue() {
        val list = WatchProgress.list(this)
        continueAdapter.submit(list)
        findViewById<View>(R.id.continue_section)?.isVisible = list.isNotEmpty()
    }

    /** Atualização automática de listas, categorias e programação. */
    private fun autoRefreshIfDue() {
        if (!Prefs.refreshDue(this)) return
        Repository.refresh()
        Prefs.markRefreshed(this)
        loadTiles()
        Toast.makeText(this, R.string.auto_updated, Toast.LENGTH_SHORT).show()
    }

    private fun loadTiles() {
        tiles.forEach { t ->
            val tile = findViewById<View>(t.viewId)
            val count = tile.findViewById<TextView>(R.id.tile_count)
            count.setText(R.string.loading_short)
            lifecycleScope.launch {
                try {
                    val catalog = withContext(Dispatchers.IO) { Repository.catalog(t.type) }
                    count.text = getString(R.string.items_count, catalog.entries.size)
                    if (t.type != ContentType.LIVE) showPosters(tile, catalog)
                } catch (e: Exception) {
                    count.setText(R.string.load_failed)
                }
            }
        }
    }

    /** Usa os pôsteres da própria lista como papel de parede do bloco. */
    private fun showPosters(tile: View, catalog: Catalog) {
        val images = catalog.entries.asSequence()
            .take(400)
            .mapNotNull { it.image }
            .toList()
            .shuffled()
            .take(posterIds.size)
        val container = tile.findViewById<View>(R.id.tile_posters)
        if (images.size < posterIds.size) {
            container.isVisible = false
            return
        }
        posterIds.forEachIndexed { i, id ->
            tile.findViewById<ImageView>(id).load(images[i]) {
                placeholder(R.drawable.ph_poster)
                error(R.drawable.ph_poster)
                crossfade(true)
            }
        }
        container.alpha = 0f
        container.isVisible = true
        container.animate().alpha(1f).setDuration(600).start()
    }

    private fun loadExpiry() {
        if (Repository.account?.kind != Account.Kind.XTREAM) return
        val view = findViewById<TextView>(R.id.expiry_text)
        lifecycleScope.launch {
            val st = withContext(Dispatchers.IO) { Repository.accountStatus() } ?: return@launch
            val date = st.expiresAt?.let { dateFormat.format(java.util.Date(it)) }
            val days = st.daysLeft()
            when {
                st.isExpired -> {
                    view.text = if (date != null) getString(R.string.expiry_expired_short, date)
                                else getString(R.string.expiry_expired_title)
                    view.setTextColor(0xFFFF5252.toInt())
                    view.isVisible = true
                    showExpiryDialog(
                        getString(R.string.expiry_expired_title),
                        if (date != null) getString(R.string.expiry_expired_msg, date)
                        else getString(R.string.expiry_expired_msg_nodate)
                    )
                }
                date != null && days != null && days <= EXPIRY_WARN_DAYS -> {
                    view.text = getString(R.string.expiry, date)
                    view.setTextColor(0xFFFFA726.toInt())
                    view.isVisible = true
                    // Avisa uma vez por dia para não incomodar
                    val prefs = getSharedPreferences("oxe", MODE_PRIVATE)
                    val key = "expiry_warned_" + (Repository.account?.id ?: "")
                    val today = System.currentTimeMillis() / 86_400_000L
                    if (prefs.getLong(key, -1) != today) {
                        prefs.edit().putLong(key, today).apply()
                        val msg = when (days) {
                            0L -> getString(R.string.expiry_soon_today, date)
                            1L -> getString(R.string.expiry_soon_tomorrow, date)
                            else -> getString(R.string.expiry_soon_days, days, date)
                        }
                        showExpiryDialog(getString(R.string.expiry_soon_title), msg)
                    }
                }
                date != null -> {
                    view.text = getString(R.string.expiry, date)
                    view.isVisible = true
                }
            }
        }
    }

    private fun showExpiryDialog(title: String, message: String) {
        if (isFinishing || isDestroyed) return
        androidx.appcompat.app.AlertDialog.Builder(this)
            .setTitle(title)
            .setMessage(message)
            .setPositiveButton(R.string.expiry_ok, null)
            .show()
    }

    companion object {
        /** Quantos dias antes de vencer começa a avisar. */
        private const val EXPIRY_WARN_DAYS = 3L
        private val dateFormat = java.text.SimpleDateFormat("dd/MM/yyyy", java.util.Locale("pt", "BR"))
    }
}
