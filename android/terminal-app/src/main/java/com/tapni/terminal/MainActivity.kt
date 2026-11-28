package com.tapni.terminal

import android.app.Activity
import android.nfc.NfcAdapter
import android.nfc.Tag
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.widget.Button
import android.widget.LinearLayout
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
    private val busy = AtomicBoolean(false)
    private val mainHandler = Handler(Looper.getMainLooper())
    private val adapter by lazy { NfcAdapter.getDefaultAdapter(this) }
    private lateinit var status: TextView
    private var notice = ""

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        status = TextView(this).apply { textSize = 18f }
        val start = Button(this).apply {
            text = "Započni NFC probu"
            setOnClickListener {
                repository.clear()
                repository.accept(UUID.randomUUID(), JSONObject().put("message", "test").toString())
                notice = "Prisloni otključan telefon korisnika"
                showStatus()
            }
        }
        setContentView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(32, 32, 32, 32)
            addView(status)
            addView(start)
        })
        showStatus()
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
        super.onDestroy()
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
