package com.oxe.iptvplayer

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.widget.Toast

/** Abre o trailer no YouTube (app do YouTube, da TV ou navegador). */
object Trailer {

    /** O Xtream manda só o código do vídeo ou o link inteiro do YouTube. */
    fun youtubeId(raw: String): String {
        val s = raw.trim()
        return when {
            "v=" in s -> s.substringAfter("v=").substringBefore("&")
            "youtu.be/" in s -> s.substringAfter("youtu.be/").substringBefore("?")
            "/embed/" in s -> s.substringAfter("/embed/").substringBefore("?")
            else -> s
        }
    }

    fun open(ctx: Context, raw: String) {
        val id = youtubeId(raw)
        val tries = listOf(
            Intent(Intent.ACTION_VIEW, Uri.parse("https://www.youtube.com/watch?v=$id")),
            Intent(Intent.ACTION_VIEW, Uri.parse("vnd.youtube:$id"))
        )
        for (i in tries) {
            try {
                ctx.startActivity(i)
                return
            } catch (e: Exception) { /* tenta o próximo */ }
        }
        Toast.makeText(ctx, R.string.trailer_no_app, Toast.LENGTH_LONG).show()
    }
}
