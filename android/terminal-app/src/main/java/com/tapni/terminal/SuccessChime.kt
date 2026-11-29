package com.tapni.terminal

import android.media.AudioAttributes
import android.media.AudioFormat
import android.media.AudioTrack
import android.os.Handler
import android.os.Looper
import kotlin.math.PI
import kotlin.math.exp
import kotlin.math.sin

/**
 * A short, soft two-note chime (E6 then A6, bell-like) played when a hand-over succeeds. Synthesised in code, so the
 * app ships no sound file. Plays on the sonification stream and never throws: a phone without audio just stays quiet.
 */
object SuccessChime {
    private const val SAMPLE_RATE = 44_100
    private val pcm: ShortArray by lazy { synthesise() }

    fun play() {
        try {
            val track = AudioTrack.Builder()
                .setAudioAttributes(
                    AudioAttributes.Builder()
                        .setUsage(AudioAttributes.USAGE_ASSISTANCE_SONIFICATION)
                        .setContentType(AudioAttributes.CONTENT_TYPE_SONIFICATION)
                        .build(),
                )
                .setAudioFormat(
                    AudioFormat.Builder()
                        .setEncoding(AudioFormat.ENCODING_PCM_16BIT)
                        .setSampleRate(SAMPLE_RATE)
                        .setChannelMask(AudioFormat.CHANNEL_OUT_MONO)
                        .build(),
                )
                .setTransferMode(AudioTrack.MODE_STATIC)
                .setBufferSizeInBytes(pcm.size * 2)
                .build()
            track.write(pcm, 0, pcm.size)
            track.play()
            val durationMs = pcm.size * 1000L / SAMPLE_RATE
            Handler(Looper.getMainLooper()).postDelayed({ track.release() }, durationMs + 300)
        } catch (_: Exception) {
            // No audio output available; the screen still shows the result.
        }
    }

    private fun synthesise(): ShortArray {
        val notes = listOf(1318.51 to 0.0, 1760.0 to 0.12) // E6, then A6 slightly later; they ring together.
        val lengthS = 0.55
        val samples = ShortArray((SAMPLE_RATE * lengthS).toInt())
        for (i in samples.indices) {
            val t = i.toDouble() / SAMPLE_RATE
            var value = 0.0
            for ((frequency, start) in notes) {
                val local = t - start
                if (local < 0) continue
                val attack = (local / 0.006).coerceAtMost(1.0)
                val envelope = attack * exp(-local * 7.0)
                // Fundamental plus a quiet octave gives a soft bell rather than a beep.
                value += envelope * (sin(2 * PI * frequency * local) + 0.25 * sin(2 * PI * frequency * 2 * local))
            }
            samples[i] = (value * 0.32 * Short.MAX_VALUE).toInt().coerceIn(-32767, 32767).toShort()
        }
        return samples
    }
}
