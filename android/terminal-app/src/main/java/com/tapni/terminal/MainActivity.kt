package com.tapni.terminal

import android.app.Activity
import android.nfc.NfcAdapter
import android.nfc.Tag
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import com.tapni.protocol.ReadFailure
import com.tapni.protocol.ReadOutcome
import org.json.JSONException
import org.json.JSONObject
import java.io.File
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/** Settings plus the one-tap flow; the final terminal screen replaces this layout in mvp-flow-a 9.3. */
class MainActivity : Activity() {
    private val worker = Executors.newSingleThreadExecutor()
    private val settingsWorker = Executors.newSingleThreadExecutor()
    private val outboxWorker = Executors.newSingleThreadScheduledExecutor()
    private val busy = AtomicBoolean(false)
    private val mainHandler = Handler(Looper.getMainLooper())
    private val adapter by lazy { NfcAdapter.getDefaultAdapter(this) }
    private val settingsStore by lazy { TerminalSettingsStore(this) }
    private val identityClient = TerminalIdentityClient()
    private val outbox by lazy {
        SubmissionOutbox(
            FilePendingSubmissionStore(File(noBackupFilesDir, "outbox")),
            SubmissionClient(),
        ) { runCatching { settingsStore.load() }.getOrNull() }
    }
    private val outboxRunner by lazy { OutboxRunner(outbox, outboxWorker, ::onFlushed) }
    private lateinit var status: TextView
    private lateinit var serverInput: EditText
    private lateinit var keyInput: EditText
    private lateinit var settingsStatus: TextView
    @Volatile private var notice = "Čekam telefon"

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        status = TextView(this).apply { textSize = 18f }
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
        val saveSettings = Button(this).apply {
            text = "Sačuvaj i proveri podešavanja"
            setOnClickListener {
                val url = serverInput.text.toString()
                val enteredKey = keyInput.text.toString()
                keyInput.text.clear()
                settingsStatus.text = "Proveravam server…"
                settingsWorker.execute {
                    val result = runCatching {
                        val key = enteredKey.ifBlank { settingsStore.load()?.deskKey.orEmpty() }
                        val settings = TerminalSettings(url, key)
                        settingsStore.save(settings)
                        identityClient.check(settings).also { outboxRunner.kick() }
                    }
                    mainHandler.post {
                        settingsStatus.text = result.fold(
                            onSuccess = { identityMessage(it) },
                            onFailure = { it.message ?: "Podešavanja nisu dostupna" }
                        )
                    }
                }
            }
        }
        val checkSettings = Button(this).apply {
            text = "Proveri vezu sa serverom"
            setOnClickListener {
                settingsStatus.text = "Proveravam server…"
                settingsWorker.execute {
                    val result = runCatching { settingsStore.load()?.let(identityClient::check) }
                    mainHandler.post {
                        settingsStatus.text = result.fold(
                            onSuccess = { it?.let(::identityMessage) ?: "Terminal nije podešen" },
                            onFailure = { "Podešavanja nisu dostupna" }
                        )
                    }
                }
            }
        }
        setContentView(ScrollView(this).apply {
            addView(LinearLayout(this@MainActivity).apply {
                orientation = LinearLayout.VERTICAL
                setPadding(32, 32, 32, 32)
                addView(TextView(this@MainActivity).apply { text = "Podešavanja terminala"; textSize = 22f })
                addView(serverInput)
                addView(keyInput)
                addView(saveSettings)
                addView(checkSettings)
                addView(settingsStatus)
                addView(TextView(this@MainActivity).apply { text = "Predaja"; textSize = 22f })
                addView(status)
            })
        })
        showStatus()
        // Submissions read before a restart are still on disk; send them right away.
        outboxRunner.kick()
        settingsWorker.execute {
            val saved = runCatching { settingsStore.load() }
            mainHandler.post { saved.getOrNull()?.let { serverInput.setText(it.serverUrl) } }
            val message = saved.fold(
                onSuccess = { it?.let(identityClient::check)?.let(::identityMessage) ?: "Terminal nije podešen" },
                onFailure = { "Podešavanja nisu dostupna" }
            )
            mainHandler.post { settingsStatus.text = message }
        }
    }

    override fun onResume() {
        super.onResume()
        adapter?.takeIf { it.isEnabled }?.enableReaderMode(
            this,
            { tag -> onTag(tag) },
            NfcAdapter.FLAG_READER_NFC_A or NfcAdapter.FLAG_READER_SKIP_NDEF_CHECK,
            null
        )
        showStatus()
    }

    override fun onPause() {
        adapter?.disableReaderMode(this)
        super.onPause()
    }

    override fun onDestroy() {
        worker.shutdownNow()
        settingsWorker.shutdownNow()
        outboxWorker.shutdownNow()
        super.onDestroy()
    }

    private fun identityMessage(result: IdentityResult): String = when (result) {
        is IdentityResult.Verified -> "${result.institutionName} — ${result.deskName}"
        IdentityResult.InvalidKey -> "Neispravan ključ šaltera"
        IdentityResult.Unavailable -> "Server nije dostupan"
    }

    private fun onTag(tag: Tag) {
        if (!busy.compareAndSet(false, true)) return
        notice = "Čitam telefon…"
        mainHandler.post { showStatus() }
        worker.execute {
            try {
                val outcome = readSubmission(tag) { id, json -> isJsonObject(json) && outbox.accept(id, json) }
                notice = readMessage(outcome)
                if (outcome is ReadOutcome.Received) outboxRunner.kick()
            } catch (_: Exception) {
                notice = "Odgovor nije sačuvan na terminalu. Prislonite telefon ponovo."
            } finally {
                busy.set(false)
                mainHandler.post { showStatus() }
            }
        }
    }

    private fun onFlushed(result: FlushResult) {
        val last = result.stoppedBy ?: result.delivered.lastOrNull()?.result ?: return
        notice = sendMessage(last)
        mainHandler.post { showStatus() }
    }

    private fun isJsonObject(text: String): Boolean = try {
        JSONObject(text)
        true
    } catch (_: JSONException) {
        false
    }

    private fun readMessage(outcome: ReadOutcome): String = when (outcome) {
        ReadOutcome.NothingReady -> "Nema pripremljenog odgovora. Na telefonu otvorite ekran „Prisloni telefon“."
        is ReadOutcome.Received -> "Pročitano, šaljem serveru…"
        is ReadOutcome.Failed -> when (outcome.reason) {
            ReadFailure.ContactLost, ReadFailure.Withdrawn -> "Prenos je prekinut. Prislonite telefon ponovo."
            ReadFailure.NotTapni -> "Ovo nije TapNi telefon ili aplikacija nije otvorena."
            ReadFailure.Incompatible -> "Telefon i terminal nisu usklađeni (verzija NFC protokola)."
            ReadFailure.Corrupted, ReadFailure.Refused, ReadFailure.ProtocolError -> "Podaci nisu čitljivi, pokušajte ponovo."
        }
    }

    private fun sendMessage(result: SendResult): String = when (result) {
        is SendResult.Accepted -> "Predato"
        is SendResult.Rejected -> when (result.reason) {
            Rejection.Unreadable -> "Podaci nisu čitljivi, pokušajte ponovo"
            Rejection.ProcessNotHere -> "Ovaj proces se ne obrađuje na ovom šalteru"
            Rejection.AlreadyProcessed -> "Već obrađeno"
            Rejection.InvalidSubmission -> "Radnik će reći šta treba ispraviti"
        }
        SendResult.NotConfigured -> "Terminal nije podešen; odgovor čeka na terminalu"
        SendResult.Unavailable -> "Server nije dostupan; odgovor čeka i šalje se ponovo"
    }

    private fun showStatus() {
        val nfc = when {
            adapter == null -> "NFC nije podržan"
            adapter?.isEnabled != true -> "Uključi NFC"
            else -> "NFC je uključen"
        }
        status.text = "$nfc\n$notice"
    }
}
