package com.tapni.nfc

import android.nfc.cardemulation.HostApduService
import android.os.Bundle
import com.tapni.client.ClientRepository
import com.tapni.util.AppEvents
import com.tapni.util.ModeStore
import org.json.JSONObject
import java.util.concurrent.Executors

class NfcHceService : HostApduService() {
    private val worker = Executors.newSingleThreadExecutor()
    @Volatile private var contactGeneration = 0

    private val handler by lazy {
        HceProtocolHandler(
            ClientRepository(this),
            { text -> try { JSONObject(text); true } catch (_: Exception) { false } }
        ) { AppEvents.log(this, "CLIENT", it) }
    }

    override fun processCommandApdu(commandApdu: ByteArray?, extras: Bundle?): ByteArray? {
        if (ModeStore.current(this) != "CLIENT") return byteArrayOf(0x69, 0x85.toByte())
        if (commandApdu == null) return byteArrayOf(0x67, 0x00)

        val generation = contactGeneration
        worker.execute {
            val reply = runCatching { handler.process(commandApdu) }
                .getOrElse {
                    AppEvents.log(this, "CLIENT", "HCE worker error: ${it.javaClass.simpleName}")
                    byteArrayOf(0x6F, 0x00)
                }
            if (generation == contactGeneration) sendResponseApdu(reply)
        }
        return null
    }

    override fun onDeactivated(reason: Int) {
        contactGeneration++
        worker.execute { handler.deactivate() }
        AppEvents.log(this, "CLIENT", "NFC contact ended")
    }

    override fun onDestroy() {
        worker.shutdownNow()
        super.onDestroy()
    }
}
