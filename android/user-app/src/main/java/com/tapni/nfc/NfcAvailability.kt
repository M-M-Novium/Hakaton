package com.tapni.nfc

import android.content.Context
import android.content.pm.PackageManager
import android.nfc.NfcAdapter

enum class NfcAvailability(val message: String) {
    READY("NFC je spreman za razmenu"),
    DISABLED("Uključi NFC u podešavanjima telefona"),
    UNSUPPORTED("Telefon ne podržava NFC emulaciju kartice (HCE)");

    companion object {
        fun resolve(hasAdapter: Boolean, hasHce: Boolean, enabled: Boolean): NfcAvailability = when {
            !hasAdapter || !hasHce -> UNSUPPORTED
            !enabled -> DISABLED
            else -> READY
        }

        fun from(context: Context): NfcAvailability {
            val adapter = NfcAdapter.getDefaultAdapter(context)
            val hasHce = context.packageManager.hasSystemFeature(PackageManager.FEATURE_NFC_HOST_CARD_EMULATION)
            return resolve(adapter != null, hasHce, adapter?.isEnabled == true)
        }
    }
}
