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
import com.tapni.gateway.GatewayRepository
import com.tapni.nfc.NfcReaderTransport
import org.json.JSONObject
import java.util.UUID
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/** Temporary device test screen. The production terminal flow replaces this in mvp-flow-a. */
class MainActivity : Activity() {
    private val repository by lazy { GatewayRepository(this) }
    private val worker = Executors.newSingleThreadExecutor()
    private val settingsWorker = Executors.newSingleThreadExecutor()
    private val busy = AtomicBoolean(false)
    private val mainHandler = Handler(Looper.getMainLooper())
    private val adapter by lazy { NfcAdapter.getDefaultAdapter(this) }
    private val settingsStore by lazy { TerminalSettingsStore(this) }
    private val identityClient = TerminalIdentityClient()
    private lateinit var status: TextView
    private lateinit var serverInput: EditText
    private lateinit var keyInput: EditText
    private lateinit var settingsStatus: TextView
    private var notice = ""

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
                        identityClient.check(settings)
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
        val start = Button(this).apply {
            text = "Započni NFC probu"
            setOnClickListener {
                repository.clear()
                repository.accept(UUID.randomUUID(), JSONObject().put("message", "test").toString())
                notice = "Prisloni otključan telefon korisnika"
                showStatus()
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
                addView(status)
                addView(start)
            })
        })
        showStatus()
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
    }

    override fun onPause() {
        adapter?.disableReaderMode(this)
        super.onPause()
    }

    override fun onDestroy() {
        worker.shutdownNow()
        settingsWorker.shutdownNow()
        super.onDestroy()
    }

    private fun identityMessage(result: IdentityResult): String = when (result) {
        is IdentityResult.Verified -> "${result.institutionName} — ${result.deskName}"
        IdentityResult.InvalidKey -> "Neispravan ključ šaltera"
        IdentityResult.Unavailable -> "Server nije dostupan"
    }

    private fun onTag(tag: Tag) {
        if (!busy.compareAndSet(false, true)) return
        worker.execute {
            try {
                val record = repository.get() ?: throw IllegalStateException("Prvo započni probu")
                if (record.state == "COMPLETED") return@execute
                val result = NfcReaderTransport {}.exchange(tag, record.requestId, record.requestText) { response ->
                    JSONObject(response)
                    repository.response(record.requestId, response)
                }
                if (result.response != null) {
                    val validDemo = JSONObject(result.response).optString("message") == "TapNi NFC test"
                    repository.clear()
                    notice = if (validDemo) "NFC proba je uspela" else "NFC odgovor nije očekivani probni odgovor"
                } else if (result.delivered) {
                    repository.state(record.requestId, "WAITING_FOR_SECOND_TAP")
                    notice = "Zahtev predat; pripremi odgovor na drugom telefonu i prisloni ga ponovo"
                }
            } catch (error: Exception) {
                notice = "NFC proba nije uspela: ${error.message ?: "nepoznata greška"}"
            } finally {
                busy.set(false)
                mainHandler.post { showStatus() }
            }
        }
    }

    private fun showStatus() {
        val nfc = when {
            adapter == null -> "NFC nije podržan"
            adapter?.isEnabled != true -> "Uključi NFC"
            else -> "NFC je uključen"
        }
        status.text = "$nfc\n${repository.get()?.state ?: "Proba nije započeta"}\n$notice"
    }
}
