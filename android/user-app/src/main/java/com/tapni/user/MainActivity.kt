package com.tapni.user

import android.app.Activity
import android.nfc.NfcAdapter
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.widget.Button
import android.widget.LinearLayout
import android.widget.TextView
import com.tapni.client.ClientRepository
import com.tapni.util.ModeStore
import org.json.JSONObject

/** Temporary screen for checking the imported two-contact NFC exchange on devices. */
class MainActivity : Activity() {
    private val store by lazy { ClientRepository(this) }
    private val handler = Handler(Looper.getMainLooper())
    private lateinit var status: TextView
    private val refresh = object : Runnable {
        override fun run() {
            showStatus()
            handler.postDelayed(this, 500)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        ModeStore.set(this, "CLIENT")
        status = TextView(this).apply { textSize = 18f }
        val prepare = Button(this).apply {
            text = "Pripremi probni odgovor"
            setOnClickListener {
                store.get()?.let { record ->
                    store.prepareResponse(record.requestId, JSONObject().put("message", "TapNi NFC test").toString())
                    showStatus()
                }
            }
        }
        val reset = Button(this).apply {
            text = "Obriši probni odgovor"
            setOnClickListener {
                store.get()?.let { record -> store.clear(record.requestId) }
                showStatus()
            }
        }
        setContentView(LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(32, 32, 32, 32)
            addView(status)
            addView(prepare)
            addView(reset)
        })
        showStatus()
    }

    override fun onResume() {
        super.onResume()
        handler.post(refresh)
    }

    override fun onPause() {
        handler.removeCallbacks(refresh)
        super.onPause()
    }

    private fun showStatus() {
        val adapter = NfcAdapter.getDefaultAdapter(this)
        val nfc = when {
            adapter == null -> "NFC nije podržan"
            !adapter.isEnabled -> "Uključi NFC"
            else -> "NFC je uključen"
        }
        val record = store.get()
        val state = when {
            record == null -> "Čeka prvi dodir sa terminalom"
            record.responseText == null -> "Zahtev je primljen; pripremi odgovor"
            else -> "Odgovor je spreman; prisloni telefon ponovo"
        }
        status.text = "$nfc\n$state\nTelefon mora biti otključan."
    }
}
