package com.tapni.terminal

import android.nfc.Tag
import android.nfc.tech.IsoDep
import com.tapni.protocol.ApduChannel
import java.io.IOException

private class IsoDepChannel(private val isoDep: IsoDep) : ApduChannel {
    override val maxTransceiveLength: Int get() = isoDep.maxTransceiveLength
    override fun transceive(command: ByteArray): ByteArray = isoDep.transceive(command)
}

/** One tap on [tag]: connect, run [terminalTap], close. Runs on a worker thread. */
fun handleTag(tag: Tag, terminalTap: TerminalTap, onProgress: (TerminalScreen) -> Unit): TerminalScreen {
    val isoDep = IsoDep.get(tag) ?: return TerminalScreen.Error(TerminalProblem.NotTapni)
    return try {
        isoDep.connect()
        // The server call happens inside the contact; the HCE side waits as long as the link holds.
        isoDep.timeout = TRANSCEIVE_TIMEOUT_MS
        terminalTap.handle(IsoDepChannel(isoDep), onProgress)
    } catch (_: IOException) {
        TerminalScreen.Error(TerminalProblem.ContactLost)
    } finally {
        try {
            isoDep.close()
        } catch (_: IOException) {
            // The contact is already gone; nothing left to release.
        }
    }
}

// Same per-APDU limit the imported NFC code used on the team's phones; HCE answers from a worker thread.
private const val TRANSCEIVE_TIMEOUT_MS = 30_000
