package com.tapni.nfc

import android.nfc.cardemulation.HostApduService
import android.os.Bundle
import com.tapni.protocol.CardResponder
import java.util.concurrent.Executors

class NfcHceService : HostApduService() {
    private val worker = Executors.newSingleThreadExecutor()
    private val responder = CardResponder(HceSlot.slot)
    @Volatile private var contactGeneration = 0

    override fun processCommandApdu(commandApdu: ByteArray?, extras: Bundle?): ByteArray? {
        if (commandApdu == null) return byteArrayOf(0x67, 0x00)

        val generation = contactGeneration
        // Answer off the main thread: an ACK may write the delivered response to history.
        worker.execute {
            val reply = runCatching { responder.process(commandApdu) }.getOrElse { byteArrayOf(0x6F, 0x00) }
            if (generation == contactGeneration) sendResponseApdu(reply)
        }
        return null
    }

    override fun onDeactivated(reason: Int) {
        contactGeneration++
        worker.execute { responder.deactivate() }
    }

    override fun onDestroy() {
        worker.shutdownNow()
        super.onDestroy()
    }
}
