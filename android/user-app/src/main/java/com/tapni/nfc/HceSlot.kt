package com.tapni.nfc

import com.tapni.protocol.ReadyResponseSlot

/**
 * The one response this phone offers to a terminal, shared by the screen and [NfcHceService] in the same process.
 * Kept only in memory: when the app is gone nothing is offered (contracts/nfc-apdu.md, "Šta radi koja aplikacija").
 */
object HceSlot {
    val slot = ReadyResponseSlot()
}
