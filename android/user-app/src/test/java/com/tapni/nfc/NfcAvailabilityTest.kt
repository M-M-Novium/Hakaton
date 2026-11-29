package com.tapni.nfc

import org.junit.Assert.assertEquals
import org.junit.Test

class NfcAvailabilityTest {
    @Test fun readyWhenNfcAndHceAreAvailableAndEnabled() {
        assertEquals(NfcAvailability.READY, NfcAvailability.resolve(true, true, true))
    }

    @Test fun disabledWhenSupportedNfcIsOff() {
        assertEquals(NfcAvailability.DISABLED, NfcAvailability.resolve(true, true, false))
    }

    @Test fun unsupportedWithoutAdapterOrHce() {
        assertEquals(NfcAvailability.UNSUPPORTED, NfcAvailability.resolve(false, false, false))
        assertEquals(NfcAvailability.UNSUPPORTED, NfcAvailability.resolve(true, false, true))
    }
}
