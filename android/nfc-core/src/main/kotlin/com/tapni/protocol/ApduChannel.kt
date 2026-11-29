package com.tapni.protocol

import java.io.IOException

/** The reader's view of one NFC contact; on Android it wraps a connected `IsoDep`. */
interface ApduChannel {
    val maxTransceiveLength: Int

    /** Throws [IOException] when the contact is lost, as `IsoDep.transceive` does. */
    @Throws(IOException::class)
    fun transceive(command: ByteArray): ByteArray
}
