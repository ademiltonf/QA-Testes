package com.oxe.iptvplayer

import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.Button
import android.widget.ImageView
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.isVisible
import androidx.lifecycle.lifecycleScope
import coil.load
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** Detalhes do filme antes do play: sinopse, ano, nota, elenco, trailer. */
class MovieDetailActivity : AppCompatActivity() {

    companion object {
        private var pending: Entry? = null

        fun start(ctx: Context, movie: Entry) {
            pending = movie
            ctx.startActivity(Intent(ctx, MovieDetailActivity::class.java))
        }
    }

    private lateinit var movie: Entry
    private lateinit var playButton: Button
    private lateinit var restartButton: Button
    private lateinit var trailerButton: Button
    private lateinit var favButton: Button

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val m = pending
        if (!Repository.ensure(this) || m == null) {
            finish()
            return
        }
        movie = m
        setContentView(R.layout.activity_movie_detail)

        findViewById<View>(R.id.back_button).setOnClickListener { finish() }
        findViewById<TextView>(R.id.detail_title).text = movie.name
        findViewById<ImageView>(R.id.detail_poster).apply {
            clipToOutline = true
            load(movie.image) {
                placeholder(R.drawable.ph_poster)
                error(R.drawable.ph_poster)
                fallback(R.drawable.ph_poster)
            }
        }

        playButton = findViewById(R.id.play_button)
        restartButton = findViewById(R.id.restart_button)
        trailerButton = findViewById(R.id.trailer_button)
        favButton = findViewById(R.id.fav_button)
        listOf(playButton, restartButton, trailerButton, favButton).forEach { it.focusZoom(1.05f) }

        playButton.setOnClickListener { play() }
        restartButton.setOnClickListener {
            WatchProgress.remove(this, movie.url.orEmpty())
            play()
        }
        favButton.setOnClickListener {
            val added = FavoritesStore.toggle(this, movie)
            Toast.makeText(this, if (added) R.string.fav_added else R.string.fav_removed, Toast.LENGTH_SHORT).show()
            paintFav()
        }

        loadInfo()
        playButton.requestFocus()
    }

    override fun onResume() {
        super.onResume()
        paintPlay()
        paintFav()
    }

    private fun paintPlay() {
        val progress = WatchProgress.get(this, movie.url.orEmpty())
        if (progress != null) {
            playButton.text = getString(R.string.detail_resume, WatchProgress.formatTime(progress.position))
            restartButton.isVisible = true
        } else {
            playButton.setText(R.string.detail_play)
            restartButton.isVisible = false
        }
    }

    private fun paintFav() {
        val fav = FavoritesStore.isFavorite(this, movie)
        favButton.setCompoundDrawablesWithIntrinsicBounds(
            if (fav) R.drawable.ic_star else R.drawable.ic_star_border, 0, 0, 0
        )
        favButton.setText(if (fav) R.string.detail_favorited else R.string.favorite)
    }

    private fun loadInfo() {
        val progress = findViewById<ProgressBar>(R.id.detail_progress)
        val plot = findViewById<TextView>(R.id.detail_plot)
        progress.isVisible = true
        lifecycleScope.launch {
            val info = withContext(Dispatchers.IO) { Repository.movieInfo(movie) }
            progress.isVisible = false
            showInfo(info)
            if (info?.plot == null) plot.setText(R.string.detail_no_plot)
        }
    }

    private fun showInfo(info: MediaInfo?) {
        val meta = listOfNotNull(
            info?.year,
            info?.duration,
            info?.genre,
            info?.rating?.let { "★ $it" }
        ).joinToString("  ·  ")
        findViewById<TextView>(R.id.detail_meta).apply {
            text = meta
            isVisible = meta.isNotEmpty()
        }
        findViewById<TextView>(R.id.detail_plot).text = info?.plot.orEmpty()
        val credits = listOfNotNull(
            info?.director?.let { getString(R.string.detail_director, it) },
            info?.cast?.let { getString(R.string.detail_cast, it) }
        ).joinToString("\n")
        findViewById<TextView>(R.id.detail_credits).apply {
            text = credits
            isVisible = credits.isNotEmpty()
        }

        // Imagem de fundo: a do filme, ou a própria capa
        val backdrop = info?.backdrop ?: info?.poster ?: movie.image
        findViewById<ImageView>(R.id.detail_backdrop).load(backdrop) { crossfade(true) }
        if (movie.image == null && info?.poster != null) {
            findViewById<ImageView>(R.id.detail_poster).load(info.poster)
        }

        val trailer = info?.trailer
        trailerButton.isVisible = trailer != null
        if (trailer != null) trailerButton.setOnClickListener { Trailer.open(this, trailer) }
    }

    private fun play() {
        Repository.playQueue = listOf(PlayItem(movie.name, movie.url.orEmpty(), movie.image, movie))
        startActivity(PlayerActivity.intent(this, 0, live = false))
    }
}
