package com.tapni.terminal

import android.app.Activity
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.nfc.NfcAdapter
import android.nfc.Tag
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.view.Gravity
import android.view.View
import android.view.WindowManager
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/**
 * The terminal screen (mvp-flow-a 9.3): one large state the client can read from a distance, the desk identity, and
 * settings folded away for the clerk. Never shows the content of a response.
 */
class MainActivity : Activity() {
    private val worker = Executors.newSingleThreadExecutor()
    private val settingsWorker = Executors.newSingleThreadExecutor()
    private val busy = AtomicBoolean(false)
    private val mainHandler = Handler(Looper.getMainLooper())
    private val adapter by lazy { NfcAdapter.getDefaultAdapter(this) }
    private val settingsStore by lazy { TerminalSettingsStore(this) }
    private val identityClient = TerminalIdentityClient()
    private val terminalTap by lazy { TerminalTap(SubmissionClient()) { runCatching { settingsStore.load() }.getOrNull() } }
    private val backToWaiting = Runnable { show(TerminalScreen.Waiting) }

    private lateinit var identity: TextView
    private lateinit var nfcState: TextView
    private lateinit var statusCard: LinearLayout
    private lateinit var statusTitle: TextView
    private lateinit var statusHint: TextView
    private lateinit var settingsPanel: LinearLayout
    private lateinit var serverInput: EditText
    private lateinit var keyInput: EditText
    private lateinit var settingsStatus: TextView

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // A desk terminal stays on while it waits for clients.
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        setContentView(buildLayout())
        show(TerminalScreen.Waiting)
        settingsWorker.execute {
            val saved = runCatching { settingsStore.load() }
            mainHandler.post {
                saved.getOrNull()?.let { serverInput.setText(it.serverUrl) }
                if (saved.getOrNull() == null) settingsPanel.visibility = View.VISIBLE
            }
            val message = saved.fold(
                onSuccess = { it?.let(identityClient::check)?.let(::identityMessage) ?: "Terminal nije podešen" },
                onFailure = { "Podešavanja nisu dostupna" },
            )
            mainHandler.post { showIdentity(message) }
        }
    }

    override fun onResume() {
        super.onResume()
        adapter?.takeIf { it.isEnabled }?.enableReaderMode(
            this,
            { tag -> onTag(tag) },
            NfcAdapter.FLAG_READER_NFC_A or NfcAdapter.FLAG_READER_SKIP_NDEF_CHECK,
            null,
        )
        nfcState.text = when {
            adapter == null -> "Ovaj uređaj nema NFC i ne može biti terminal."
            adapter?.isEnabled != true -> "NFC je isključen. Uključite ga u podešavanjima telefona."
            else -> ""
        }
        nfcState.visibility = if (nfcState.text.isEmpty()) View.GONE else View.VISIBLE
    }

    override fun onPause() {
        adapter?.disableReaderMode(this)
        super.onPause()
    }

    override fun onDestroy() {
        mainHandler.removeCallbacks(backToWaiting)
        worker.shutdownNow()
        settingsWorker.shutdownNow()
        super.onDestroy()
    }

    private fun onTag(tag: Tag) {
        if (!busy.compareAndSet(false, true)) return
        worker.execute {
            val screen = try {
                handleTag(tag, terminalTap) { progress -> mainHandler.post { show(progress) } }
            } catch (_: Exception) {
                TerminalScreen.Error(TerminalProblem.Unreadable)
            } finally {
                busy.set(false)
            }
            mainHandler.post {
                show(screen)
                if (screen is TerminalScreen.Submitted) SuccessChime.play()
            }
        }
    }

    private fun show(screen: TerminalScreen) {
        val text = TerminalTexts.of(screen)
        statusTitle.text = text.title
        statusHint.text = text.hint
        statusCard.background = rounded(toneColor(text.tone))
        mainHandler.removeCallbacks(backToWaiting)
        val isFinal = screen != TerminalScreen.Waiting && screen != TerminalScreen.Reading && screen != TerminalScreen.Sending
        if (isFinal) mainHandler.postDelayed(backToWaiting, RESULT_VISIBLE_MS)
    }

    private fun showIdentity(message: String) {
        identity.text = message
        settingsStatus.text = message
    }

    private fun identityMessage(result: IdentityResult): String = when (result) {
        is IdentityResult.Verified -> "${result.institutionName} — ${result.deskName}"
        IdentityResult.InvalidKey -> "Neispravan ključ šaltera"
        IdentityResult.Unavailable -> "Server nije dostupan"
    }

    private fun saveSettings() {
        val url = serverInput.text.toString()
        val enteredKey = keyInput.text.toString()
        keyInput.text.clear()
        settingsStatus.text = "Proveravam server…"
        settingsWorker.execute {
            val result = runCatching {
                val key = enteredKey.ifBlank { settingsStore.load()?.deskKey.orEmpty() }
                val settings = TerminalSettings(url, key)
                settingsStore.save(settings)
                identityClient.check(settings)
            }
            mainHandler.post {
                result.fold(
                    onSuccess = { showIdentity(identityMessage(it)) },
                    onFailure = { settingsStatus.text = it.message ?: "Podešavanja nisu dostupna" },
                )
            }
        }
    }

    private fun checkSettings() {
        settingsStatus.text = "Proveravam server…"
        settingsWorker.execute {
            val result = runCatching { settingsStore.load()?.let(identityClient::check) }
            mainHandler.post {
                showIdentity(
                    result.fold(
                        onSuccess = { it?.let(::identityMessage) ?: "Terminal nije podešen" },
                        onFailure = { "Podešavanja nisu dostupna" },
                    ),
                )
            }
        }
    }

    private fun buildLayout(): View {
        identity = TextView(this).apply {
            textSize = 16f
            setTextColor(getColor(R.color.muted))
        }
        nfcState = TextView(this).apply {
            textSize = 18f
            setTypeface(typeface, Typeface.BOLD)
            setTextColor(getColor(R.color.foreground))
            visibility = View.GONE
        }
        statusTitle = TextView(this).apply {
            textSize = 40f
            gravity = Gravity.CENTER
            setTypeface(typeface, Typeface.BOLD)
            setTextColor(getColor(R.color.on_tone))
        }
        statusHint = TextView(this).apply {
            textSize = 22f
            gravity = Gravity.CENTER
            setTextColor(getColor(R.color.on_tone))
            setPadding(0, dp(16), 0, 0)
        }
        statusCard = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            gravity = Gravity.CENTER
            setPadding(dp(24), dp(48), dp(24), dp(48))
            minimumHeight = dp(320)
            addView(statusTitle)
            addView(statusHint)
        }
        serverInput = EditText(this).apply {
            hint = "Adresa servera, npr. http://192.168.1.20:8080"
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_URI
            setSingleLine(true)
        }
        keyInput = EditText(this).apply {
            hint = "Ključ šaltera (prazno = zadrži postojeći)"
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD
            setSingleLine(true)
        }
        settingsStatus = TextView(this).apply { text = "Terminal nije podešen" }
        settingsPanel = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            visibility = View.GONE
            addView(serverInput)
            addView(keyInput)
            addView(Button(this@MainActivity).apply {
                text = "Sačuvaj i proveri podešavanja"
                setOnClickListener { saveSettings() }
            })
            addView(Button(this@MainActivity).apply {
                text = "Proveri vezu sa serverom"
                setOnClickListener { checkSettings() }
            })
            addView(settingsStatus)
        }
        val settingsToggle = Button(this).apply {
            text = "Podešavanja terminala"
            setOnClickListener {
                settingsPanel.visibility = if (settingsPanel.visibility == View.VISIBLE) View.GONE else View.VISIBLE
            }
        }
        val column = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16), dp(24), dp(16), dp(24))
            addView(identity)
            addView(nfcState, spaced())
            addView(statusCard, spaced())
            addView(settingsToggle, spaced())
            addView(settingsPanel)
        }
        return ScrollView(this).apply {
            setBackgroundColor(getColor(R.color.background))
            addView(column)
        }
    }

    private fun spaced() = LinearLayout.LayoutParams(
        LinearLayout.LayoutParams.MATCH_PARENT,
        LinearLayout.LayoutParams.WRAP_CONTENT,
    ).apply { topMargin = dp(16) }

    // Same card as the WebApp: 16 dp corners and a 1 dp border in the border token.
    private fun rounded(color: Int) = GradientDrawable().apply {
        cornerRadius = dp(16).toFloat()
        setColor(color)
        setStroke(dp(1), getColor(R.color.border))
    }

    private fun toneColor(tone: Tone): Int = getColor(
        when (tone) {
            Tone.Neutral -> R.color.tone_neutral
            Tone.Progress -> R.color.tone_progress
            Tone.Success -> R.color.tone_success
            Tone.Warning -> R.color.tone_warning
            Tone.Error -> R.color.tone_error
        },
    )

    private fun dp(value: Int): Int = (value * resources.displayMetrics.density).toInt()

    private companion object {
        const val RESULT_VISIBLE_MS = 8_000L
    }
}
