package com.tapni.terminal

import android.nfc.Tag
import android.nfc.tech.IsoDep
import com.tapni.protocol.ApduChannel
import com.tapni.protocol.ReadFailure
import com.tapni.protocol.ReadOutcome
import com.tapni.protocol.SubmissionReader
import java.io.IOException
import java.util.UUID

private class IsoDepChannel(private val isoDep: IsoDep) : ApduChannel {
    override val maxTransceiveLength: Int get() = isoDep.maxTransceiveLength
    override fun transceive(command: ByteArray): ByteArray = isoDep.transceive(command)
}

/** One tap: connect to the phone, read its ready response, close. Runs on a worker thread. */
fun readSubmission(tag: Tag, store: (UUID, String) -> Boolean): ReadOutcome {
    val isoDep = IsoDep.get(tag) ?: return ReadOutcome.Failed(ReadFailure.NotTapni)
    return try {
        isoDep.connect()
        isoDep.timeout = TRANSCEIVE_TIMEOUT_MS
        SubmissionReader().read(IsoDepChannel(isoDep), store)
    } catch (_: IOException) {
        ReadOutcome.Failed(ReadFailure.ContactLost)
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
